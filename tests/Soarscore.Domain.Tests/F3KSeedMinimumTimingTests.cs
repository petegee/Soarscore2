using AwesomeAssertions;
using CsCheck;
using Xunit;
using static Soarscore.Domain.Tests.F3KSeedMinimumTests;

namespace Soarscore.Domain.Tests;

/// <summary>The F3K group-minimum properties that search for real groups, held apart because
/// they are slow enough to stall a mutation run, which can only leave out whole classes.</summary>
[Trait("Category", "Timing")]
public class F3KSeedMinimumTimingTests
{
    [Theory]
    [MemberData(nameof(Classes), MemberType = typeof(F3KSeedMinimumTests))]
    public void INV_1_a_draw_with_no_requested_size_succeeds_and_warns_once_a_round_only_below_five_pilots(string className)
    {
        Fields(2).Select(TaskOrders(className)).Sample(
            t =>
            {
                var (field, tasks) = t;
                AssertDrawWarned(Draw(className, field, tasks), DrawFieldTooSmall, field < Minimum ? EveryRound(tasks) : []);
            },
            iter: 30);
    }

    [Theory]
    [MemberData(nameof(Classes), MemberType = typeof(F3KSeedMinimumTests))]
    public void INV_2_a_requested_size_within_the_field_draws_no_smaller_group_and_warns_once_a_round_only_below_five(string className)
    {
        RequestsWithinTheField(className, Fields(2)).Sample(
            t =>
            {
                var (field, wanted, tasks) = t;
                var drawn = Draw(className, field, tasks, wanted);
                AssertDrawWarned(drawn, DrawGroupBelow, wanted < Minimum ? EveryRound(tasks) : []);
                SizesByRound(drawn.Value).SelectMany(sizes => sizes).Should().OnlyContain(size => size >= wanted);
            },
            iter: 30);
    }

    [Theory]
    [MemberData(nameof(Classes), MemberType = typeof(F3KSeedMinimumTests))]
    public void INV_7_a_requested_size_above_the_field_draws_the_usual_group_sizes_with_one_warning_a_round(string className)
    {
        RequestsAboveTheField(className, Fields(Minimum)).Sample(
            t =>
            {
                var (field, wanted, tasks) = t;
                var drawn = Draw(className, field, tasks, wanted);
                AssertDrawWarned(drawn, DrawFieldTooSmall, EveryRound(tasks));
                SizesByRound(drawn.Value).Should().BeEquivalentTo(
                    SizesByRound(Draw(className, field, tasks).Value), options => options.WithStrictOrdering());
            },
            iter: 12);
    }
}
