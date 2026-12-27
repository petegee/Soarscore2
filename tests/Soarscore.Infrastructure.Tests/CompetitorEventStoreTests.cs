// RegisterCompetitor and WithdrawCompetitor against a real store, on both
// backends, calling the handlers directly.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class CompetitorEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    // Any adoptable definition does here; a distinct one per test only avoids
    // content-hash collisions across the shared fixture.
    private static readonly ClassDefinition F3JDefinition = Corpus.All.Single(c => c.FileName == "50-f3j").Definition;
    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;
    private static readonly ClassDefinition F5LDefinition = Corpus.All.Single(c => c.FileName == "60-f5l").Definition;
    private static readonly ClassDefinition F3FDefinition = Corpus.All.Single(c => c.FileName == "70-f3f").Definition;
    private static readonly ClassDefinition F3KDefinition = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;
    private static readonly ClassDefinition F5KDefinition = Corpus.All.Single(c => c.FileName == "40-f5k").Definition;
    private static readonly ClassDefinition NzmDefinition = Corpus.All.Single(c => c.FileName == "80-nz-m-ales200").Definition;

    private static async Task<CompetitionId> CreateCompetitionAsync(IStoreFixture fixture, ClassDefinition definition, string name)
    {
        var publishHandler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var published = await publishHandler.HandleAsync(new PublishClassDefinition(definition), TestContext.Current.CancellationToken);
        published.IsSuccess.Should().BeTrue();

        var createHandler = new CreateCompetitionHandler(fixture.EventStore, TimeProvider.System, new SystemCurrentUser());
        var created = await createHandler.HandleAsync(
            new CreateCompetition(name, "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), published.Value),
            TestContext.Current.CancellationToken);
        created.IsSuccess.Should().BeTrue();

        return created.Value;
    }

    private static async Task<PersonId> RegisterPersonAsync(IStoreFixture fixture, string email)
    {
        var registerHandler = new RegisterPersonHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var registered = await registerHandler.HandleAsync(
            new RegisterPerson("Test Pilot", new ContactDetails { Email = email }, Club: null),
            TestContext.Current.CancellationToken);
        registered.IsSuccess.Should().BeTrue();

        return registered.Value;
    }

    [Fact]
    public async Task RegisterCompetitor_three_times_folds_to_a_field_of_three_numbered_in_order()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3JDefinition, "Field of Three");
        var personA = await RegisterPersonAsync(fixture, "pilot-a@example.com");
        var personB = await RegisterPersonAsync(fixture, "pilot-b@example.com");
        var personC = await RegisterPersonAsync(fixture, "pilot-c@example.com");

        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var first = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personA), TestContext.Current.CancellationToken);
        var second = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personB), TestContext.Current.CancellationToken);
        var third = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personC), TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        third.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        fetched.Value.Competition.Competitors.Should().HaveCount(3);
        fetched.Value.Competition.Competitors.Select(c => c.Id).Should().Equal(first.Value, second.Value, third.Value);
        fetched.Value.Competition.Competitors.Select(c => c.CompetitorNumber).Should().Equal(1, 2, 3);
        fetched.Value.Competition.Competitors.Select(c => c.PersonRef).Should().Equal(personA, personB, personC);
    }

    [Fact]
    public async Task RegisterCompetitor_the_same_person_twice_is_rejected_against_the_real_store()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F5JDefinition, "Double Entry");
        var person = await RegisterPersonAsync(fixture, "pilot-double@example.com");

        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var first = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, person), TestContext.Current.CancellationToken);
        first.IsSuccess.Should().BeTrue();

        // One registration per PersonId is a decide check over the folded stream, not a
        // unique index; this proves it survives a real append and reload.
        var second = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, person), TestContext.Current.CancellationToken);
        second.IsFailure.Should().BeTrue();
        second.Code.Should().Be("competition.competitor.alreadyRegistered");
    }

    [Fact]
    public async Task WithdrawCompetitor_persists_withdrawnAt_and_leaves_the_field_at_three()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F5LDefinition, "Withdrawal Leaves Field Intact");
        var personA = await RegisterPersonAsync(fixture, "pilot-withdraw-a@example.com");
        var personB = await RegisterPersonAsync(fixture, "pilot-withdraw-b@example.com");
        var personC = await RegisterPersonAsync(fixture, "pilot-withdraw-c@example.com");

        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var first = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personA), TestContext.Current.CancellationToken);
        await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personB), TestContext.Current.CancellationToken);
        await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personC), TestContext.Current.CancellationToken);

        var withdrawHandler = new WithdrawCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var withdrawn = await withdrawHandler.HandleAsync(new WithdrawCompetitor(competitionId, first.Value), TestContext.Current.CancellationToken);
        withdrawn.IsSuccess.Should().BeTrue();

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        // Three, not two: withdrawal records rather than removes, so the number stays retired.
        fetched.Value.Competition.Competitors.Should().HaveCount(3);
        fetched.Value.Competition.Competitors.Single(c => c.Id == first.Value).WithdrawnAt.Should().NotBeNull();
        fetched.Value.Competition.Competitors.Where(c => c.Id != first.Value).Should().OnlyContain(c => c.WithdrawnAt == null);
    }

    [Fact]
    public async Task FindCompetitorForPerson_resolves_live_and_withdrawn_competitors_and_misses()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3KDefinition, "Competitor Lookup");
        var personLive = await RegisterPersonAsync(fixture, "pilot-lookup-live@example.com");
        var personWithdrawn = await RegisterPersonAsync(fixture, "pilot-lookup-withdrawn@example.com");
        var personOutsider = await RegisterPersonAsync(fixture, "pilot-lookup-outsider@example.com");

        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var live = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personLive), TestContext.Current.CancellationToken);
        var outgoing = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personWithdrawn), TestContext.Current.CancellationToken);
        live.IsSuccess.Should().BeTrue();
        outgoing.IsSuccess.Should().BeTrue();

        var withdrawHandler = new WithdrawCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var withdrawn = await withdrawHandler.HandleAsync(new WithdrawCompetitor(competitionId, outgoing.Value), TestContext.Current.CancellationToken);
        withdrawn.IsSuccess.Should().BeTrue();

        // A live competitor resolves to their competitor id with no
        // withdrawal marker — the CompetitorsOnly allow case's lookup.
        var foundLive = await fixture.CompetitionsQuery.FindCompetitorForPersonAsync(
            competitionId, personLive, TestContext.Current.CancellationToken);
        foundLive.Should().NotBeNull();
        foundLive.CompetitorRef.Should().Be(live.Value);
        foundLive.WithdrawnAt.Should().BeNull();

        // A withdrawn competitor still resolves but carries WithdrawnAt; the capture
        // policy denies on that marker.
        var foundWithdrawn = await fixture.CompetitionsQuery.FindCompetitorForPersonAsync(
            competitionId, personWithdrawn, TestContext.Current.CancellationToken);
        foundWithdrawn.Should().NotBeNull();
        foundWithdrawn.CompetitorRef.Should().Be(outgoing.Value);
        foundWithdrawn.WithdrawnAt.Should().NotBeNull();

        // A person never registered in this competition is a miss, not a
        // null-shaped row — the policy denies that case outright (Decision 5).
        var outsider = await fixture.CompetitionsQuery.FindCompetitorForPersonAsync(
            competitionId, personOutsider, TestContext.Current.CancellationToken);
        outsider.Should().BeNull();

        // As is a lookup against a competition that never existed.
        var elsewhere = await fixture.CompetitionsQuery.FindCompetitorForPersonAsync(
            CompetitionId.New(), personLive, TestContext.Current.CancellationToken);
        elsewhere.Should().BeNull();
    }

    [Fact]
    public async Task FindCompetitorForPerson_is_scoped_to_the_competition()
    {
        var first = await CreateCompetitionAsync(fixture, F5KDefinition, "Lookup Scope One");
        var second = await CreateCompetitionAsync(fixture, NzmDefinition, "Lookup Scope Two");
        var person = await RegisterPersonAsync(fixture, "pilot-lookup-scope@example.com");

        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var firstId = await registerHandler.HandleAsync(new RegisterCompetitor(first, person), TestContext.Current.CancellationToken);
        var secondId = await registerHandler.HandleAsync(new RegisterCompetitor(second, person), TestContext.Current.CancellationToken);
        firstId.IsSuccess.Should().BeTrue();
        secondId.IsSuccess.Should().BeTrue();

        // Each competition resolves only its own competitor: the OwnEntryOnly key is
        // competition-scoped, never person-global.
        var inFirst = await fixture.CompetitionsQuery.FindCompetitorForPersonAsync(
            first, person, TestContext.Current.CancellationToken);
        var inSecond = await fixture.CompetitionsQuery.FindCompetitorForPersonAsync(
            second, person, TestContext.Current.CancellationToken);
        inFirst.Should().NotBeNull();
        inSecond.Should().NotBeNull();
        inFirst.CompetitorRef.Should().Be(firstId.Value);
        inSecond.CompetitorRef.Should().Be(secondId.Value);
    }

    private sealed record PersonUser(PersonId? PersonId) : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public IReadOnlyList<PersonRole> Roles => [];

        public string? Provider => null;

        public string? Subject => null;

        public string? Email => null;

        public bool EmailVerified => false;

        public string? Name => null;

        public bool HasRole(PersonRole role) => false;

        public Actor Actor => Actor.Anonymous;
    }

    private static readonly string[] MyCompetitionClasses = ["20-f3b", "79-nz-c-premier-duration", "81-nz-m-ndc"];

    [Fact]
    public async Task FindMyCompetitions_lists_only_the_persons_registrations_in_competition_reference_order()
    {
        ClassDefinition[] definitions =
        [
            .. MyCompetitionClasses.Select(name => Corpus.All.Single(c => c.FileName == name).Definition),
        ];
        var competitions = new List<CompetitionId>();
        foreach (var definition in definitions)
        {
            competitions.Add(await CreateCompetitionAsync(fixture, definition, "My Competitions"));
        }

        var person = await RegisterPersonAsync(fixture, "pilot-mine@example.com");
        var other = await RegisterPersonAsync(fixture, "pilot-not-mine@example.com");

        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var live = await registerHandler.HandleAsync(new RegisterCompetitor(competitions[0], person), TestContext.Current.CancellationToken);
        var withdrawing = await registerHandler.HandleAsync(new RegisterCompetitor(competitions[1], person), TestContext.Current.CancellationToken);
        var theirs = await registerHandler.HandleAsync(new RegisterCompetitor(competitions[2], other), TestContext.Current.CancellationToken);
        live.IsSuccess.Should().BeTrue();
        withdrawing.IsSuccess.Should().BeTrue();
        theirs.IsSuccess.Should().BeTrue();

        var withdrawHandler = new WithdrawCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var withdrawn = await withdrawHandler.HandleAsync(new WithdrawCompetitor(competitions[1], withdrawing.Value), TestContext.Current.CancellationToken);
        withdrawn.IsSuccess.Should().BeTrue();

        var handler = new FindMyCompetitionsHandler(new PersonUser(person), fixture.CompetitionsQuery);
        var mine = await handler.HandleAsync(new FindMyCompetitions(), TestContext.Current.CancellationToken);

        mine.IsSuccess.Should().BeTrue();
        mine.Value.Should().Equal(new[]
        {
            new MyCompetition(competitions[0], live.Value, Withdrawn: false),
            new MyCompetition(competitions[1], withdrawing.Value, Withdrawn: true),
        }.OrderBy(row => row.CompetitionRef.Value));
    }

    [Fact]
    public async Task Competitions_read_model_dropped_and_fully_replayed_with_competitor_events_present_lands_identical()
    {
        var competitionId = await CreateCompetitionAsync(fixture, F3FDefinition, "Replay With Competitor Events");
        var personA = await RegisterPersonAsync(fixture, "pilot-replay-a@example.com");
        var personB = await RegisterPersonAsync(fixture, "pilot-replay-b@example.com");

        var registerHandler = new RegisterCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var first = await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personA), TestContext.Current.CancellationToken);
        await registerHandler.HandleAsync(new RegisterCompetitor(competitionId, personB), TestContext.Current.CancellationToken);

        var withdrawHandler = new WithdrawCompetitorHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        await withdrawHandler.HandleAsync(new WithdrawCompetitor(competitionId, first.Value), TestContext.Current.CancellationToken);

        var getHandler = new GetCompetitionHandler(fixture.EventStore);
        var before = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        before.IsSuccess.Should().BeTrue();

        // CompetitorRegistered and CompetitorWithdrawn must fold through the Inline
        // projection unrecognised, leaving the summary unchanged by a drop and rebuild.
        var summaryBefore = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        var rowBefore = summaryBefore.Single(c => c.Id == competitionId);

        // Drop the read model's data only — the event log, and therefore
        // GetCompetition's fold, is untouched (LADR-0001 §4.10).
        await fixture.DropDocumentsAsync<CompetitionSummary>(TestContext.Current.CancellationToken);

        var afterDrop = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        afterDrop.Should().NotContain(c => c.Id == competitionId);

        // Replay the whole log through the same Inline projection, on demand, never the
        // async daemon.
        await fixture.RebuildProjectionAsync("CompetitionSummaryProjection", TestContext.Current.CancellationToken);

        var summaryAfter = await fixture.CompetitionsQuery.SearchAsync(null, null, TestContext.Current.CancellationToken);
        var rowAfter = summaryAfter.Single(c => c.Id == competitionId);
        rowAfter.Should().BeEquivalentTo(rowBefore);

        // Competitors is not on CompetitionSummary: it is re-folded from the event log,
        // which shows the two event types round-trip.
        var after = await getHandler.HandleAsync(new GetCompetition(competitionId), TestContext.Current.CancellationToken);
        after.IsSuccess.Should().BeTrue();
        after.Value.Should().BeEquivalentTo(before.Value);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresCompetitorEventStoreTests(PostgresFixture fixture) : CompetitorEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteCompetitorEventStoreTests(SqliteFixture fixture) : CompetitorEventStoreTests<SqliteFixture>(fixture);
