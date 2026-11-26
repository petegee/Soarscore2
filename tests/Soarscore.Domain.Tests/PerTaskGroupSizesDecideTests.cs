// kanban/completed/per-task-group-sizes.md WI-2 — decide-function tests for
// the TargetGroupSizes arm. Drives the real F3B seed (SeedF3B.Definition:
// A min 5, B min 3, C min 8, all SHOULD) over a 12-pilot field, so the blank
// oracle is A [6,6], B [3,3,3,3], C [12] throughout.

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
        // B's minimum restated SHOULD-level at 6: asking for 4 draws with a
        // recorded warning naming only that task-round; A and C stay silent
        // at their class minima (the F3B seed's SHOULD 5 and 8).
        var definition = WithTaskGroup(SeedF3B.Definition, "B", new GroupConstraint { MinPerGroup = 6, MinEnforcement = MinEnforcement.Should });
        var competition = CompetitionAdopting(definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSizes: [null, 4, null]);

        result.IsSuccess.Should().BeTrue(result.Code);
        var taskRounds = result.Value.Rounds.Single().TaskRounds;
        GroupSizesOf(taskRounds[0]).Should().Equal(6, 6);
        GroupSizesOf(taskRounds[1]).Should().Equal(4, 4, 4);
        GroupSizesOf(taskRounds[2]).Should().Equal(12);
        // The SHOULD-minimum breach keeps its code and message; the draw may
        // additionally carry back-to-back warnings (C flies one whole-field
        // group, so its inbound boundary always overlaps) — those are a
        // separate kind, asserted by BackToBackWarnTests.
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
        // 8 is C's minimum and above A/B's: every task-round draws one
        // whole-field group — the blank oracle (A [6,6], B [3,3,3,3]) would
        // differ on A and B if the scalar did not reach them.
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);

        var result = competition.DrawPhase(1, [], Now, targetGroupSize: 8);

        result.IsSuccess.Should().BeTrue(result.Code);
        foreach (var taskRound in result.Value.Rounds.Single().TaskRounds)
        {
            GroupSizesOf(taskRound).Should().Equal(12);
        }
        // No minimum breached, so no minimum warnings — but every task-round
        // is one whole-field group, so both boundaries overlap fully and each
        // carries an unavoidable back-to-back warning.
        result.Advisories.Should().OnlyContain(w => w.Code == "drawPhase.backToBackUnavoidable");
        result.Advisories.Should().HaveCount(2);
    }

    [Fact]
    public void Single_task_array_of_rounds_length_matches_the_scalar_shape()
    {
        // F3J (single task, min 6): a length-rounds array travels the same
        // uniform path — [null, null] falls back to the class minimum per
        // round exactly as the omitted list does.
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
        // Round 1 (A blank, B 3, C blank) vs round 2 (A blank, B 4, C blank):
        // a definition-order (by-task broadcast) misread would apply index 1's
        // entry (3) to round 2's B task-round and yield [3,3,3,3], failing the
        // [4,4,4] shape; an off-by-one neighbour read at index 4 lands on null
        // (class minimum 3) and fails the same way.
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

    // F3B's class minima per task (A 5, B 3, C 8 — all SHALL): the null-entry
    // fallback for each position.
    private static readonly ImmutableArray<int> ClassMinima = [5, 3, 8];

    // One generated entry per task: 0 maps to null (class-minimum fallback),
    // otherwise the literal range [minimum, field size] — every generated
    // vector is drawable, so the property asserts shapes, never refusals.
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

            // The generator must vary S across k: positions 0 and 1 are
            // pinned to two distinct non-null entries, so a neighbour-index
            // read is visible as a failure rather than masked by a uniform
            // vector.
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
