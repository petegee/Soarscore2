using System.Collections.Immutable;
using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
using static Soarscore.Domain.Tests.F3BSeedMinimumAndPenaltyTests;

namespace Soarscore.Domain.Tests;

/// <summary>The FAI F3K and NZ F3K NDC group minimum of five warns rather than refuses, a
/// prescribed group still needs two pilots, and a Shall minimum still refuses.</summary>
public class F3KSeedMinimumTests
{
    private const int Minimum = 5;
    private const string DrawFieldTooSmall = "drawPhase.fieldTooSmall";
    private const string DrawGroupBelow = "drawPhase.groupBelowClassMinimum";
    private const string PrescribeFieldTooSmall = "prescribeDraw.fieldTooSmall";
    private const string PrescribeGroupBelow = "prescribeDraw.groupBelowClassMinimum";

    public static TheoryData<string> Classes => ["F3K", "F3K NDC"];

    private static ClassDefinition DefinitionOf(string className) =>
        className == "F3K" ? SeedF3K.Definition : SeedNzF3KNdc.Definition;

    /// <summary>The class with every group minimum made a refusal, all else as published.</summary>
    internal static ClassDefinition WithShallMinimums(ClassDefinition definition) => definition with
    {
        Phases =
        [
            .. definition.Phases.Select(phase => phase with
            {
                Tasks = [.. phase.Tasks.Select(task => task with { Group = task.Group! with { MinEnforcement = MinEnforcement.Shall } })],
            }),
        ],
    };

    // ------------------------------------------------------------ generators

    // Fields lean on each side of the minimum and the 65-pilot ceiling.
    private static Gen<int> Fields(int from) => Gen.OneOf(Gen.Int[from, 65], Gen.Int[from, from + 6], Gen.Const(65));

    // One different task per round in any order, from one round to the whole catalogue (13 or 4).
    private static Gen<ImmutableArray<string>> TaskOrders(string className)
    {
        var codes = DefinitionOf(className).Phases[0].Tasks.Select(t => t.Code).ToArray();
        return Gen.Shuffle(codes).Select(
            Gen.Int[1, codes.Length], (order, rounds) => order.Take(rounds).ToImmutableArray());
    }

    // Two to nine a group straddles the minimum, so rounds mix short groups with full ones.
    private static Gen<ImmutableArray<int[]>> GroupSizes(int field, int rounds) =>
        Gen.Int[2, 9].Array[33].Array[rounds].Select(all => all.Select(cuts => Partition(field, cuts)).ToImmutableArray());

    // The last group takes whatever is left, so a field of two or more never leaves a lone pilot.
    private static int[] Partition(int field, int[] cuts)
    {
        var sizes = new List<int>();
        var left = field;
        foreach (var cut in cuts.TakeWhile(_ => left > 0))
        {
            var size = left - cut < 2 ? left : cut;
            sizes.Add(size);
            left -= size;
        }

        return [.. sizes];
    }

    private static Gen<(int Field, ImmutableArray<string> Tasks, ImmutableArray<int[]> Sizes)> Prescriptions(string className, Gen<int> fields) =>
        from field in fields
        from tasks in TaskOrders(className)
        from sizes in GroupSizes(field, tasks.Length)
        select (field, tasks, sizes);

    private static Gen<(int Field, int Wanted, ImmutableArray<string> Tasks)> RequestsWithinTheField(string className, Gen<int> fields) =>
        from field in fields
        from wanted in Gen.OneOf(Gen.Int[2, Math.Min(4, field)], Gen.Int[2, field])
        from tasks in TaskOrders(className)
        select (field, wanted, tasks);

    private static Gen<(int Field, int Wanted, ImmutableArray<string> Tasks)> RequestsAboveTheField(string className, Gen<int> fields) =>
        from field in fields
        from excess in Gen.Int[1, 20]
        from tasks in TaskOrders(className)
        select (field, field + excess, tasks);

    // ------------------------------------------------------------ helpers

    private static Result<PhaseDrawn> Prescribe(ClassDefinition definition, int fieldSize, ImmutableArray<string> tasks, ImmutableArray<int[]> sizes)
    {
        var competition = CompetitionAdopting(definition, fieldSize);
        var field = EligibleField(competition);
        return competition.PrescribeDraw(
            [.. tasks.Zip(sizes, (task, groups) => new PrescribedRound(task, GroupsOf(field, groups)))], "CD", Now);
    }

    private static List<PrescribedGroup> GroupsOf(ImmutableArray<CompetitorId> field, int[] sizes)
    {
        var groups = new List<PrescribedGroup>();
        var skip = 0;
        foreach (var size in sizes)
        {
            groups.Add(new PrescribedGroup([.. field.Skip(skip).Take(size)]));
            skip += size;
        }

        return groups;
    }

    private static string[] EveryRound(ImmutableArray<string> tasks) =>
        [.. tasks.Select((task, index) => string.Create(CultureInfo.InvariantCulture, $"Round {index + 1} ('{task}')"))];

