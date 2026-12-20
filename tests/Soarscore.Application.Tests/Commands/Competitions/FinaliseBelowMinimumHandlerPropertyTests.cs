// Through the handler and a fake store: the command's BelowMinimumReason reaches the recorded
// Finalisation, the declared results are the scored ones whatever the reason, and a refusal appends
// nothing. Fields of 1..8 pilots, 1..4 rounds, every shortfall from one round short to nothing flown.

using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class FinaliseBelowMinimumHandlerPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 18, 9, 0, 0, TimeSpan.Zero);

    private static Result<CompetitionId> Finalise(FakeEventStore store, FakeEntryQuery entryQuery, CompetitionId id, string? reason) =>
        new FinaliseCompetitionHandler(store, entryQuery, new FakeClock(Now), TestActor.CurrentUser)
            .HandleAsync(new FinaliseCompetition(id, "CD", reason), TestContext.Current.CancellationToken)
            .GetAwaiter()
            .GetResult();

    [Fact]
    public void A_reason_below_the_minimum_is_recorded_beside_the_unmet_minimum_and_the_declared_results_are_still_the_scored_ones()
    {
        (from fieldSize in Gen.Int[1, 8]
         from rounds in Gen.Int[2, 4]
         from flown in Gen.Int[1, rounds - 1]
         select (fieldSize, rounds, flown))
        .Sample(t =>
        {
            var store = new FakeEventStore();
            var entryQuery = new FakeEntryQuery();
            var (id, competition, entries) = FinaliseCompetitionPropertyTests.Seed(
                store, entryQuery, t.fieldSize, t.rounds, minRounds: t.rounds, roundsToComplete: t.flown);

            var result = Finalise(store, entryQuery, id, "Rain stopped play");

            result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
            var finalisation = store.Streams[id.Value][^1].Should().BeOfType<Finalised>().Subject.Finalisation;
            finalisation.BelowMinimumReason.Should().Be("Rain stopped play");
            finalisation.UnmetMinima.Should().ContainSingle().Which.Should().BeEquivalentTo(
                new UnmetMinimum { PhaseOrdinal = 0, Minimum = ValidityMinimum.MinRounds, Required = t.rounds, Achieved = t.flown });

            var scored = ScoringService.ScoreCompetition(competition, entries).Value;
            finalisation.DeclaredResults.Should().HaveCount(t.fieldSize);
            finalisation.DeclaredResults.Should().OnlyContain(d =>
                d.Aggregate == scored.Scores[d.CompetitorRef.ToString()].Score
                && d.Placing == scored.Placings[d.CompetitorRef.ToString()]);
        });
    }

    [Fact]
    public void A_refusal_appends_nothing_whether_the_reason_is_blank_unneeded_or_nothing_has_flown()
    {
        (from fieldSize in Gen.Int[1, 8]
         from rounds in Gen.Int[1, 4]
         from scenario in Gen.OneOf("blankBelow", "reasonNotNeeded", "nothingFlown")
         select (fieldSize, rounds, scenario))
        .Sample(t =>
        {
            var store = new FakeEventStore();
            var entryQuery = new FakeEntryQuery();
            var (minRounds, flown, reason, expectedCode) = t.scenario switch
            {
                "blankBelow" => (t.rounds + 1, t.rounds, "   ", "finalise.notEnoughRounds"),
                "reasonNotNeeded" => (t.rounds, t.rounds, "Not needed", "finalise.reasonNotNeeded"),
                _ => (t.rounds, 0, "Rain before round 1 closed", "finalise.notEnoughRounds"),
            };
            var (id, _, _) = FinaliseCompetitionPropertyTests.Seed(
                store, entryQuery, t.fieldSize, t.rounds, minRounds: minRounds, roundsToComplete: flown);
            var before = store.Streams[id.Value].Count;

            var result = Finalise(store, entryQuery, id, reason);

            result.IsFailure.Should().BeTrue();
            result.Code.Should().Be(expectedCode);
            store.Streams[id.Value].Should().HaveCount(before);
        });
    }
}
