using System.Collections.Concurrent;
using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// Property tests for the draw's dummies: <see cref="PhaseDraw.BuildGroups(ImmutableArray{CompetitorId}, ImmutableArray{int}, ImmutableArray{ProtectedPair}, DummyDraw?, bool)"/>
/// with the setting Off, Drawn or Open. Task-rounds are the draw's sequence; the
/// requested group size is each task-round's entry in <c>minPerGroupByRound</c>.
/// </summary>
public class DummyDrawPropertyTests
{
    private sealed class Coverage
    {
        private readonly ConcurrentDictionary<string, byte> labels = new();

        public void Hit(string label) => this.labels.TryAdd(label, 0);

        public void RequireReached(params string[] expected) =>
            expected.Where(label => !this.labels.ContainsKey(label)).Should().BeEmpty(
                "branches [{0}] were never reached; hit: [{1}]",
                string.Join(", ", expected), string.Join(", ", this.labels.Keys));
    }

    private sealed record Input(int FieldSize, ImmutableArray<int> Sizes, DummySetting Setting);

    // Built to produce: sizes dividing the field (no short group) and not dividing it (one or
    // several dummies); a lone pilot beside size - 1 dummies; one to six task-rounds with sizes
    // that differ per task-round; earlier task-rounds' dummies shifting the counts, so the field-order tie-break and
    // the fewest-first rule are both exercised; all three settings. A second tier reaches fields of up to 40 in groups of two
    // or three over one task-round: the pairing algorithm behind the draw takes minutes on
    // larger fields or bigger groups, so the 65-pilot ceiling is out of reach of a property loop.
    private static readonly Gen<(int FieldSize, ImmutableArray<int> Sizes)> Shapes = Gen.Frequency(
        (3, from fieldSize in Gen.Int[2, 13]
            from rounds in Gen.Int[1, 6]
            from sizes in Gen.Int[2, Math.Min(fieldSize, 9)].Array[rounds]
            select (fieldSize, ImmutableArray.CreateRange(sizes))),
        (1, from fieldSize in Gen.Int[14, 40]
            from size in Gen.Int[2, 3]
            select (fieldSize, ImmutableArray.Create(size))));

    private static readonly Gen<Input> Inputs =
        from shape in Shapes
        from setting in Gen.Enum<DummySetting>()
        select new Input(shape.FieldSize, shape.Sizes, setting);

    private static (ImmutableArray<CompetitorId> Field, DummyDraw Dummies) Prepare(Input input)
    {
        ImmutableArray<CompetitorId> field = [.. Enumerable.Range(0, input.FieldSize).Select(_ => CompetitorId.New())];
        return (field, new DummyDraw(input.Setting));
    }

    private static ImmutableArray<ImmutableArray<Group>> Draw(ImmutableArray<CompetitorId> field, Input input, DummyDraw dummies) =>
        PhaseDraw.BuildGroups(field, input.Sizes, ImmutableArray<ProtectedPair>.Empty, dummies);

    [Fact]
    public void The_draw_adds_dummies_only_when_the_setting_is_Drawn_or_Open_only_to_the_one_short_group_and_only_up_to_the_requested_size()
    {
        var coverage = new Coverage();
        Inputs.Sample(input =>
        {
            var (field, dummies) = Prepare(input);

            var taskRounds = Draw(field, input, dummies);

            taskRounds.Length.Should().Be(input.Sizes.Length);
            for (var t = 0; t < taskRounds.Length; t++)
            {
                var size = input.Sizes[t];
                var groups = taskRounds[t];
                var remainder = input.FieldSize % size;
                var withDummies = groups.Where(g => !g.Dummies.IsDefaultOrEmpty).ToArray();

                if (input.Setting == DummySetting.Off || remainder == 0)
                {
                    withDummies.Should().BeEmpty();
                    coverage.Hit(input.Setting == DummySetting.Off ? "off" : "noShortGroup");
                    continue;
                }

                withDummies.Should().ContainSingle("one short group is made up with dummies");
                var shortGroup = withDummies[0];
                shortGroup.CompetitorRefs.Length.Should().Be(remainder);
                shortGroup.Dummies.Length.Should().Be(size - remainder, "dummies make the group up to the requested size, no further");
                shortGroup.Dummies.Select(d => d.Label).Should().Equal(
                    Enumerable.Range(0, size - remainder).Select(i => $"Dummy {(char)('A' + i)}"));
                groups.Where(g => g != shortGroup).Should().OnlyContain(g => g.CompetitorRefs.Length == size && g.Dummies.IsDefaultOrEmpty);
                coverage.Hit(remainder == 1 ? "loneRealPilot" : "shortGroupOfSeveral");
                coverage.Hit(input.Setting.ToString());
            }
        });
        coverage.RequireReached("off", "noShortGroup", "loneRealPilot", "shortGroupOfSeveral", "Drawn", "Open");
    }

