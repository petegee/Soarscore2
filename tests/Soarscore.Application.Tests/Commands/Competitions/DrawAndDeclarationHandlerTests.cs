// RejectDraw, PrescribeDraw and CorrectInstrumentDeclaration handlers: the by-name guard, the
// entries check that blocks a rejection, and the store's own failure code on a refused append.

using AwesomeAssertions;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Xunit;
using FakeClock = Soarscore.Application.Tests.Common.Competitions.FakeClock;
using FakeEventStore = Soarscore.Application.Tests.Common.Competitions.FakeEventStore;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class DrawAndDeclarationHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 6, 9, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private sealed record Seed(FakeEventStore Store, CompetitionId Id, CompetitorId A, CompetitorId B);

    private static async Task<Seed> SeedAsync()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var definition = ClassDefinitionFixtures.Minimal();
        var created = new CompetitionCreated(
            id, "Club Champs", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), "1",
            new AdoptedRules { Definition = definition, SourceClassId = "hash", SourceVersion = definition.Version, AdoptedAt = Now }, Now);
        var a = CompetitorId.New();
        var b = CompetitorId.New();
        var competition = Competition.Apply(null, created);
        List<CompetitionEvent> events = [created];
        foreach (var competitor in new[] { a, b })
        {
            var registered = competition.RegisterCompetitor(competitor, PersonId.New(), Now).Value;
            competition = competition.Apply(registered);
            events.Add(registered);
        }

        await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [.. events], Ct);
        return new Seed(store, id, a, b);
    }

    private static async Task DrawAsync(Seed seed) =>
        (await new DrawPhaseHandler(seed.Store, new FakeClock(Now), TestActor.CurrentUser).HandleAsync(new DrawPhase(seed.Id, 1), Ct))
            .IsSuccess.Should().BeTrue();

    private static RejectDrawHandler RejectHandler(IEventStore store, FakeEntryQuery? entries = null) =>
        new(store, entries ?? new FakeEntryQuery(), new FakeClock(Now), TestActor.CurrentUser);

    private static int StreamLength(Seed seed) => seed.Store.Streams[seed.Id.Value].Count;

    [Fact]
    public async Task Rejecting_before_any_draw_fails_noDrawnPhase()
    {
        var seed = await SeedAsync();

        var result = await RejectHandler(seed.Store).HandleAsync(new RejectDraw(seed.Id, "wrong field"), Ct);

        (result.IsFailure, result.Code).Should().Be((true, "rejectDraw.noDrawnPhase"));
    }

    [Fact]
    public async Task Rejecting_a_drawn_phase_with_no_entries_appends_DrawRejected()
    {
        var seed = await SeedAsync();
        await DrawAsync(seed);

        var result = await RejectHandler(seed.Store).HandleAsync(new RejectDraw(seed.Id, "late withdrawal"), Ct);

        result.IsSuccess.Should().BeTrue();
        seed.Store.Streams[seed.Id.Value][^1].Should().BeOfType<DrawRejected>().Which.Reason.Should().Be("late withdrawal");
    }

    [Fact]
    public async Task Rejecting_a_drawn_phase_that_already_has_an_entry_fails_entriesExist_and_appends_nothing()
    {
        var seed = await SeedAsync();
        await DrawAsync(seed);
        var before = StreamLength(seed);
        var entries = new FakeEntryQuery();
        entries.Seed(new EntrySummary(EntryId.New(), seed.Id, 0, 1, 1, GroupId.New(), seed.A, ReflightRole.Original));

        var result = await RejectHandler(seed.Store, entries).HandleAsync(new RejectDraw(seed.Id, "late withdrawal"), Ct);

        (result.IsFailure, result.Code, StreamLength(seed)).Should().Be((true, "rejectDraw.entriesExist", before));
    }

    [Fact]
    public async Task Rejecting_a_draw_surfaces_a_refused_append()
    {
        var seed = await SeedAsync();
        await DrawAsync(seed);

        var result = await RejectHandler(new AppendFailingEventStore(seed.Store)).HandleAsync(new RejectDraw(seed.Id, "late withdrawal"), Ct);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }

    private static PrescribedRound[] OneGroup(Seed seed) => [new(null, [new PrescribedGroup([seed.A, seed.B])])];

    [Fact]
    public async Task Prescribing_without_a_by_name_fails_byRequired_and_appends_nothing()
    {
        var seed = await SeedAsync();
        var handler = new PrescribeDrawHandler(seed.Store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new PrescribeDraw(seed.Id, OneGroup(seed), "  "), Ct);

        (result.IsFailure, result.Code, StreamLength(seed)).Should().Be((true, "prescribeDraw.byRequired", 3));
    }

    [Fact]
    public async Task Prescribing_a_valid_schedule_appends_PhaseDrawn_naming_who_prescribed_it()
    {
        var seed = await SeedAsync();
        var handler = new PrescribeDrawHandler(seed.Store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new PrescribeDraw(seed.Id, OneGroup(seed), "CD Jane"), Ct);

        result.IsSuccess.Should().BeTrue();
        seed.Store.Streams[seed.Id.Value][^1].Should().BeOfType<PhaseDrawn>().Which.PrescribedBy.Should().Be("CD Jane");
    }

    [Fact]
    public async Task Prescribing_surfaces_a_refused_append()
    {
        var seed = await SeedAsync();
        var handler = new PrescribeDrawHandler(new AppendFailingEventStore(seed.Store), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new PrescribeDraw(seed.Id, OneGroup(seed), "CD Jane"), Ct);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }

    [Fact]
    public async Task Correcting_an_instrument_declaration_without_a_by_name_fails_byRequired()
    {
        var seed = await SeedAsync();
        var handler = new CorrectInstrumentDeclarationHandler(seed.Store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new CorrectInstrumentDeclaration(seed.Id, [], "fix", " "), Ct);

        (result.IsFailure, result.Code).Should().Be((true, "competition.instruments.byRequired"));
    }

    [Fact]
    public async Task Correcting_an_instrument_declaration_surfaces_a_refused_append()
    {
        var seed = await SeedAsync();
        (await new DeclareInstrumentsHandler(seed.Store, new FakeClock(Now), TestActor.CurrentUser)
            .HandleAsync(new DeclareInstruments(seed.Id, [], "CD Jane"), Ct)).IsSuccess.Should().BeTrue();
        var handler = new CorrectInstrumentDeclarationHandler(new AppendFailingEventStore(seed.Store), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new CorrectInstrumentDeclaration(seed.Id, [], "fix", "CD Jane"), Ct);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }

    [Fact]
    public async Task Declaring_instruments_surfaces_a_refused_append()
    {
        var seed = await SeedAsync();
        var handler = new DeclareInstrumentsHandler(new AppendFailingEventStore(seed.Store), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(new DeclareInstruments(seed.Id, [], "CD Jane"), Ct);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }

    [Fact]
    public async Task Accepting_a_drawn_phase_appends_DrawAccepted_and_a_refused_append_surfaces_the_stores_code()
    {
        var seed = await SeedAsync();
        await DrawAsync(seed);
        var before = StreamLength(seed);

        var refused = await new AcceptDrawHandler(new AppendFailingEventStore(seed.Store), new FakeClock(Now), TestActor.CurrentUser)
            .HandleAsync(new AcceptDraw(seed.Id), Ct);
        (refused.IsFailure, refused.Code, StreamLength(seed)).Should().Be((true, AppendFailingEventStore.DefaultCode, before));

        var accepted = await new AcceptDrawHandler(seed.Store, new FakeClock(Now), TestActor.CurrentUser)
            .HandleAsync(new AcceptDraw(seed.Id), Ct);
        (accepted.IsSuccess, accepted.Value).Should().Be((true, seed.Id));
        seed.Store.Streams[seed.Id.Value][^1].Should().BeOfType<DrawAccepted>();
    }

    [Fact]
    public async Task Configuring_the_back_to_back_policy_appends_the_choice_and_a_refused_append_surfaces_the_stores_code()
    {
        var seed = await SeedAsync();
        var before = StreamLength(seed);

        var refused = await new ConfigureBackToBackPolicyHandler(new AppendFailingEventStore(seed.Store), new FakeClock(Now), TestActor.CurrentUser)
            .HandleAsync(new ConfigureBackToBackPolicy(seed.Id, true, "CD Jane"), Ct);
        (refused.IsFailure, refused.Code, StreamLength(seed)).Should().Be((true, AppendFailingEventStore.DefaultCode, before));

        var configured = await new ConfigureBackToBackPolicyHandler(seed.Store, new FakeClock(Now), TestActor.CurrentUser)
            .HandleAsync(new ConfigureBackToBackPolicy(seed.Id, true, "CD Jane"), Ct);
        (configured.IsSuccess, StreamLength(seed)).Should().Be((true, before + 1));
    }

    [Fact]
    public async Task The_task_round_lifecycle_handlers_append_their_event_and_surface_a_refused_append()
    {
        var seed = await SeedAsync();
        await DrawAsync(seed);
        var before = StreamLength(seed);
        var failing = new AppendFailingEventStore(seed.Store);
        var clock = new FakeClock(Now);

        var refusals = new[]
        {
            await new CompleteTaskRoundHandler(failing, clock, TestActor.CurrentUser).HandleAsync(new CompleteTaskRound(seed.Id, 0, 1, 1), Ct),
            await new AnnulTaskRoundHandler(failing, clock, TestActor.CurrentUser).HandleAsync(new AnnulTaskRound(seed.Id, 0, 1, 1, "wind"), Ct),
        };
        refusals.Select(r => (r.IsFailure, r.Code)).Should().AllBeEquivalentTo((true, AppendFailingEventStore.DefaultCode));
        StreamLength(seed).Should().Be(before);

        (await new CompleteTaskRoundHandler(seed.Store, clock, TestActor.CurrentUser).HandleAsync(new CompleteTaskRound(seed.Id, 0, 1, 1), Ct))
            .IsSuccess.Should().BeTrue();
        seed.Store.Streams[seed.Id.Value][^1].Should().BeOfType<TaskRoundCompleted>();

        var reopenRefused = await new ReopenTaskRoundHandler(failing, clock, TestActor.CurrentUser).HandleAsync(new ReopenTaskRound(seed.Id, 0, 1, 1, "late score"), Ct);
        (reopenRefused.IsFailure, reopenRefused.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
        (await new ReopenTaskRoundHandler(seed.Store, clock, TestActor.CurrentUser).HandleAsync(new ReopenTaskRound(seed.Id, 0, 1, 1, "late score"), Ct))
            .IsSuccess.Should().BeTrue();
        seed.Store.Streams[seed.Id.Value][^1].Should().BeOfType<TaskRoundReopened>();

        (await new AnnulTaskRoundHandler(seed.Store, clock, TestActor.CurrentUser).HandleAsync(new AnnulTaskRound(seed.Id, 0, 1, 1, "wind"), Ct))
            .IsSuccess.Should().BeTrue();
        seed.Store.Streams[seed.Id.Value][^1].Should().BeOfType<TaskRoundAnnulled>();
    }
}