    private static string[] EveryShortGroup(ImmutableArray<int[]> sizes) =>
    [
        .. sizes.SelectMany((round, r) => round
            .Select((size, g) => (Size: size, Label: string.Create(CultureInfo.InvariantCulture, $"Round {r + 1}, group {g + 1}")))
            .Where(group => group.Size < Minimum)
            .Select(group => group.Label)),
    ];

    private static void AssertWarned(IEnumerable<Advisory> warnings, string code, params string[] labels) =>
        warnings.Where(w => w.Code == code).Select(w => w.Message.Split(':')[0]).Should().Equal(labels);

    private static void AssertDrawWarned(Result<PhaseDrawn> drawn, string code, params string[] labels)
    {
        AssertWarned(drawn.Advisories, code, labels);
        AssertWarned(drawn.Value.Warnings!, code, labels);
    }

    private static int[][] SizesByRound(PhaseDrawn drawn) =>
        [.. drawn.Rounds.Select(r => r.TaskRounds.Single().Groups.Select(g => g.CompetitorRefs.Length).ToArray())];

    // Fast: the schedule carries every warning, so the whole range runs without searching for groups.
    private static Competition.ResolvedSchedule Schedule(string className, int field, ImmutableArray<string> tasks, int? wanted = null)
    {
        var schedule = CompetitionAdopting(DefinitionOf(className), field).ResolveSchedule(tasks.Length, tasks, "drawPhase", wanted);
        schedule.IsSuccess.Should().BeTrue($"{field} pilots, requested size {wanted}: {schedule.Code}");
        return schedule.Value;
    }

    private static Result<PhaseDrawn> Draw(string className, int field, ImmutableArray<string> tasks, int? wanted = null)
    {
        var drawn = CompetitionAdopting(DefinitionOf(className), field).DrawPhase(tasks.Length, tasks, Now, wanted);
        drawn.IsSuccess.Should().BeTrue($"{field} pilots, requested size {wanted}: {drawn.Code}");
        return drawn;
    }

    // ------------------------------------------------------------ INV-1

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_1_a_draw_with_no_requested_size_schedules_and_warns_once_a_round_only_below_five_pilots(string className)
    {
        Fields(2).Select(TaskOrders(className)).Sample(
            t =>
            {
                var (field, tasks) = t;
                AssertWarned(Schedule(className, field, tasks).Warnings, DrawFieldTooSmall, field < Minimum ? EveryRound(tasks) : []);
            },
            iter: 100);
    }

    [Theory]
    [MemberData(nameof(Classes))]
    [Trait("Category", "Timing")]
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

    // ------------------------------------------------------------ INV-2

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_2_a_requested_size_within_the_field_schedules_and_warns_once_a_round_only_below_five(string className)
    {
        RequestsWithinTheField(className, Fields(2)).Sample(
            t =>
            {
                var (field, wanted, tasks) = t;
                var schedule = Schedule(className, field, tasks, wanted);
                AssertWarned(schedule.Warnings, DrawGroupBelow, wanted < Minimum ? EveryRound(tasks) : []);
                schedule.MinPerGroupByTaskRound.Should().OnlyContain(size => size == wanted);
            },
            iter: 100);
    }

    [Theory]
    [MemberData(nameof(Classes))]
    [Trait("Category", "Timing")]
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

    // ------------------------------------------------------------ INV-3

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_3_each_prescribed_group_of_two_to_four_warns_once_naming_its_round_and_group(string className)
    {
        Prescriptions(className, Fields(Minimum)).Sample(
            t =>
            {
                var (field, tasks, sizes) = t;
                var result = Prescribe(DefinitionOf(className), field, tasks, sizes);
                result.IsSuccess.Should().BeTrue(result.Code);
                AssertDrawWarned(result, PrescribeGroupBelow, EveryShortGroup(sizes));
            },
            iter: 100);
    }

    // ------------------------------------------------------------ INV-4

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_4_a_prescribed_group_of_one_is_refused(string className)
    {
        // Fields start at one, so the lone pilot is met as the whole field and beside short and full groups.
        (from field in Fields(1)
         from tasks in TaskOrders(className)
         from sizes in GroupSizes(field, tasks.Length)
         from round in Gen.Int[0, tasks.Length - 1]
         from others in GroupSizes(field - 1, 1).Select(rounds => rounds[0])
         from at in Gen.Int[0, others.Length]
         select (field, tasks, sizes: sizes.SetItem(round, [.. others.Take(at), 1, .. others.Skip(at)])))
        .Sample(
            t =>
            {
                var result = Prescribe(DefinitionOf(className), t.field, t.tasks, t.sizes);
                result.IsFailure.Should().BeTrue();
                result.Code.Should().Be("prescribeDraw.groupTooSmall");
            },
            iter: 100);
    }

