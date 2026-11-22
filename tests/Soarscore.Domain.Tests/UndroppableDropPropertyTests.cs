using System.Collections.Concurrent;
using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// PhaseAggregator's drop-worst when cells carry the Undroppable marker (the
/// opt-in that keeps a zero from a listed infraction in the total). An
/// independent oracle re-derives the dropped cells from the cell list: marked
/// cells are not candidates, the rest sort by score then the policy's tie-break.
/// The generator is built to reach: marked cells that are the lowest in their
/// group, ties at the drop boundary, fewer eligible cells than DropCount, a
/// marked cell sharing a multi-task round with unmarked ones, and the 16-round
/// ceiling. Coverage is asserted, not just hoped for.
/// </summary>
public class UndroppableDropPropertyTests
{
    private const string Listed = "propellerTurningAfterRun";

    private readonly record struct Cell(int Round, int Task, decimal Score, bool Marked);

    internal sealed class Coverage
    {
        private readonly ConcurrentDictionary<string, byte> labels = new();

        public void Hit(string label) => this.labels.TryAdd(label, 0);

        public void RequireReached(params string[] expected) =>
            expected.Where(label => !this.labels.ContainsKey(label)).Should().BeEmpty(
                "branches [{0}] were never reached; hit: [{1}]",
                string.Join(", ", expected), string.Join(", ", this.labels.Keys));
    }

    // Tie-heavy scores (multiples of 100 from a tiny set) interleaved with arbitrary ones.
    private static readonly Gen<decimal> ScoreValue = Gen.Frequency(
        (3, Gen.Int[0, 3].Select(i => i * 100m)),
        (1, Gen.Int[0, 100_000].Select(i => i / 100m)));

    private static readonly Gen<DropDimension> AnyDimension =
        Gen.Bool.Select(b => b ? DropDimension.ByRound : DropDimension.ByTask);

    private static readonly Gen<DropTieBreak> AnyTieBreak =
        Gen.Bool.Select(b => b ? DropTieBreak.Latest : DropTieBreak.Earliest);

    private static Gen<Cell[]> Cells(int markedPercent, int maxTasks = 2) =>
        from rounds in Gen.Frequency((4, Gen.Int[2, 8]), (1, Gen.Int[14, 16]))
        from tasks in Gen.Int[1, maxTasks]
        from scores in ScoreValue.Array[rounds * tasks]
        from marks in Gen.Int[0, 99].Array[rounds * tasks]
        select Enumerable.Range(0, rounds * tasks)
            .Select(i => new Cell(i / tasks + 1, i % tasks + 1, scores[i], marks[i] < markedPercent))
            .ToArray();

    private static readonly Gen<(int DropCount, DropTieBreak TieBreak)> PolicyShape =
        from dropCount in Gen.Int[1, 3]
        from tieBreak in AnyTieBreak
        select (dropCount, tieBreak);

    private static string Code(int task) => ((char)('A' + task - 1)).ToString();

    private static (ImmutableArray<RoundData> Rounds, Dictionary<string, TaskRoundScore> Scores) Build(Cell[] cells)
    {
        var tasksPerRound = cells.Max(c => c.Task);
        var rounds = cells.Select(c => c.Round).Distinct().OrderBy(r => r)
            .Select(r => new RoundData(r,
                [.. Enumerable.Range(1, tasksPerRound)
                    .Select(t => new TaskRoundData(t, Code(t), TaskRoundState.Complete))]))
            .ToImmutableArray();
        var scores = cells.ToDictionary(
            c => $"{c.Round}|{c.Task}",
            c => new TaskRoundScore(Code(c.Task), c.Round, c.Task, c.Score, c.Marked));
        return (rounds, scores);
    }

    private static PhaseDefinition Phase(DropPolicy policy, int tasksPerRound = 1) => new()
    {
        Ordinal = 1,
        Type = PhaseType.Preliminary,
        Validity = new ValidityRule { MinRounds = 1 },
        Rounds = new RoundComposition { TasksPerRound = tasksPerRound },
        Drops = [policy],
        Tasks = [],
    };

    private static DropPolicy Policy(
        DropDimension dimension, int dropCount, DropTieBreak tieBreak, bool withList = true,
        int? roundsGate = null, int? resultsGate = null) => new()
        {
            Dimension = dimension,
            DropCount = dropCount,
            TieBreak = tieBreak,
            ApplyWhenRoundsCompletedAtLeast = roundsGate,
            ApplyWhenResultsAtLeast = resultsGate,
            UndroppableInfractions = withList ? [Listed] : null,
        };

    private static PhaseScores Run(Cell[] cells, DropPolicy policy)
    {
        var (rounds, scores) = Build(cells);
        var tasksPerRound = cells.Max(c => c.Task);
        return PhaseAggregator.Aggregate("C", Phase(policy, tasksPerRound), rounds, scores);
    }

