// Covers ConfigureCapturePolicyHandler against the People and Competitions fakes: an allow-listed capturer who is not a registered
// person refuses with competition.capturePolicy.unknownPerson, and the decide's shape refusals surface verbatim.

using AwesomeAssertions;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.SeedData;
using Xunit;
using FakePeopleQuery = Soarscore.Application.Tests.Common.People.FakePeopleQuery;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class ConfigureCapturePolicyHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);

    private static (FakeEventStore Store, CompetitionId CompetitionId, FakePeopleQuery People) SeedCompetition()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var created = new CompetitionCreated(
            id, "Club Champs 2026", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", SampleAdoptedRules(), Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return (store, id, new FakePeopleQuery());
    }

    private static AdoptedRules SampleAdoptedRules() =>
        new()
        {
            Definition = SeedF3J.Definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SeedF3J.Definition.Version,
            AdoptedAt = Now,
        };

    private static PersonSummary KnownPerson() =>
        new(PersonId.New(), "Tama Pilot", "tama@example.org", null, null, null, []);

    private static List<IDomainEvent> Stream(FakeEventStore store, Guid streamId) =>
        [.. store.ReadStreamAsync(streamId, 0, TestContext.Current.CancellationToken).GetAwaiter().GetResult().Value.Select(r => r.Event)];

    private static ConfigureCapturePolicyHandler Handler(FakeEventStore store, FakePeopleQuery people) =>
        new(store, people, new FakeClock(Now), TestActor.CurrentUser);

    // ---- Happy path ---------------------------------------------------------

    [Fact]
    public async Task An_AllowList_of_known_people_appends_CapturePolicyConfigured_and_the_policy_folds()
    {
        var (store, competitionId, people) = SeedCompetition();
        var tama = KnownPerson();
        var hana = KnownPerson();
        people.Seed(tama);
        people.Seed(hana);
        var handler = Handler(store, people);

        var result = await handler.HandleAsync(
            new ConfigureCapturePolicy(competitionId, new CapturePolicy(CapturePolicyMode.AllowList, [tama.Id, hana.Id])),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(competitionId);

        var stream = Stream(store, competitionId.Value);
        stream.Should().HaveCount(2);
        var configured = stream[1].Should().BeOfType<CapturePolicyConfigured>().Subject;
        configured.Policy.Mode.Should().Be(CapturePolicyMode.AllowList);
        configured.Policy.Capturers.Should().BeEquivalentTo([tama.Id, hana.Id]);
    }

    // ---- The cross-aggregate read -------------------------------------------

    [Fact]
    public async Task An_AllowList_naming_an_unknown_person_fails_unknownPerson()
    {
        var (store, competitionId, people) = SeedCompetition();
        var tama = KnownPerson();
        people.Seed(tama);
        var handler = Handler(store, people);

        var result = await handler.HandleAsync(
            new ConfigureCapturePolicy(competitionId, new CapturePolicy(CapturePolicyMode.AllowList, [tama.Id, PersonId.New()])),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.capturePolicy.unknownPerson");
        Stream(store, competitionId.Value).Should().HaveCount(1);
    }

    // ---- The decide's shape refusals surface verbatim ------------------------

    [Theory]
    [InlineData(CapturePolicyMode.OrganisersOnly)]
    [InlineData(CapturePolicyMode.CompetitorsOnly)]
    [InlineData(CapturePolicyMode.OwnEntryOnly)]
    public async Task A_non_AllowList_mode_with_capturers_surfaces_the_decides_capturersIgnored(CapturePolicyMode mode)
    {
        var (store, competitionId, people) = SeedCompetition();
        people.Seed(KnownPerson());   // a capturer that exists — the refusal is the decide's, not the existence check's
        var handler = Handler(store, people);

        var result = await handler.HandleAsync(
            new ConfigureCapturePolicy(competitionId, new CapturePolicy(mode, [PersonId.New()])),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.capturePolicy.capturersIgnored");
        Stream(store, competitionId.Value).Should().HaveCount(1);
    }

    [Theory]
    [InlineData(CapturePolicyMode.CompetitorsOnly)]
    [InlineData(CapturePolicyMode.OwnEntryOnly)]
    public async Task A_competitor_mode_with_empty_capturers_appends_CapturePolicyConfigured(CapturePolicyMode mode)
    {
        var (store, competitionId, people) = SeedCompetition();
        var handler = Handler(store, people);

        var result = await handler.HandleAsync(
            new ConfigureCapturePolicy(competitionId, new CapturePolicy(mode, [])),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(competitionId);

        var stream = Stream(store, competitionId.Value);
        stream.Should().HaveCount(2);
        var configured = stream[1].Should().BeOfType<CapturePolicyConfigured>().Subject;
        configured.Policy.Mode.Should().Be(mode);
        configured.Policy.Capturers.Should().BeEmpty();
    }

    [Fact]
    public async Task An_empty_AllowList_surfaces_the_decides_emptyAllowList()
    {
        var (store, competitionId, people) = SeedCompetition();
        var handler = Handler(store, people);

        var result = await handler.HandleAsync(
            new ConfigureCapturePolicy(competitionId, new CapturePolicy(CapturePolicyMode.AllowList, [])),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.capturePolicy.emptyAllowList");
    }

    [Fact]
    public async Task Configuring_an_unknown_competition_fails_notFound()
    {
        var handler = Handler(new FakeEventStore(), new FakePeopleQuery());

        var result = await handler.HandleAsync(
            new ConfigureCapturePolicy(CompetitionId.New(), new CapturePolicy(CapturePolicyMode.OrganisersOnly, [])),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.notFound");
    }

    [Fact]
    public async Task Configuring_a_capture_policy_surfaces_a_refused_append()
    {
        var (store, competitionId, people) = SeedCompetition();
        var handler = new ConfigureCapturePolicyHandler(new AppendFailingEventStore(store), people, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new ConfigureCapturePolicy(competitionId, new CapturePolicy(CapturePolicyMode.CompetitorsOnly, [])),
            TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }
}