    [Fact]
    public void A_competitor_is_drawn_into_at_most_one_group_per_round_however_many_dummies_the_round_has_and_a_drawn_dummys_pilot_is_never_in_that_group()
    {
        Inputs.Sample(input =>
        {
            var (field, dummies) = Prepare(input);

            foreach (var groups in Draw(field, input, dummies))
            {
                var placed = groups.SelectMany(g => g.CompetitorRefs).ToArray();
                placed.Should().BeEquivalentTo(field);
                placed.Should().OnlyHaveUniqueItems();

                foreach (var group in groups)
                {
                    var flyers = group.Dummies.Where(d => d.Flyer is not null).Select(d => d.Flyer!.Value).ToArray();
                    flyers.Should().OnlyHaveUniqueItems("the dummies in one group have distinct flyers");
                    flyers.Should().NotIntersectWith(group.CompetitorRefs);
                    flyers.Should().BeSubsetOf(field);
                }
            }
        });
    }

    [Fact]
    public void A_drawn_dummys_pilot_is_the_one_with_the_fewest_earlier_dummies_not_in_the_group_ties_by_field_order_and_an_open_dummy_names_no_pilot()
    {
        var coverage = new Coverage();
        Inputs.Sample(input =>
        {
            var (field, dummies) = Prepare(input);
            var counts = field.ToDictionary(p => p, p => 0);

            foreach (var groups in Draw(field, input, dummies))
            {
                foreach (var group in groups.Where(g => !g.Dummies.IsDefaultOrEmpty))
                {
                    if (input.Setting == DummySetting.Open)
                    {
                        group.Dummies.Should().OnlyContain(d => d.Flyer == null);
                        continue;
                    }

                    var expected = field
                        .Select((pilot, index) => (pilot, index))
                        .Where(p => !group.CompetitorRefs.Contains(p.pilot))
                        .OrderBy(p => counts[p.pilot]).ThenBy(p => p.index)
                        .Take(group.Dummies.Length)
                        .Select(p => p.pilot)
                        .ToArray();

                    group.Dummies.Select(d => d.Flyer).Should().Equal(expected.Select(p => (CompetitorId?)p));
                    coverage.Hit(expected.Select(p => counts[p]).Distinct().Count() > 1 ? "mixedCounts" : "tiedCounts");
                    coverage.Hit(input.Sizes.Length > 1 ? "severalTaskRounds" : "oneTaskRound");
                    foreach (var pilot in expected)
                    {
                        counts[pilot]++;
                    }
                }
            }
        });
        coverage.RequireReached("mixedCounts", "tiedCounts", "severalTaskRounds");
    }

    [Fact]
    public void The_same_field_and_settings_always_give_the_same_drawn_dummy_pilots()
    {
        Inputs.Sample(input =>
        {
            var (field, dummies) = Prepare(input);

            var first = Draw(field, input, dummies);
            var second = Draw(field, input, dummies);

            Shape(first).Should().Equal(Shape(second));
        });

        static IEnumerable<string> Shape(ImmutableArray<ImmutableArray<Group>> taskRounds) =>
            taskRounds.SelectMany(groups => groups.Select(g =>
                string.Join(",", g.CompetitorRefs.Select(c => c.Value)) + "|"
                + string.Join(",", g.Dummies.Select(d => $"{d.Label}:{d.Flyer?.Value}"))));
    }

    [Fact]
    public void Eleven_pilots_at_size_two_draw_five_pairs_and_the_odd_pilot_with_one_dummy()
    {
        ImmutableArray<CompetitorId> field = [.. Enumerable.Range(0, 11).Select(_ => CompetitorId.New())];

        foreach (var setting in new[] { DummySetting.Drawn, DummySetting.Open })
        {
            var groups = PhaseDraw.BuildGroups(
                field, [2], ImmutableArray<ProtectedPair>.Empty, new DummyDraw(setting))[0];

            groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(1, 2, 2, 2, 2, 2);
            groups.Single(g => g.CompetitorRefs.Length == 1).Dummies.Should().ContainSingle();
        }
    }
}