    /// <summary>The (round, task) pairs the rule says go, derived from the cells alone.</summary>
    private static HashSet<(int Round, int Task)> OracleDropped(
        Cell[] cells, DropDimension dimension, int dropCount, DropTieBreak tieBreak)
    {
        int Tie(int round) => tieBreak == DropTieBreak.Latest ? -round : round;

        if (dimension == DropDimension.ByTask)
        {
            return [.. cells.GroupBy(c => c.Task).SelectMany(g => g
                .Where(c => !c.Marked)
                .OrderBy(c => c.Score).ThenBy(c => Tie(c.Round))
                .Take(dropCount)
                .Select(c => (c.Round, c.Task)))];
        }

        var droppedRounds = cells.GroupBy(c => c.Round)
            .Where(g => g.All(c => !c.Marked))
            .Select(g => (Round: g.Key, Total: g.Sum(c => c.Score)))
            .OrderBy(x => x.Total).ThenBy(x => Tie(x.Round))
            .Take(dropCount)
            .Select(x => x.Round)
            .ToHashSet();
        return [.. cells.Where(c => droppedRounds.Contains(c.Round)).Select(c => (c.Round, c.Task))];
    }

    private static int EligibleUnits(Cell[] cells, DropDimension dimension) =>
        dimension == DropDimension.ByTask
            ? cells.Count(c => !c.Marked)
            : cells.GroupBy(c => c.Round).Count(g => g.All(c => !c.Marked));

    private static void Classify(Coverage coverage, Cell[] cells, DropDimension dimension, int dropCount)
    {
        coverage.Hit(dimension == DropDimension.ByTask ? "byTask" : "byRound");
        if (cells.Any(c => c.Marked))
        {
            coverage.Hit("markedPresent");
        }

        if (cells.Select(c => c.Round).Distinct().Count() >= 14)
        {
            coverage.Hit("scaleCeiling");
        }

        if (cells.Max(c => c.Task) > 1 && dimension == DropDimension.ByRound
            && cells.GroupBy(c => c.Round).Any(g => g.Any(c => c.Marked) && g.Any(c => !c.Marked)))
        {
            coverage.Hit("markedSharesRoundWithUnmarked");
        }

        var groups = dimension == DropDimension.ByTask
            ? cells.GroupBy(c => c.Task).Select(g => g.ToArray()).ToArray()
            : [cells];
        foreach (var group in groups)
        {
            var eligible = dimension == DropDimension.ByTask
                ? group.Where(c => !c.Marked).OrderBy(c => c.Score).ToArray()
                : group.GroupBy(c => c.Round).Where(g => g.All(c => !c.Marked))
                    .Select(g => new Cell(g.Key, 1, g.Sum(c => c.Score), false)).OrderBy(c => c.Score).ToArray();
            if (group.Any(c => c.Marked) && eligible.Length > 0
                && group.Where(c => c.Marked).Min(c => c.Score) < eligible[0].Score)
            {
                coverage.Hit("markedBelowEveryEligible");
            }

            if (eligible.Length > dropCount && eligible[dropCount - 1].Score == eligible[dropCount].Score)
            {
                coverage.Hit("tieAtDropBoundary");
            }
        }

        if (EligibleUnits(cells, dimension) < dropCount * (dimension == DropDimension.ByTask ? cells.Max(c => c.Task) : 1)
            && cells.Any(c => c.Marked))
        {
            coverage.Hit("fewerEligibleThanDropCount");
        }
    }

    private static void ForEachDimension(
        int markedPercent, Action<Cell[], DropDimension, int, DropTieBreak, Coverage> body, params string[] required)
    {
        var coverage = new Coverage();
        (from dimension in AnyDimension
         from cells in Cells(markedPercent)
         from shape in PolicyShape
         select (dimension, cells, shape))
        .Sample(t =>
        {
            Classify(coverage, t.cells, t.dimension, t.shape.DropCount);
            body(t.cells, t.dimension, t.shape.DropCount, t.shape.TieBreak, coverage);
        });
        coverage.RequireReached(required);
    }

    // ------------------------------------------------------------ invariants

    [Fact]
    public void The_aggregate_is_the_sum_of_cells_less_the_dropped_cells_and_no_dropped_cell_is_undroppable()
    {
        ForEachDimension(35, (cells, dimension, dropCount, tieBreak, _) =>
        {
            var result = Run(cells, Policy(dimension, dropCount, tieBreak));

            result.DroppedScores.Should().OnlyContain(d => !d.Undroppable);
            result.Aggregate.Should().Be(cells.Sum(c => c.Score) - result.DroppedScores.Sum(d => d.Score));
            result.AllScores.Should().HaveCount(cells.Length);
        }, "byRound", "byTask", "markedPresent", "markedBelowEveryEligible", "scaleCeiling");
    }

