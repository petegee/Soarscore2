using System.Collections.Concurrent;
using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>The faster draw search against <see cref="ReferencePhaseDraw"/>: where the reference finishes within
/// <see cref="ReferenceLimit"/>, the draw must match and never hit the step limit.</summary>
public class PhaseDrawSearchPropertyTests
{
    private static readonly TimeSpan ReferenceLimit = TimeSpan.FromSeconds(5);

    private sealed record Input(
        ImmutableArray<CompetitorId> Field,
        ImmutableArray<int> Sizes,
        ImmutableArray<ProtectedPair> Pairs,
        bool AllowBackToBack,
        DummySetting Setting);

    // Mostly fields the reference finishes; a minority reach 30 pilots in groups up to 10,
    // where it often runs out of time and the case is skipped.
    private static readonly Gen<(int FieldSize, int MaxSize, int MaxTaskRounds)> Scales = Gen.Frequency(
        (5, Gen.Const((16, 10, 6))),
        (3, Gen.Const((30, 4, 4))),
        (1, Gen.Const((30, 10, 2))));

    private static readonly Gen<Input> Inputs =
        from scale in Scales
        from fieldSize in Gen.Int[2, scale.FieldSize]
        from taskRounds in Gen.Int[1, scale.MaxTaskRounds]
        from sizes in Gen.Int[2, scale.MaxSize].Array[taskRounds]
        from pairIndices in Gen.Int[0, fieldSize - 1].Select(Gen.Int[0, fieldSize - 1]).Array[0, 6]
        from allowBackToBack in Gen.Bool
        from setting in Gen.Enum<DummySetting>()
        let field = Enumerable.Range(0, fieldSize).Select(_ => CompetitorId.New()).ToImmutableArray()
        select new Input(
            field,
            [.. sizes],
            [.. pairIndices.Where(p => p.Item1 != p.Item2).Select(p => new ProtectedPair(field[p.Item1], field[p.Item2]))],
            allowBackToBack,
            setting);

    private static ImmutableArray<ImmutableArray<Group>>? Reference(Input input)
    {
        try
        {
            return ReferencePhaseDraw.Groups(
                input.Field, input.Sizes, input.Pairs, input.Setting, input.AllowBackToBack, ReferenceLimit);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    private static string Shape(ImmutableArray<ImmutableArray<Group>> taskRounds) =>
        string.Join(
            '|',
            taskRounds.Select(taskRound => string.Join(
                ';',
                taskRound.Select(group => string.Join(',', group.CompetitorRefs.Select(c => c.Value))
                    + $"#{group.Ordinal}#" + string.Join(',', group.Dummies.Select(d => $"{d.Label}={d.Flyer?.Value}"))))));

    [Fact]
    public void The_draw_is_identical_to_the_exhaustive_search_wherever_that_finishes_and_never_stops_at_the_step_limit_there()
    {
        var finished = new ConcurrentBag<int>();
        Inputs.Sample(input =>
        {
            if (Reference(input) is not { } expected)
            {
                return;
            }

            finished.Add(input.Field.Length);
            var actual = PhaseDraw.BuildGroups(input.Field, input.Sizes, input.Pairs, input.Setting, input.AllowBackToBack);
            Shape(actual).Should().Be(Shape(expected));

            var exhausted = PhaseDraw.DrawPartitions(
                input.Field, input.Sizes, input.Pairs, input.AllowBackToBack, input.Setting).ExhaustedRounds;
            exhausted.Should().Be(0, "the reference finished within its limit, so the step limit must be large enough");
        }, iter: 500);

        finished.Count(size => size >= 20).Should().BeGreaterThan(
            0, "some finished case must be large enough to exercise the search");
    }

    // Its sixth round needs about 12 million steps to prove, so the first-round limit must cover that.
    [Fact]
    public void A_heavy_sixth_round_is_proved_within_the_step_limit()
    {
        var field = Enumerable.Range(0, 16).Select(_ => CompetitorId.New()).ToImmutableArray();
        var pairs = new[] { (15, 9), (10, 12), (9, 11), (2, 9), (9, 12) }
            .Select(p => new ProtectedPair(field[p.Item1], field[p.Item2])).ToImmutableArray();
        ImmutableArray<int> sizes = [10, 9, 10, 8, 5, 6];

        PhaseDraw.DrawPartitions(field, sizes, pairs, false, DummySetting.Drawn).ExhaustedRounds.Should().Be(0);
    }

    [Fact]
    public void The_same_inputs_always_give_the_same_draw()
    {
        Inputs.Where(input => input.Field.Length <= 16).Sample(input =>
        {
            var first = PhaseDraw.DrawPartitions(input.Field, input.Sizes, input.Pairs, input.AllowBackToBack, input.Setting);
            var second = PhaseDraw.DrawPartitions(input.Field, input.Sizes, input.Pairs, input.AllowBackToBack, input.Setting);

            second.Partitions.Should().BeEquivalentTo(first.Partitions, options => options.WithStrictOrdering());
        }, iter: 100);
    }
}
