using System.Collections.Immutable;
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
}
