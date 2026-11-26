// kanban/completed/phase-drawn-steel-thread-plan.md WI-4. The handler-level
// companion to Soarscore.Domain.Tests's PhaseDrawPropertyTests (WI-2,
// invariant 1): this drives the real async DrawPhaseHandler.HandleAsync
// against a FakeEventStore, not just Competition.DrawPhase directly, so it
// proves the field-size correctness of a real draw survives the
// load->decide->append handler plumbing, end to end.
//
// Exercises F3J only (Soarscore.SeedData.SeedF3J.Definition), because F3J
// has a literal, non-parameterised MinPerGroup (6 — see F3J.6.1). This test
// deliberately does NOT assert anything about F5K, F5L or NZ Class M, whose
// MinPerGroup is a Parameter (NumberOrParam.Param), not a literal — those
// classes cannot succeed a draw until a future BindParameter thread exists
// to resolve the parameter first (drawPhase.parameterUnbound otherwise). Do
// not "fix" this test into asserting those classes succeed.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class DrawPhasePropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 6, 9, 0, 0, TimeSpan.Zero);
    private static readonly ClassDefinition F3J = SeedF3J.Definition; // literal MinPerGroup = 6
    private const int MinPerGroup = 6;

    private static AdoptedRules SampleAdoptedRules() =>
        new()
        {
            Definition = F3J,
            SourceClassId = "content-hash-abc123",
            SourceVersion = F3J.Version,
            AdoptedAt = Now,
        };

    private static CompetitionId SeedCompetition(FakeEventStore store)
    {
        var id = CompetitionId.New();
        var created = new CompetitionCreated(
            id, "Draw Property Test Comp", "Nowhere", new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", SampleAdoptedRules(), Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return id;
    }

    // Starts at version 1, not 0: the stream already carries one event
    // (CompetitionCreated) by the time this runs — same starting point
    // DrawPhaseHandlerTests.SeedRegisteredCompetitors uses explicitly.
    private static ImmutableArray<CompetitorId> SeedRegisteredCompetitors(FakeEventStore store, CompetitionId competitionId, int count)
    {
        var ids = ImmutableArray.CreateBuilder<CompetitorId>(count);
        foreach (var i in Enumerable.Range(0, count))
        {
            var competitor = new Competitor
            {
                Id = CompetitorId.New(),
                PersonRef = PersonId.New(),
                CompetitorNumber = i + 1,
                RegisteredAt = Now,
            };
            var append = store.AppendAsync(competitionId.Value, ExpectedVersion.Exact(i + 1), TestActor.Value, [new CompetitorRegistered(competitor, Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
            append.IsSuccess.Should().BeTrue();
            ids.Add(competitor.Id);
        }

        return ids.MoveToImmutable();
    }

    private static readonly Gen<int> FieldSize = Gen.Int[1, 20];
    private static readonly Gen<int> RoundCount = Gen.Int[1, 3];

    [Fact]
    public void DrawPhaseHandler_field_at_or_above_MinPerGroup_always_succeeds_with_every_competitor_grouped_every_round()
    {
        (from fieldSize in Gen.Int[MinPerGroup, 20]
         from rounds in RoundCount
         select (fieldSize, rounds))
        .Sample(t =>
        {
            var store = new FakeEventStore();
            var competitionId = SeedCompetition(store);
            var competitorIds = SeedRegisteredCompetitors(store, competitionId, t.fieldSize);
            var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

            var result = handler
                .HandleAsync(new DrawPhase(competitionId, t.rounds), TestContext.Current.CancellationToken)
                .GetAwaiter()
                .GetResult();

            result.IsSuccess.Should().BeTrue();

            // No minimum breached, so no minimum warning anywhere — the only
            // warnings possible are unavoidable back-to-backs (e.g. small
            // single-group fields): neither on the recorded event nor on the
            // synchronous channel.
            result.Advisories.Should().OnlyContain(w => w.Code == "drawPhase.backToBackUnavoidable");

            var stream = store.Streams[competitionId.Value];
            var drawn = stream[^1].Should().BeOfType<PhaseDrawn>().Subject;
            drawn.Warnings.Should().OnlyContain(w => w.Code == "drawPhase.backToBackUnavoidable");
            drawn.Rounds.Length.Should().Be(t.rounds);

            foreach (var round in drawn.Rounds)
            {
                var grouped = round.TaskRounds
                    .SelectMany(taskRound => taskRound.Groups)
                    .SelectMany(group => group.CompetitorRefs)
                    .ToImmutableArray();

                grouped.Should().BeEquivalentTo(competitorIds, "every competitor must be grouped exactly once in every round");
                grouped.Length.Should().Be(competitorIds.Length);
            }
        });
    }

    [Fact]
    public void DrawPhaseHandler_field_below_the_SHOULD_MinPerGroup_succeeds_with_a_recorded_warning_and_forwarded_advisories()
    {
        // F3J.6.1 a)'s minimum is SHOULD-level (should-level-minima story
        // WI-2): the draw prescribes through with a recorded warning rather
        // than refusing with drawPhase.fieldTooSmall.
        (from fieldSize in Gen.Int[1, MinPerGroup - 1]
         from rounds in RoundCount
         select (fieldSize, rounds))
        .Sample(t =>
        {
            var store = new FakeEventStore();
            var competitionId = SeedCompetition(store);
            SeedRegisteredCompetitors(store, competitionId, t.fieldSize);
            var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

            var result = handler
                .HandleAsync(new DrawPhase(competitionId, t.rounds), TestContext.Current.CancellationToken)
                .GetAwaiter()
                .GetResult();

            result.IsSuccess.Should().BeTrue("a SHOULD breach draws with a warning");

            var stream = store.Streams[competitionId.Value];
            var drawn = stream[^1].Should().BeOfType<PhaseDrawn>().Subject;
            drawn.Warnings.Should().NotBeNull();
            var warnings = drawn.Warnings!;
            // One SHOULD-minimum entry per round, plus one unavoidable
            // back-to-back entry per boundary — a below-minimum field draws
            // one whole-field group per round, so every boundary overlaps.
            warnings.Where(w => w.Code == "drawPhase.fieldTooSmall").Should().HaveCount(t.rounds);
            warnings.Where(w => w.Code == "drawPhase.backToBackUnavoidable").Should().HaveCount(Math.Max(0, t.rounds - 1));
            warnings.Should().OnlyContain(w =>
                w.Code == "drawPhase.fieldTooSmall" || w.Code == "drawPhase.backToBackUnavoidable");
            warnings.First(w => w.Code == "drawPhase.fieldTooSmall").Message.Should().Contain($"eligible field ({t.fieldSize})");

            // The handler forwards the decide's advisories synchronously.
            result.Advisories.Should().Equal(warnings);
        });
    }

    [Fact]
    public void DrawPhaseHandler_appended_PhaseDrawn_folds_idempotently_when_applied_twice()
    {
        (from fieldSize in FieldSize
         from rounds in RoundCount
         select (fieldSize, rounds))
        .Sample(t =>
        {
            var store = new FakeEventStore();
            var competitionId = SeedCompetition(store);
            SeedRegisteredCompetitors(store, competitionId, t.fieldSize);
            var handler = new DrawPhaseHandler(store, new FakeClock(Now), TestActor.CurrentUser);

            var result = handler
                .HandleAsync(new DrawPhase(competitionId, t.rounds), TestContext.Current.CancellationToken)
                .GetAwaiter()
                .GetResult();

            // F3J's minimum is SHOULD-level (should-level-minima story WI-2),
            // so every field of at least one draws — below-minimum fields
            // with a recorded warning, covered by the dedicated test above.
            result.IsSuccess.Should().BeTrue(result.Code ?? "draw succeeded");

            var events = store.Streams[competitionId.Value];
            var priorEvents = events.Take(events.Count - 1);
            var priorState = priorEvents.Aggregate((Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e))!;
            var phaseDrawn = (PhaseDrawn)events[^1];

            // Idempotent replay (LADR-0001 §4.10): applying the same
            // PhaseDrawn event to the same prior Competition state twice,
            // independently, must reproduce an equal Phases[0] both times —
            // the fold is a pure function of (current, event), not something
            // that mutates hidden state or re-derives the draw differently
            // on a second pass. BeEquivalentTo, not Be: record/ImmutableArray
            // equality is backing-array identity, so Be would pass only
            // because both folds share the event's arrays — BeEquivalentTo
            // asserts the value idempotence the ADR actually promises.
            var first = priorState.Apply(phaseDrawn);
            var second = priorState.Apply(phaseDrawn);

            second.Phases[0].Should().BeEquivalentTo(first.Phases[0]);
        });
    }
}
