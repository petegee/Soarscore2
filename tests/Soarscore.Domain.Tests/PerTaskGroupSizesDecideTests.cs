// TargetGroupSizes decide tests on the real F3B seed (A min 5, B min 3, C min 8, all SHOULD):
// over 12 pilots the blank draw is A [6,6], B [3,3,3,3], C [12].

using System.Collections.Immutable;
using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class PerTaskGroupSizesDecideTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 9, 9, 0, 0, TimeSpan.Zero);

    private static Competition CompetitionAdopting(ClassDefinition definition, int competitorCount)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Per-task Group Sizes Test Comp", "Nowhere",
            new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 10),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);

        foreach (var _ in Enumerable.Range(0, competitorCount))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
        }

        return competition;
    }

    /// <summary>Replaces one task's Group constraint, leaving every other task of the first phase as the corpus defines it.</summary>
    private static ClassDefinition WithTaskGroup(ClassDefinition definition, string taskCode, GroupConstraint group)
    {
        var phase = definition.Phases[0];
        var tasks = phase.Tasks.Select(t => t.Code == taskCode ? t with { Group = group } : t);
        return definition with { Phases = [phase with { Tasks = [.. tasks] }] };
    }

    private static int[] GroupSizesOf(TaskRound taskRound) =>
        [.. taskRound.Groups.Select(g => g.CompetitorRefs.Length).Order()];

    [Fact]
    public void Per_task_draw_with_Distance_3_and_Speed_blank_shapes_each_task_round_from_its_own_size()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSizes: [null, 3, null]);

        result.IsSuccess.Should().BeTrue(result.Code);
        var taskRounds = result.Value.Rounds.Single().TaskRounds;
        taskRounds.Select(tr => tr.TaskRef).Should().Equal("A", "B", "C");
        GroupSizesOf(taskRounds[0]).Should().Equal(6, 6);
        GroupSizesOf(taskRounds[1]).Should().Equal(3, 3, 3, 3);
        GroupSizesOf(taskRounds[2]).Should().Equal(12);
    }

    [Fact]
    public void Supplying_both_arms_refuses_the_whole_draw_with_a_stable_code()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSize: 6, targetGroupSizes: [null, 3, null]);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.targetGroupSizesAndSizeBothSupplied");
    }

    [Fact]
    public void Wrong_length_array_refuses_naming_expected_and_supplied_counts()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSizes: [3, 3]);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.targetGroupSizesCountMismatch");
        result.Message.Should().Contain("3 task-round(s)").And.Contain("2 per-task-round group size(s)");
    }

    [Fact]
    public void Empty_supplied_array_is_a_supplied_list_and_hits_the_count_check()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSizes: []);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.targetGroupSizesCountMismatch");
    }

    [Fact]
    public void Entry_below_two_refuses_naming_the_task_round()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSizes: [null, 1, null]);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.targetGroupSizesEntryInvalid");
        result.Message.Should().StartWith("Round 1, task-round 2 ('B'):");
    }

    [Fact]
    public void Shall_breach_on_one_task_round_refuses_atomically_naming_it()
    {
        // A doctored SHALL minimum of 8 on C: asking for 3 there refuses the
        // whole draw, even though A and B entries are fine.
        var definition = WithTaskGroup(SeedF3B.Definition, "C", new GroupConstraint { MinPerGroup = 8, MinEnforcement = MinEnforcement.Shall });
        var competition = CompetitionAdopting(definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSizes: [null, null, 3]);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("drawPhase.groupBelowClassMinimum");
        result.Message.Should().StartWith("Round 1, task-round 3 ('C'):");
    }

    [Fact]
    public void Should_breach_on_one_task_round_warns_through_with_unchanged_codes()
    {
        // B's SHOULD minimum restated at 6: asking for 4 draws with a warning naming only that
        // task-round.
        var definition = WithTaskGroup(SeedF3B.Definition, "B", new GroupConstraint { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should });
        var competition = CompetitionAdopting(definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSizes: [null, 4, null]);

        result.IsSuccess.Should().BeTrue(result.Code);
        var taskRounds = result.Value.Rounds.Single().TaskRounds;
        GroupSizesOf(taskRounds[0]).Should().Equal(6, 6);
        GroupSizesOf(taskRounds[1]).Should().Equal(4, 4, 4);
        GroupSizesOf(taskRounds[2]).Should().Equal(12);
        // The draw may also carry back-to-back warnings: C's one group always overlaps.
        result.Advisories.Where(w => w.Code == "drawPhase.groupBelowClassMinimum").Should().ContainSingle()
            .Which.Code.Should().Be("drawPhase.groupBelowClassMinimum");
        result.Advisories.Single(w => w.Code == "drawPhase.groupBelowClassMinimum").Message.Should().StartWith("Round 1, task-round 2 ('B'):");
        result.Value.Warnings!.Where(w => w.Code == "drawPhase.groupBelowClassMinimum").Should().ContainSingle()
            .Which.Code.Should().Be("drawPhase.groupBelowClassMinimum");
        result.Value.Warnings!.Should().NotContain(w => w.Code == "drawPhase.fieldTooSmall");
    }

    [Fact]
    public void Scalar_shorthand_still_applies_to_all_on_a_multi_task_phase()
    {
        // 8 draws one whole-field group in every task-round; blank A and B would differ.
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSize: 8);

        result.IsSuccess.Should().BeTrue(result.Code);
        foreach (var taskRound in result.Value.Rounds.Single().TaskRounds)
        {
            GroupSizesOf(taskRound).Should().Equal(12);
        }
        // One whole-field group per task-round makes back-to-back warnings unavoidable.
        result.Advisories.Should().OnlyContain(w => w.Code == "drawPhase.backToBackUnavoidable");
        result.Advisories.Should().HaveCount(2);
    }

    [Fact]
    public void Single_task_array_of_rounds_length_matches_the_scalar_shape()
    {
        // [null, null] falls back to the class minimum per round, as an omitted list does.
        var nulls = CompetitionAdopting(SeedF3J.Definition, 12)
            .DrawPhase(2, [], Now, targetGroupSizes: [null, null]);
        var scalar = CompetitionAdopting(SeedF3J.Definition, 12)
            .DrawPhase(2, [], Now, targetGroupSize: 6);

        nulls.IsSuccess.Should().BeTrue(nulls.Code);
        scalar.IsSuccess.Should().BeTrue(scalar.Code);
        foreach (var round in nulls.Value.Rounds)
        {
            GroupSizesOf(round.TaskRounds.Single()).Should().Equal(6, 6);
        }
        ShapeOf(nulls.Value).Should().Be(ShapeOf(scalar.Value));
    }

    private static string ShapeOf(PhaseDrawn drawn) =>
        string.Join(';', drawn.Rounds.Select(r => string.Join('/', r.TaskRounds.Select(tr =>
            string.Join(',', tr.Groups.Select(g => g.CompetitorRefs.Length).Order())))));

    [Fact]
    public void Round_major_R2_example_pins_task_index_ordering()
    {
        // Rounds differ only in B (3 then 4), so applying sizes by task or off by one
        // index fails the [4,4,4] shape.
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(2, [], Now, targetGroupSizes: [null, 3, null, null, 4, null]);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.Rounds.Length.Should().Be(2);
        var round1 = result.Value.Rounds[0].TaskRounds;
        GroupSizesOf(round1[0]).Should().Equal(6, 6);
        GroupSizesOf(round1[1]).Should().Equal(3, 3, 3, 3);
        GroupSizesOf(round1[2]).Should().Equal(12);
        var round2 = result.Value.Rounds[1].TaskRounds;
        GroupSizesOf(round2[0]).Should().Equal(6, 6);
        GroupSizesOf(round2[1]).Should().Equal(4, 4, 4);
        GroupSizesOf(round2[2]).Should().Equal(12);
    }

    // ------------------------------------------- property: the size vector's plumbing

    // F3B's SHALL minima per task (A 5, B 3, C 8): the null-entry fallbacks.
    private static readonly ImmutableArray<int> ClassMinima = [5, 3, 8];

    // 0 maps to null (class minimum), otherwise within [minimum, field], so every vector draws.
    private static readonly Gen<(int Field, int Rounds, int A, int B, int C)> DrawShape =
        from field in Gen.Int[8, 20]
        from rounds in Gen.Int[1, 2]
        from a in Gen.Int[0, field - 5 + 1]
        from b in Gen.Int[0, field - 3 + 1]
        from c in Gen.Int[0, field - 8 + 1]
        select (field, rounds, a, b, c);

    [Fact]
    public void PerTaskRoundSizesShapeTheirOwnTaskRound()
    {
        DrawShape.Sample(t =>
        {
            int? a = t.A == 0 ? null : 5 + t.A - 1;
            int? b = t.B == 0 ? null : 3 + t.B - 1;
            int? c = t.C == 0 ? null : 8 + t.C - 1;
            var perRound = new[] { a, b, c };

            // Positions 0 and 1 are distinct and non-null, so a neighbour-index read shows.
            var sizes = Enumerable.Range(0, t.Rounds).SelectMany(_ => perRound).ToArray();
            sizes[0] = 5;
            sizes[1] = 4;

            var competition = CompetitionAdopting(SeedF3B.Definition, t.Field);
            var drawn = competition.DrawPhase(t.Rounds, [], Now, targetGroupSizes: [.. sizes]);

            drawn.IsSuccess.Should().BeTrue($"{drawn.Code} (sizes [{string.Join(',', sizes.Select(s => s?.ToString(CultureInfo.InvariantCulture) ?? "null"))}])");
            drawn.Value.Rounds.Length.Should().Be(t.Rounds);

            foreach (var k in Enumerable.Range(0, sizes.Length))
            {
                var roundIndex = k / 3;
                var taskIndex = k % 3;
                var effective = sizes[k] ?? ClassMinima[taskIndex];
                var expectedCount = Math.Max(1, t.Field / effective);

                var taskRound = drawn.Value.Rounds[roundIndex].TaskRounds[taskIndex];
                taskRound.Groups.Length.Should().Be(expectedCount, $"task-round {k} with effective size {effective}");

                var baseSize = t.Field / expectedCount;
                var remainder = t.Field % expectedCount;
                var expected = Enumerable.Repeat(baseSize + 1, remainder)
                    .Concat(Enumerable.Repeat(baseSize, expectedCount - remainder)).ToArray();
                taskRound.Groups.Select(g => g.CompetitorRefs.Length).OrderDescending()
                    .Should().Equal(expected, $"task-round {k} with effective size {effective}");
                taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length >= 2);

                var placed = taskRound.Groups.SelectMany(g => g.CompetitorRefs).ToArray();
                placed.Length.Should().Be(t.Field);
                placed.Distinct().Count().Should().Be(t.Field);
            }
        }, iter: 100);
    }
}