    [Fact]
    public void The_dropped_cells_are_the_lowest_eligible_cells_with_the_tie_break_unchanged()
    {
        ForEachDimension(35, (cells, dimension, dropCount, tieBreak, _) =>
        {
            var result = Run(cells, Policy(dimension, dropCount, tieBreak));

            result.DroppedScores.Select(d => (d.RoundOrdinal, d.TaskOrdinal)).Should()
                .BeEquivalentTo(OracleDropped(cells, dimension, dropCount, tieBreak));
        }, "byRound", "byTask", "markedBelowEveryEligible", "tieAtDropBoundary");
    }

    [Fact]
    public void With_fewer_eligible_cells_than_the_drop_count_only_those_are_dropped_and_no_undroppable_cell_is_taken()
    {
        // 70% marked: most groups have fewer eligible cells than the 1..3 DropCount.
        ForEachDimension(70, (cells, dimension, dropCount, tieBreak, _) =>
        {
            var result = Run(cells, Policy(dimension, dropCount, tieBreak));
            var expected = OracleDropped(cells, dimension, dropCount, tieBreak);

            result.DroppedScores.Should().HaveCount(expected.Count);
            result.DroppedScores.Should().OnlyContain(d => !d.Undroppable);
            result.Aggregate.Should().Be(
                cells.Sum(c => c.Score) - cells.Where(c => expected.Contains((c.Round, c.Task))).Sum(c => c.Score));
        }, "byRound", "byTask", "fewerEligibleThanDropCount", "markedPresent");
    }

    [Fact]
    public void On_a_by_round_drop_a_round_is_undroppable_if_any_of_its_cells_is()
    {
        var coverage = new Coverage();
        (from cells in Cells(25, maxTasks: 3)
         from shape in PolicyShape
         select (cells, shape))
        .Sample(t =>
        {
            Classify(coverage, t.cells, DropDimension.ByRound, t.shape.DropCount);
            var result = Run(t.cells, Policy(DropDimension.ByRound, t.shape.DropCount, t.shape.TieBreak));

            var droppedRounds = result.DroppedScores.Select(d => d.RoundOrdinal).Distinct().ToHashSet();
            var markedRounds = t.cells.Where(c => c.Marked).Select(c => c.Round).ToHashSet();
            droppedRounds.Overlaps(markedRounds).Should().BeFalse();
            // A dropped round goes whole: every one of its cells.
            result.DroppedScores.Should().HaveCount(
                t.cells.Count(c => droppedRounds.Contains(c.Round)));
        });
        coverage.RequireReached("markedSharesRoundWithUnmarked", "markedBelowEveryEligible");
    }

    [Fact]
    public void An_undroppable_cell_still_counts_toward_both_drop_gates()
    {
        // Gates set exactly at the number of rounds flown: filtering the marked
        // cell out of the counts would fall one short and skip the drop.
        var coverage = new Coverage();
        (from dimension in AnyDimension
         from rounds in Gen.Int[3, 16]
         from scores in ScoreValue.Array[rounds]
         from marked in Gen.Int[0, 15]
         from tieBreak in AnyTieBreak
         select (dimension, rounds, scores, markedRound: marked % rounds + 1, tieBreak))
        .Sample(t =>
        {
            var cells = Enumerable.Range(1, t.rounds)
                .Select(r => new Cell(r, 1, t.scores[r - 1], r == t.markedRound))
                .ToArray();
            coverage.Hit(t.dimension.ToString());

            var result = Run(cells, Policy(t.dimension, 1, t.tieBreak, roundsGate: t.rounds, resultsGate: t.rounds));

            result.DroppedScores.Should().ContainSingle(
                "the gates are met by every round flown, the undroppable one included");
            result.DroppedScores.Single().RoundOrdinal.Should().Be(
                OracleDropped(cells, t.dimension, 1, t.tieBreak).Single().Round);
        });
        coverage.RequireReached("ByRound", "ByTask");
    }

    [Fact]
    public void A_null_infraction_list_and_unmarked_cells_drop_exactly_as_the_plain_lowest_cell_rule()
    {
        var coverage = new Coverage();
        (from dimension in AnyDimension
         from cells in Cells(markedPercent: 0)
         from shape in PolicyShape
         select (dimension, cells, shape))
        .Sample(t =>
        {
            Classify(coverage, t.cells, t.dimension, t.shape.DropCount);
            var result = Run(t.cells, Policy(t.dimension, t.shape.DropCount, t.shape.TieBreak, withList: false));

            result.DroppedScores.Select(d => (d.RoundOrdinal, d.TaskOrdinal)).Should()
                .BeEquivalentTo(OracleDropped(t.cells, t.dimension, t.shape.DropCount, t.shape.TieBreak));
            result.Aggregate.Should().Be(t.cells.Sum(c => c.Score) - result.DroppedScores.Sum(d => d.Score));
        });
        coverage.RequireReached("byRound", "byTask", "tieAtDropBoundary", "scaleCeiling");
    }
}
