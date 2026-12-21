// A recorded penalty is one PenaltyRecorded with recorder, effect, amount and reason; a refusal
// surfaces its code and appends nothing.

using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class RecordDiscretionaryPenaltyHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 9, 0, 0, TimeSpan.Zero);
    private static readonly TaskRoundCoordinate Round1 = new(0, 1, 1);
    private const string ValidReason = "unsporting conduct at the launch point";

    private static AdoptedRules SampleAdoptedRules() =>
        new()
        {
            Definition = SeedF5K.Definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SeedF5K.Definition.Version,
            AdoptedAt = Now,
        };

    /// <summary>CompetitionCreated → CompetitorRegistered → PhaseDrawn, one competitor in one group.</summary>
    private static (FakeEventStore Store, CompetitionId CompetitionId, CompetitorId CompetitorId) SeedCompetition()
    {
        var store = new FakeEventStore();
        var competitionId = CompetitionId.New();
        var created = new CompetitionCreated(
            competitionId, "Club Champs 2026", "Auckland",
            new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", SampleAdoptedRules(), Now);
        store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        var competitor = new Competitor
        {
            Id = CompetitorId.New(),
            PersonRef = PersonId.New(),
            CompetitorNumber = 1,
            RegisteredAt = Now,
        };
        store.AppendAsync(competitionId.Value, ExpectedVersion.Exact(1), TestActor.Value, [new CompetitorRegistered(competitor, Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        var group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [competitor.Id] };
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "A", Groups = [group] };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        store.AppendAsync(competitionId.Value, ExpectedVersion.Exact(2), TestActor.Value,
            [new PhaseDrawn(0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, [round], Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        return (store, competitionId, competitor.Id);
    }

    private static RecordDiscretionaryPenalty Deduct(CompetitionId competition, CompetitorId competitor, decimal? points, string? reason, TaskRoundCoordinate? taskRound = null) =>
        new(competition, competitor, taskRound, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), reason!, "the contest director");

    [Fact]
    public void Every_recorded_discretionary_penalty_is_appended_with_its_recorder_effect_amount_and_reason()
    {
        var kinds = Gen.OneOf("deduct", "disqualify", "zeroRound", "zeroTask");
        var points = Gen.Int[1, 500];
        var bys = Gen.OneOf(null, "the contest director");
        var taskRoundsForDeduct = Gen.OneOf(null, Round1);

        var gen = from kind in kinds
                  from amount in points
                  from byValue in bys
                  from taskRoundForDeduct in taskRoundsForDeduct
                  select (kind, amount: (decimal)amount, byValue, taskRoundForDeduct);

        gen.Sample(t =>
        {
            var (kind, amount, byValue, taskRoundForDeduct) = t;
            var (store, competitionId, competitorId) = SeedCompetition();
            var recorder = new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), HeldRoles: [PersonRole.Organiser], Provider: "test", Subject: "recorder");
            var handler = new RecordDiscretionaryPenaltyHandler(store, recorder);

            var effect = kind switch
            {
                "deduct" => new PenaltyEffectSpec(PenaltyEffect.DeductPoints, amount),
                "disqualify" => new PenaltyEffectSpec(PenaltyEffect.Disqualify),
                "zeroRound" => new PenaltyEffectSpec(PenaltyEffect.ZeroRound),
                _ => new PenaltyEffectSpec(PenaltyEffect.ZeroTask),
            };
            var taskRound = kind switch
            {
                "deduct" => taskRoundForDeduct,
                "disqualify" => null,
                _ => Round1,
            };

            var result = handler.HandleAsync(
                new RecordDiscretionaryPenalty(competitionId, competitorId, taskRound, effect, ValidReason, byValue),
                TestContext.Current.CancellationToken).GetAwaiter().GetResult();

            result.IsSuccess.Should().BeTrue();
            result.Value.Should().Be(competitionId);

            var stream = store.Streams[competitionId.Value];
            stream.Should().HaveCount(4); // Created + Registered + Drawn + PenaltyRecorded
            var recorded = stream[3].Should().BeOfType<PenaltyRecorded>().Subject;
            recorded.Penalty.InfractionType.Should().BeNull();
            recorded.Penalty.Scope.Should().Be(taskRound is null ? PenaltyScope.Competition : PenaltyScope.TaskRound);
            recorded.Penalty.CompetitorRef.Should().Be(competitorId);
            recorded.Penalty.TaskRound.Should().Be(taskRound);
            recorded.Penalty.Discretionary.Should().Be(effect);
            recorded.Penalty.Reason.Should().Be(ValidReason);
            recorded.Penalty.By.Should().Be(byValue);

            // The audit trail holds the signed-in recorder against the event.
            var read = store.ReadStreamAsync(competitionId.Value, 0, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
            var appended = read.Value[^1];
            appended.Actor.Should().NotBeNull();
            appended.Actor!.Kind.Should().Be(ActorKind.Person);
            appended.Actor.PersonId.Should().Be(recorder.PersonId);
        });
    }

    // Each refusal names the defect code the contract fixes; a refused record appends nothing.
    private static readonly (string Code, Func<CompetitionId, CompetitorId, RecordDiscretionaryPenalty> Build)[] Refusals =
    [
        ("recordDiscretionaryPenalty.reasonRequired", (c, p) => Deduct(c, p, 100m, reason: null)),
        ("recordDiscretionaryPenalty.reasonRequired", (c, p) => Deduct(c, p, 100m, reason: "   ")),
        ("recordDiscretionaryPenalty.amountRequired", (c, p) => Deduct(c, p, null, ValidReason)),
        ("recordDiscretionaryPenalty.amountNotPositive", (c, p) => Deduct(c, p, 0m, ValidReason)),
        ("recordDiscretionaryPenalty.amountNotPositive", (c, p) => Deduct(c, p, -10m, ValidReason)),
        ("recordDiscretionaryPenalty.zeroFlightRefused", (c, p) => new(c, p, Round1, new PenaltyEffectSpec(PenaltyEffect.ZeroFlight), ValidReason, null)),
        ("recordDiscretionaryPenalty.effectNotDefined", (c, p) => new(c, p, null, new PenaltyEffectSpec((PenaltyEffect)99), ValidReason, null)),
        ("recordDiscretionaryPenalty.zeroEffectRequiresTaskRound", (c, p) => new(c, p, null, new PenaltyEffectSpec(PenaltyEffect.ZeroRound), ValidReason, null)),
        ("competition.competitor.notFound", (c, _) => Deduct(c, CompetitorId.New(), 100m, ValidReason)),
    ];

    [Fact]
    public void Every_refused_discretionary_penalty_surfaces_its_defect_code_and_appends_nothing()
    {
        Gen.OneOf(Refusals).Sample(refusal =>
        {
            var (store, competitionId, competitorId) = SeedCompetition();
            var appendsBefore = store.AppendCallCount;
            var handler = new RecordDiscretionaryPenaltyHandler(store, TestActor.CurrentUser);

            var result = handler.HandleAsync(refusal.Build(competitionId, competitorId), TestContext.Current.CancellationToken)
                .GetAwaiter().GetResult();

            result.IsFailure.Should().BeTrue();
            result.Code.Should().Be(refusal.Code);
            store.AppendCallCount.Should().Be(appendsBefore, "a refused penalty is not stored in the audit trail");
        });
    }

    [Fact]
    public async Task Recording_a_discretionary_penalty_surfaces_a_refused_append()
    {
        var (store, competitionId, competitorId) = SeedCompetition();
        var handler = new RecordDiscretionaryPenaltyHandler(new AppendFailingEventStore(store), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            Deduct(competitionId, competitorId, 10m, ValidReason), TestContext.Current.CancellationToken);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }
}
