using System.Collections.Immutable;
using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// The F3B seed's group minimums (Duration 5, Distance 3, Speed 8) warn rather
/// than refuse, the two-pilot floor stands, and the penalty catalogue is the
/// eight rows of the F3B penalty schedule. Drives <see cref="SeedF3B.Definition"/>
/// itself, so a change to the seed shows here.
/// </summary>
public class F3BSeedMinimumAndPenaltyTests
{
    internal static readonly DateTimeOffset Now = new(2026, 11, 17, 9, 0, 0, TimeSpan.Zero);

    private static readonly int[] TaskMinimums = [5, 3, 8];

    private static readonly string[] TaskCodes = ["A", "B", "C"];

    internal static Competition CompetitionAdopting(ClassDefinition definition, int competitorCount)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "F3B Minimums Comp", "Nowhere",
            new DateOnly(2026, 11, 17), new DateOnly(2026, 11, 18),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);
        foreach (var _ in Enumerable.Range(0, competitorCount))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
        }

        return competition;
    }

    internal static ImmutableArray<CompetitorId> EligibleField(Competition competition) =>
        [.. competition.Competitors.Where(c => c.WithdrawnAt is null).Select(c => c.Id)];

    private static PrescribedTaskRound TaskRoundOf(ImmutableArray<CompetitorId> field, params int[] groupSizes)
    {
        groupSizes.Sum().Should().Be(field.Length, "a prescribed task-round places every pilot once");
        var groups = new List<PrescribedGroup>();
        var skip = 0;
        foreach (var size in groupSizes)
        {
            groups.Add(new PrescribedGroup([.. field.Skip(skip).Take(size)]));
            skip += size;
        }

        return new PrescribedTaskRound(groups);
    }

    private static int[] GroupSizesOf(TaskRound taskRound) =>
        [.. taskRound.Groups.Select(g => g.CompetitorRefs.Length).Order()];

    private static string TaskRoundPrefix(int round, int taskRound) =>
        string.Create(CultureInfo.InvariantCulture, $"Round {round}, task-round {taskRound} ('{TaskCodes[taskRound - 1]}')");

    // ------------------------------------------------------------ INV-1

    // Field sizes cover 2 (the floor), each task's minimum and its neighbours (just under, at,
    // just over), and the 65-pilot ceiling; round counts run 1..16 so the warnings repeat per round.
    private static readonly Gen<(int Field, int Rounds)> FieldsAndRounds =
        Gen.OneOf(Gen.Int[2, 65], Gen.OneOf(2, 3, 4, 5, 6, 7, 8, 9, 65)).Select(Gen.Int[1, 16]);

    private static List<string> ExpectedFieldTooSmallPrefixes(int field, int rounds) =>
    [
        .. Enumerable.Range(1, rounds)
            .SelectMany(round => Enumerable.Range(1, 3).Select(taskRound => (round, taskRound)))
            .Where(slot => TaskMinimums[slot.taskRound - 1] > field)
            .Select(slot => TaskRoundPrefix(slot.round, slot.taskRound)),
    ];

    private static void AssertScheduleWarnsOncePerShortTaskRound(Competition competition, int field, int rounds, List<string> expected)
    {
        var schedule = competition.ResolveSchedule(rounds, [], "drawPhase");
        schedule.IsSuccess.Should().BeTrue($"{field} pilots x {rounds} rounds: {schedule.Code}");
        AssertOneFieldTooSmallWarningEach(schedule.Value.Warnings.Select(w => w.Message), expected, field, rounds);
    }

    [Fact]
    public void INV_1_an_undersized_F3B_group_never_refuses_and_each_short_task_round_schedules_one_fieldTooSmall_warning()
    {
        FieldsAndRounds.Sample(
            t =>
            {
                var (field, rounds) = t;
                AssertScheduleWarnsOncePerShortTaskRound(
                    CompetitionAdopting(SeedF3B.Definition, field), field, rounds, ExpectedFieldTooSmallPrefixes(field, rounds));
            },
            iter: 60);
    }

    [Fact]
    [Trait("Category", "Timing")]
    public void INV_1_an_undersized_F3B_group_never_refuses_and_each_short_task_round_draws_with_one_fieldTooSmall_warning()
    {
        FieldsAndRounds.Sample(
            t =>
            {
                var (field, rounds) = t;
                var competition = CompetitionAdopting(SeedF3B.Definition, field);
                var expected = ExpectedFieldTooSmallPrefixes(field, rounds);

                AssertScheduleWarnsOncePerShortTaskRound(competition, field, rounds, expected);

                var drawn = competition.DrawPhase(rounds, [], Now);
                drawn.IsSuccess.Should().BeTrue($"{field} pilots x {rounds} rounds: {drawn.Code}");
                AssertOneFieldTooSmallWarningEach(
                    drawn.Advisories.Where(a => a.Code == "drawPhase.fieldTooSmall").Select(a => a.Message), expected, field, rounds);
                AssertOneFieldTooSmallWarningEach(
                    drawn.Value.Warnings!.Where(a => a.Code == "drawPhase.fieldTooSmall").Select(a => a.Message), expected, field, rounds);
            },
            iter: 60);
    }

    private static void AssertOneFieldTooSmallWarningEach(IEnumerable<string> messages, List<string> expectedPrefixes, int field, int rounds)
    {
        var all = messages.ToList();
        all.Should().HaveCount(expectedPrefixes.Count, $"{field} pilots x {rounds} rounds");
        foreach (var prefix in expectedPrefixes)
        {
            all.Count(m => m.StartsWith(prefix + ":", StringComparison.Ordinal))
                .Should().Be(1, $"{prefix} warns exactly once for {field} pilots");
        }
    }

    // ------------------------------------------------------------ INV-1b

    [Fact]
    public void INV_1b_a_requested_Duration_size_of_three_draws_with_one_warning_per_round()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 10);

        var result = competition.DrawPhase(2, [], Now, targetGroupSizes: [3, null, null, 3, null, null]);

        result.IsSuccess.Should().BeTrue(result.Code);
        foreach (var round in result.Value.Rounds)
        {
            GroupSizesOf(round.TaskRounds[0]).Should().Equal(3, 3, 4);
        }

        var below = result.Advisories.Where(a => a.Code == "drawPhase.groupBelowClassMinimum").ToArray();
        below.Should().HaveCount(2);
        below.Select(a => a.Message).Should().Contain(m => m.StartsWith(TaskRoundPrefix(1, 1) + ":", StringComparison.Ordinal));
        below.Select(a => a.Message).Should().Contain(m => m.StartsWith(TaskRoundPrefix(2, 1) + ":", StringComparison.Ordinal));
        result.Value.Warnings!.Count(a => a.Code == "drawPhase.groupBelowClassMinimum").Should().Be(2);
    }

    [Fact]
    public void INV_1b_requested_sizes_that_meet_each_minimum_add_no_warning()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 10);

        var result = competition.DrawPhase(2, [], Now, targetGroupSizes: [5, 3, null, 5, 3, null]);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Advisories.Should().NotContain(a => a.Code == "drawPhase.groupBelowClassMinimum");
        result.Advisories.Should().NotContain(a => a.Code == "drawPhase.fieldTooSmall");
    }

    // ------------------------------------------------------------ INV-2

    [Fact]
    public void INV_2_prescribed_groups_below_the_minimum_warn_once_each_and_the_phase_retains_them()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);
        var field = EligibleField(competition);
        var a = TaskRoundOf(field, 4, 4, 4);   // three groups under Duration's 5
        var b = TaskRoundOf(field, 3, 3, 3, 3); // at Distance's 3: silent
        var c = TaskRoundOf(field, 4, 8);      // group 1 under Speed's 8, group 2 at it

        var result = competition.PrescribeDraw([new PrescribedRound(null, [], [a, b, c])], "CD", Now);

        result.IsSuccess.Should().BeTrue(result.Code);
        var below = result.Advisories.Where(w => w.Code == "prescribeDraw.groupBelowClassMinimum").Select(w => w.Message).ToArray();
        below.Should().HaveCount(4);
        string[] expectedPrefixes =
        [
            TaskRoundPrefix(1, 1) + ", group 1:",
            TaskRoundPrefix(1, 1) + ", group 2:",
            TaskRoundPrefix(1, 1) + ", group 3:",
            TaskRoundPrefix(1, 3) + ", group 1:",
        ];
        foreach (var prefix in expectedPrefixes)
        {
            below.Count(m => m.StartsWith(prefix, StringComparison.Ordinal)).Should().Be(1, prefix);
        }

        result.Value.Warnings!.Count(w => w.Code == "prescribeDraw.groupBelowClassMinimum").Should().Be(4);
    }

    [Fact]
    public void INV_2_prescribed_groups_at_or_above_every_minimum_add_no_warning()
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 16);
        var field = EligibleField(competition);

        var result = competition.PrescribeDraw(
            [new PrescribedRound(null, [], [TaskRoundOf(field, 8, 8), TaskRoundOf(field, 4, 4, 4, 4), TaskRoundOf(field, 8, 8)])],
            "CD", Now);

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Advisories.Should().NotContain(w => w.Code == "prescribeDraw.groupBelowClassMinimum");
    }

    // ------------------------------------------------------------ INV-3

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void INV_3_a_single_pilot_group_is_refused_in_each_F3B_task(int taskIndex)
    {
        var competition = CompetitionAdopting(SeedF3B.Definition, 12);
        var field = EligibleField(competition);
        var taskRounds = new[] { TaskRoundOf(field, 6, 6), TaskRoundOf(field, 3, 3, 3, 3), TaskRoundOf(field, 12) };
        taskRounds[taskIndex] = TaskRoundOf(field, 1, 11);

        var result = competition.PrescribeDraw([new PrescribedRound(null, [], taskRounds)], "CD", Now);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("prescribeDraw.groupTooSmall");
        result.Message.Should().StartWith(TaskRoundPrefix(1, taskIndex + 1));
    }

    // ------------------------------------------------------------ INV-4

    [Fact]
    public void INV_4_the_three_F3B_minimums_are_Should_and_each_still_binds_its_own_task_round()
    {
        // Field of 4: Duration (5) and Speed (8) are short, Distance (3) is met.
        var competition = CompetitionAdopting(SeedF3B.Definition, 4);

        var result = competition.ResolveSchedule(1, [], "drawPhase");

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.MinPerGroupByTaskRound.Should().Equal(5, 3, 8);
        result.Value.EnforcementByTaskRound.Should().AllBeEquivalentTo(MinEnforcement.Should);
        var warned = result.Value.Warnings.Select(w => w.Message).ToArray();
        warned.Should().HaveCount(2);
        warned.Should().Contain(m => m.StartsWith(TaskRoundPrefix(1, 1) + ":", StringComparison.Ordinal));
        warned.Should().Contain(m => m.StartsWith(TaskRoundPrefix(1, 3) + ":", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------ INV-6

    private static ImmutableArray<RecordedPenalty> Records(string infraction, int flightSequence, int count) =>
        [.. Enumerable.Range(0, count).Select(_ => new RecordedPenalty(infraction, flightSequence, 1))];

    [Fact]
    public void INV_6_one_contact_penalty_per_attempt_and_a_contact_still_stacks_with_a_safety_plane_crossing()
    {
        var gen = Gen.Int[0, 4].Select(Gen.Int[0, 4], Gen.Int[0, 4], Gen.Int[1, 3]);

        // Counts of 0..4 reach: object only (the once-however-many case),
        // person only, both together, neither, and each with a crossing.
        gen.Sample(
            t =>
            {
                var (objectContacts, personContacts, crossings, flight) = t;
                ImmutableArray<RecordedPenalty> recorded =
                [
                    .. Records("safetyAreaObjectContact", flight, objectContacts),
                    .. Records("safetyAreaPersonContact", flight, personContacts),
                    .. Records("safetyPlaneCrossing", flight, crossings),
                ];

                var contact = 0m;
                if (personContacts > 0)
                {
                    contact = 1000m;
                }
                else if (objectContacts > 0)
                {
                    contact = 300m;
                }

                var crossing = crossings > 0 ? 300m : 0m;

                var applied = PenaltyEngine.ApplyAggregatePenalties(5000m, recorded, SeedF3B.Definition.Penalties);

                applied.Deduction.Should().Be(
                    contact + crossing,
                    $"{objectContacts} object, {personContacts} person, {crossings} crossing on flight {flight}");
            },
            iter: 200);
    }

    [Fact]
    public void INV_6_the_engine_charges_contacts_recorded_on_different_attempts_each()
    {
        ImmutableArray<RecordedPenalty> recorded =
        [
            new("safetyAreaObjectContact", 1, 1),
            new("safetyAreaPersonContact", 2, 1),
        ];

        var applied = PenaltyEngine.ApplyAggregatePenalties(5000m, recorded, SeedF3B.Definition.Penalties);

        applied.Deduction.Should().Be(1300m);
    }

    // ------------------------------------------------------------ INV-7

    [Fact]
    public void INV_7_safetyPlaneCrossing_still_deducts_300()
    {
        var applied = PenaltyEngine.ApplyAggregatePenalties(
            5000m, [new RecordedPenalty("safetyPlaneCrossing", null, 1)], SeedF3B.Definition.Penalties);

        applied.Deduction.Should().Be(300m);
        applied.Disqualified.Should().BeFalse();
    }

    [Fact]
    public void INV_7_nonConformingWinch_still_zeroes_the_flight_and_deducts_1000()
    {
        ImmutableArray<RecordedPenalty> recorded = [new("nonConformingWinch", null, 1)];
        var result = new TaskResult(
            TaskResultState.Valid,
            new SelectedFlights([], new Dictionary<int, decimal?>()),
            RawScore: 600m);

        var raw = PenaltyEngine.ApplyRawPenalties(result, recorded, SeedF3B.Definition.Penalties).Result;
        var aggregate = PenaltyEngine.ApplyAggregatePenalties(5000m, recorded, SeedF3B.Definition.Penalties);

        raw.State.Should().Be(TaskResultState.NoResult);
        aggregate.Deduction.Should().Be(1000m);
    }

    // ------------------------------------------------------------ INV-8

    [Fact]
    public void INV_8_the_F3B_penalty_list_is_exactly_the_eight_rows_of_the_penalty_schedule()
    {
        var penalties = SeedF3B.Definition.Penalties;

        penalties.Select(p => p.InfractionType).Should().BeEquivalentTo(
            "lostPart", "outsideControl", "turnaroundTornOut", "winchTornOut",
            "safetyAreaObjectContact", "safetyAreaPersonContact",
            "safetyPlaneCrossing", "nonConformingWinch");
        penalties.Should().HaveCount(8);

        DeductionOf(penalties, "lostPart").Should().Be(100m);                // F3B.1.7 b: a lost part costs 100
        DeductionOf(penalties, "turnaroundTornOut").Should().Be(1000m);      // F3B.1.7 e: pulley loose or turnaround torn out costs 1000
        DeductionOf(penalties, "winchTornOut").Should().Be(1000m);           // F3B.1.7 f: winch torn out or parts separated costs 1000
        DeductionOf(penalties, "safetyAreaObjectContact").Should().Be(300m); // F3B.1.10 b: object contact in the safety area costs 300
        DeductionOf(penalties, "safetyAreaPersonContact").Should().Be(1000m); // F3B.1.10 b: person contact in the safety area costs 1000
        DeductionOf(penalties, "safetyPlaneCrossing").Should().Be(300m);     // F3B.2.5 h: crossing the safety plane costs 300

        EffectsOf(penalties, "lostPart").Should().Equal(PenaltyEffect.DeductPoints);
        EffectsOf(penalties, "turnaroundTornOut").Should().Equal(PenaltyEffect.DeductPoints);
        EffectsOf(penalties, "winchTornOut").Should().Equal(PenaltyEffect.DeductPoints);
        EffectsOf(penalties, "safetyAreaObjectContact").Should().Equal(PenaltyEffect.DeductPoints);
        EffectsOf(penalties, "safetyAreaPersonContact").Should().Equal(PenaltyEffect.DeductPoints);
        EffectsOf(penalties, "safetyPlaneCrossing").Should().Equal(PenaltyEffect.DeductPoints);
        EffectsOf(penalties, "outsideControl").Should().Equal(PenaltyEffect.Disqualify);  // F3B.1.7 c: control by anyone but the competitor disqualifies
        EffectsOf(penalties, "nonConformingWinch").Should().Equal(PenaltyEffect.ZeroFlight, PenaltyEffect.DeductPoints); // F3B.2.2 p: the flight is zeroed and 1000 is deducted
        DeductionOf(penalties, "nonConformingWinch").Should().Be(1000m);
    }

    [Fact]
    public void INV_8_the_six_final_score_penalties_permit_only_task_round_and_competition_scope()
    {
        var penalties = SeedF3B.Definition.Penalties;
        string[] finalScore =
        [
            "lostPart", "outsideControl", "turnaroundTornOut", "winchTornOut",
            "safetyAreaObjectContact", "safetyAreaPersonContact",
        ];

        foreach (var name in finalScore)
        {
            penalties.Single(p => p.InfractionType == name).PermittedScopes!.Value
                .Should().Equal(PenaltyScope.TaskRound, PenaltyScope.Competition);
        }
    }

    [Fact]
    public void INV_8_only_the_two_contact_infractions_share_the_contact_exclusion_group()
    {
        var penalties = SeedF3B.Definition.Penalties;

        penalties.Where(p => p.ExclusionGroups.Length > 0).Select(p => p.InfractionType)
            .Should().BeEquivalentTo("safetyAreaObjectContact", "safetyAreaPersonContact");
        penalties.Where(p => p.ExclusionGroups.Length > 0)
            .Should().OnlyContain(p => p.ExclusionGroups.Length == 1 && p.ExclusionGroups[0] == "contact");
    }

    private static decimal DeductionOf(ImmutableArray<PenaltyDefinition> penalties, string infraction) =>
        penalties.Single(p => p.InfractionType == infraction).Effects
            .Single(e => e.Effect == PenaltyEffect.DeductPoints).Points!.Value;

    private static PenaltyEffect[] EffectsOf(ImmutableArray<PenaltyDefinition> penalties, string infraction) =>
        [.. penalties.Single(p => p.InfractionType == infraction).Effects.Select(e => e.Effect)];
}
