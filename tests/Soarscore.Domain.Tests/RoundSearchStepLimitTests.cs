using System.Collections.Immutable;
using System.Reflection;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A search that outruns its step limit still places every pilot once per round, counts each
/// exhausted round, and keeps repeat pairings low (C.16.2.6: any two pilots meet as few times as possible).</summary>
public class RoundSearchStepLimitTests
{
    [Fact]
    public void A_65_pilot_16_round_draw_in_groups_of_5_counts_its_exhausted_rounds_and_keeps_repeat_pairings_low()
    {
        ImmutableArray<CompetitorId> field = [.. Enumerable.Range(0, 65).Select(_ => CompetitorId.New())];

        var drawn = PhaseDraw.DrawPartitions(field, [.. Enumerable.Repeat(5, 16)], [], false, DummySetting.Off);

        drawn.Partitions.Should().HaveCount(16);
        drawn.Partitions.Should().AllSatisfy(round =>
            round.SelectMany(group => group).Should().BeEquivalentTo(field));

        var meetings = drawn.Partitions
            .SelectMany(round => round)
            .SelectMany(group => group.SelectMany((a, index) => group.Skip(index + 1)
                .Select(b => a.Value.CompareTo(b.Value) < 0 ? (a, b) : (b, a))))
            .GroupBy(pair => pair)
            .Select(pairings => pairings.Count())
            .ToArray();

        // The first round may spend 25 million steps proving its ceiling and each exhausted search halves the
        // next allowance; two of the sixteen rounds run out.
        drawn.ExhaustedRounds.Should().Be(2);
        meetings.Max().Should().BeLessThanOrEqualTo(3);
        meetings.Sum(count => count - 1).Should().BeLessThanOrEqualTo(275);
    }

    // Remembered dead ends keep this proof inside the limit; searching them again would run out.
    [Fact]
    public void A_21_pilot_12_round_draw_in_groups_of_3_finishes_every_round_inside_the_step_limit()
    {
        ImmutableArray<CompetitorId> field = [.. Enumerable.Range(0, 21).Select(_ => CompetitorId.New())];

        var drawn = PhaseDraw.DrawPartitions(field, [.. Enumerable.Repeat(3, 12)], [], false, DummySetting.Off);

        drawn.ExhaustedRounds.Should().Be(0);
        drawn.Partitions.Should().HaveCount(12);
        drawn.Partitions.Should().AllSatisfy(round =>
            round.SelectMany(group => group).Should().BeEquivalentTo(field));
    }

    [Fact]
    public void Dead_end_keys_are_equal_only_when_group_budget_and_every_pilot_word_match()
    {
        var comparer = DeadEndComparer();
        var key = Key(1, 2, 3, 4);

        comparer.Equals(key, Key(1, 2, 3, 4)).Should().BeTrue();
        comparer.Equals(key, Key(1, 3, 3, 4)).Should().BeFalse();
        comparer.Equals(key, Key(2, 2, 3, 4)).Should().BeFalse();
        comparer.Equals(key, Key(2, 3, 3, 4)).Should().BeFalse();
        comparer.Equals(key, Key(1, 2, 3, 5)).Should().BeFalse();
        comparer.Equals(Key(1, 2, 3), Key(2, 3, 3)).Should().BeFalse();
        comparer.Equals(Key(1, 2, 3), Key(1, 2, 4)).Should().BeFalse();
    }

    [Fact]
    public void Dead_end_keys_that_differ_in_group_budget_or_any_pilot_word_hash_apart()
    {
        var comparer = DeadEndComparer();
        var key = Key(1, 2, 3, 4);

        comparer.GetHashCode(key).Should().Be(comparer.GetHashCode(Key(1, 2, 3, 4)));
        comparer.GetHashCode(key).Should().NotBe(0);
        comparer.GetHashCode(key).Should().NotBe(comparer.GetHashCode(Key(2, 2, 3, 4)));
        comparer.GetHashCode(key).Should().NotBe(comparer.GetHashCode(Key(1, 3, 3, 4)));
        comparer.GetHashCode(key).Should().NotBe(comparer.GetHashCode(Key(1, 2, 5, 4)));
        comparer.GetHashCode(key).Should().NotBe(comparer.GetHashCode(Key(1, 2, 3, 5)));
    }

    private static (int Group, int Budget, ulong[] Pilots) Key(int group, int budget, params ulong[] pilots) =>
        (group, budget, pilots);

    private static IEqualityComparer<(int Group, int Budget, ulong[] Pilots)> DeadEndComparer() =>
        (IEqualityComparer<(int Group, int Budget, ulong[] Pilots)>)Activator.CreateInstance(
            typeof(RoundSearch).GetNestedType("DeadEndComparer", BindingFlags.NonPublic)!, nonPublic: true)!;
}
