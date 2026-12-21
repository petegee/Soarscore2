using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Candidate groups arrive best first (worst pairing, pairing sum, field order) within the pairing
/// ceiling and the protection budget; a spent step budget yields the greedy group instead.</summary>
public class GroupCandidatesOracleTests
{
    private sealed record Case(
        int PilotCount, int[][] History, (int A, int B)[] Protected, int[] Pool, int Size, int Ceiling, int Budget, bool[]? Forbidden);

    // Built to reach: size 0, 1 and 2..4; no history and repeated pairings; protected pairs;
    // a forbidden first-group mask; ceilings below, at and above the highest repeat count.
    private static readonly Gen<Case> Cases =
        from pilotCount in Gen.Int[2, 9]
        from history in Gen.Int[0, pilotCount - 1].Array[2, 5].Select(members => members.Distinct().Order().ToArray()).Array[0, 10]
        from protectedPairs in Gen.Int[0, pilotCount - 1].Select(Gen.Int[0, pilotCount - 1]).Array[0, 4]
        from poolMask in Gen.Bool.Array[pilotCount]
        from size in Gen.Int[0, 4]
        from ceiling in Gen.Int[1, 4]
        from budget in Gen.Int[0, 3]
        from useForbidden in Gen.Bool
        from forbiddenMask in Gen.Bool.Array[pilotCount]
        select new Case(
            pilotCount,
            [.. history.Where(members => members.Length >= 2)],
            [.. protectedPairs.Where(p => p.Item1 != p.Item2)],
            [.. Enumerable.Range(0, pilotCount).Where(pilot => poolMask[pilot])],
            size, ceiling, budget, useForbidden ? forbiddenMask : null);

    private static PairTable TableOf(Case c)
    {
        var table = new PairTable(c.PilotCount, c.Protected);
        foreach (var group in c.History)
        {
            table.Record(group);
        }

        return table;
    }

    private static IEnumerable<int[]> Combinations(int[] open, int size) =>
        size == 0
            ? [[]]
            : open.SelectMany((pilot, index) => Combinations(open[(index + 1)..], size - 1).Select(rest => (int[])[pilot, .. rest]));

    private static (int Worst, int Sum, int Violations) Measure(PairTable table, int[] members)
    {
        var resultants = members
            .SelectMany((a, index) => members.Skip(index + 1).Select(b => table.Count(a, b) + 1))
            .ToArray();
        var violations = members
            .SelectMany((a, index) => members.Skip(index + 1).Where(b => table.IsProtected(a, b)))
            .Count();
        return (resultants.DefaultIfEmpty(0).Max(), resultants.Sum(), violations);
    }

    private static List<(int[] Members, int Violations)> Expected(PairTable table, Case c)
    {
        var open = c.Forbidden is null ? c.Pool : [.. c.Pool.Where(pilot => !c.Forbidden[pilot])];
        if (c.Size < 2)
        {
            return [.. Combinations(open, c.Size).Select(members => (members, 0))];
        }

        return [.. Combinations(open, c.Size)
            .Select(members => (Members: members, Measure: Measure(table, members)))
            .Where(x => x.Measure.Worst <= c.Ceiling && x.Measure.Violations <= c.Budget)
            .OrderBy(x => x.Measure.Worst).ThenBy(x => x.Measure.Sum)
            .Select(x => (x.Members, x.Measure.Violations))];
    }

    private static List<(int[] Members, int Violations)> Greedy(PairTable table, Case c)
    {
        var open = c.Forbidden is null ? c.Pool : [.. c.Pool.Where(pilot => !c.Forbidden[pilot])];
        if (open.Length < c.Size)
        {
            return [];
        }

        var picked = new List<int>();
        var remaining = open.ToList();
        while (picked.Count < c.Size)
        {
            var next = remaining.MinBy(pilot =>
            {
                var resultants = picked.Select(member => table.Count(member, pilot) + 1).ToList();
                return (picked.Count(member => table.IsProtected(member, pilot)), resultants.DefaultIfEmpty(0).Max(), resultants.Sum());
            });
            picked.Add(next);
            remaining.Remove(next);
        }

        var group = picked.Order().ToArray();
        var violations = Measure(table, group).Violations;
        return violations <= c.Budget ? [(group, violations)] : [];
    }

    private static List<(int[] Members, int Violations)> Run(PairTable table, Case c, long stepLimit, bool fill) =>
        [.. new GroupCandidates(table, new StepBudget(stepLimit), c.Size, c.PilotCount)
            .Candidates(c.Pool, c.Ceiling, c.Budget, c.Forbidden, fill)
            .Select(candidate => (candidate.Members.ToArray(), candidate.Violations))];

    private static void ShouldEqual(List<(int[] Members, int Violations)> actual, List<(int[] Members, int Violations)> expected)
    {
        actual.Select(a => (string.Join(',', a.Members), a.Violations))
            .Should().Equal(expected.Select(e => (string.Join(',', e.Members), e.Violations)));
    }

    [Fact]
    public void Candidates_are_every_group_within_the_ceiling_and_budget_ordered_by_worst_pairing_then_sum_then_field_order()
    {
        Cases.Sample(c =>
        {
            var table = TableOf(c);

            ShouldEqual(Run(table, c, long.MaxValue, fill: false), Expected(table, c));
            ShouldEqual(Run(table, c, long.MaxValue, fill: true), Expected(table, c));
        }, iter: 1500);
    }

    [Fact]
    public void A_spent_step_budget_yields_only_the_greedy_group_and_only_when_asked_to_fill()
    {
        Cases.Where(c => c.Size >= 2).Sample(c =>
        {
            var table = TableOf(c);

            ShouldEqual(Run(table, c, 0, fill: false), []);
            ShouldEqual(Run(table, c, 0, fill: true), Greedy(table, c));
        }, iter: 1500);
    }

    // The step count is the search's clock: the same inputs always stop at the same step, so a fixed
    // case pins how many steps a full enumeration costs.
    [Theory]
    [InlineData(6, "", 3, 1, 68L)]
    [InlineData(7, "0,1,2;3,4,5;0,3,6", 3, 2, 379L)]
    [InlineData(8, "0,1,2,3;4,5,6,7;0,4,1,5;2,6,3,7", 4, 2, 426L)]
    public void A_full_enumeration_always_costs_the_same_number_of_steps(int pilotCount, string history, int size, int ceiling, long steps)
    {
        ArgumentNullException.ThrowIfNull(history);
        var table = new PairTable(pilotCount, [(0, 1)]);
        foreach (var group in history.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            table.Record([.. group.Split(',').Select(int.Parse)]);
        }

        var budget = new StepBudget(long.MaxValue);
        _ = new GroupCandidates(table, budget, size, pilotCount)
            .Candidates([.. Enumerable.Range(0, pilotCount)], ceiling, 1, null, false)
            .Count();

        budget.Used.Should().Be(steps);
    }

    [Fact]
    public void A_step_budget_is_exhausted_only_once_it_has_spent_more_than_its_limit()
    {
        var budget = new StepBudget(5);

        budget.Spend(5);
        var atLimit = budget.Exhausted;
        budget.Spend(1);

        atLimit.Should().BeFalse();
        budget.Exhausted.Should().BeTrue();
    }
}