    // ------------------------------------------------------------ INV-5

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_5_every_task_in_every_phase_has_a_minimum_of_five_that_warns(string className)
    {
        // F3K.9.1: a group must consist of at least 5 competitors; NZ clubs run smaller, warned.
        foreach (var phase in DefinitionOf(className).Phases)
        {
            phase.Tasks.Should().NotBeEmpty();
            phase.Tasks.Select(t => (t.Code, t.Group!.MinPerGroup, t.Group.MinEnforcement)).Should().Equal(
                phase.Tasks.Select(t => (t.Code, (NumberOrParam)Minimum, (MinEnforcement?)MinEnforcement.Should)));
        }
    }

    // ------------------------------------------------------------ INV-6

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_6_a_Shall_minimum_still_refuses_a_draw(string className)
    {
        // Three breaches: a field below five, a requested size below five, a requested size above the field.
        var shall = WithShallMinimums(DefinitionOf(className));
        var breaches = Gen.OneOf(
            Gen.Int[1, 4].Select(field => (Field: field, Wanted: (int?)null, Code: DrawFieldTooSmall)),
            Fields(Minimum).Select(Gen.Int[2, 4], (field, wanted) => (field, (int?)wanted, DrawGroupBelow)),
            Fields(Minimum).Select(Gen.Int[1, 20], (field, excess) => (field, (int?)(field + excess), DrawFieldTooSmall)));

        breaches.Select(TaskOrders(className)).Sample(
            t =>
            {
                var ((field, wanted, code), tasks) = t;
                var result = CompetitionAdopting(shall, field).DrawPhase(tasks.Length, tasks, Now, wanted);
                result.IsFailure.Should().BeTrue();
                result.Code.Should().Be(code);
            },
            iter: 100);
    }

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_6_a_Shall_minimum_still_refuses_a_prescription(string className)
    {
        // Fields of two to four breach as a field; larger ones breach by any short group.
        var shall = WithShallMinimums(DefinitionOf(className));
        Prescriptions(className, Fields(2)).Sample(
            t =>
            {
                var (field, tasks, sizes) = t;
                var result = Prescribe(shall, field, tasks, sizes);
                var groupCode = EveryShortGroup(sizes).Length > 0 ? PrescribeGroupBelow : null;
                result.Code.Should().Be(field < Minimum ? PrescribeFieldTooSmall : groupCode);
            },
            iter: 100);
    }

    // ------------------------------------------------------------ INV-7

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_7_a_requested_size_above_the_field_schedules_the_usual_minimum_with_one_warning_a_round(string className)
    {
        RequestsAboveTheField(className, Fields(Minimum)).Sample(
            t =>
            {
                var (field, wanted, tasks) = t;
                var schedule = Schedule(className, field, tasks, wanted);
                AssertWarned(schedule.Warnings, DrawFieldTooSmall, EveryRound(tasks));
                schedule.MinPerGroupByTaskRound.Should().Equal(Schedule(className, field, tasks).MinPerGroupByTaskRound);
            },
            iter: 100);
    }

    [Theory]
    [MemberData(nameof(Classes))]
    [Trait("Category", "Timing")]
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

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_7_twelve_pilots_with_fourteen_typed_by_mistake_draw_as_six_and_six(string className)
    {
        ImmutableArray<string> tasks = ["B", "D"];

        var mistyped = Draw(className, 12, tasks, 14);
        var usual = Draw(className, 12, tasks);

        AssertDrawWarned(mistyped, DrawFieldTooSmall, EveryRound(tasks));
        AssertDrawWarned(usual, DrawFieldTooSmall);
        AssertDrawWarned(usual, DrawGroupBelow);
        SizesByRound(mistyped.Value).Concat(SizesByRound(usual.Value)).Should().AllSatisfy(sizes => sizes.Should().Equal(6, 6));
    }

    // ------------------------------------------------------------ INV-8

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_8_a_field_of_two_to_four_prescribes_with_one_warning_a_round_and_one_a_group(string className)
    {
        // Reaches 2, 3, 4 and 2 + 2, the only ways to group these fields in twos or more.
        Prescriptions(className, Gen.Int[2, 4]).Sample(
            t =>
            {
                var (field, tasks, sizes) = t;
                var result = Prescribe(DefinitionOf(className), field, tasks, sizes);
                result.IsSuccess.Should().BeTrue(result.Code);
                AssertDrawWarned(result, PrescribeFieldTooSmall, EveryRound(tasks));
                AssertDrawWarned(result, PrescribeGroupBelow, EveryShortGroup(sizes));
            },
            iter: 100);
    }

    // ------------------------------------------------------------ INV-9

    [Theory]
    [MemberData(nameof(Classes))]
    public void INV_9_a_field_of_one_draws_as_one_group_of_one_with_one_warning_a_round(string className)
    {
        TaskOrders(className).Sample(
            tasks =>
            {
                var drawn = Draw(className, 1, tasks);
                AssertDrawWarned(drawn, DrawFieldTooSmall, EveryRound(tasks));
                SizesByRound(drawn.Value).Should().HaveCount(tasks.Length).And.AllSatisfy(sizes => sizes.Should().Equal(1));
            },
            iter: 30);
    }
}
