// The competition walk: reflight rulings, undroppable markers, deductions with the total floor,
// recorded tie-break outcomes and the refusal of an undeclared task.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

public class ScoringWalkTests
{
    private const string Listed = "propellerTurningAfterRun";
    private const string Deduction = "wrongLaunchDirection";
    private const string ListedDeduction = "unsafeLaunch";

    private static readonly DateTimeOffset Now = new(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [new() { Name = "raw", Kind = MeasuredKind.Number }];

    private static readonly ImmutableArray<PenaltyDefinition> Penalties =
    [
        new() { InfractionType = Listed, Effects = [new(PenaltyEffect.ZeroFlight)] },
        new() { InfractionType = Deduction, Effects = [new(PenaltyEffect.DeductPoints, 100)] },
        new() { InfractionType = ListedDeduction, Effects = [new(PenaltyEffect.DeductPoints, 100)] },
    ];

    private static readonly ReflightRule Silent = new()
    {
        EntitledScores = ReflightSelection.UndefinedRequiresRuling,
        OthersScore = ReflightSelection.UndefinedRequiresRuling,
    };

    private sealed record Field(ClassDefinition Definition, Competition Competition, CompetitorId Subject, CompetitorId Other, GroupId[] Groups);

    private static ClassDefinition ClassWith(
        ReflightRule rule,
        ImmutableArray<DropPolicy> drops = default,
        bool? floorTotalAtZero = null,
        ImmutableArray<TieBreakDirective> tieBreaks = default) => new()
        {
            Name = "Synthetic",
            Version = "1.0",
            Reflight = rule,
            Penalties = Penalties,
            FloorTotalAtZero = floorTotalAtZero,
            Phases =
            [
                new PhaseDefinition
                {
                    Ordinal = 1,
                    Type = PhaseType.Preliminary,
                    Validity = new ValidityRule { MinRounds = 1 },
                    Drops = drops.IsDefault ? [] : drops,
                    TieBreaks = tieBreaks.IsDefault ? [] : tieBreaks,
                    Tasks =
                    [
                        new TaskDefinition
                        {
                            Code = "T",
                            Name = "Test task",
                            Metrics = MetricDefs,
                            Flights = new LastFlight(),
                            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
                            Score = [new RateTerm { MetricRef = "raw", Rate = 1 }],
                        },
                    ],
                },
            ],
        };

    private static ImmutableArray<DropPolicy> DropLowestRound() =>
    [
        new()
        {
            Dimension = DropDimension.ByRound,
            DropCount = 1,
            TieBreak = DropTieBreak.Latest,
            UndroppableInfractions = [Listed, ListedDeduction],
        },
    ];

    private static Field NewField(ClassDefinition definition, int rounds, string taskRef = "T")
    {
        var subject = CompetitorId.New();
        var other = CompetitorId.New();
        var groups = Enumerable.Range(0, rounds).Select(_ => GroupId.New()).ToArray();
        var adopted = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Walk Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15), "1.0.0", adopted, Now));
        competition = competition.Apply(competition.RegisterCompetitor(subject, PersonId.New(), Now).Value);
        competition = competition.Apply(competition.RegisterCompetitor(other, PersonId.New(), Now).Value);

        var drawnRounds = groups.Select((g, i) => new Round
        {
            Ordinal = i + 1,
            TaskRounds =
            [
                new TaskRound
                {
                    Ordinal = 1,
                    State = Competitions.TaskRoundState.Complete,
                    TaskRef = taskRef,
                    Groups = [new Group { Id = g, Ordinal = 1, CompetitorRefs = [subject, other] }],
                },
            ],
        }).ToImmutableArray();
        competition = competition.Apply(new PhaseDrawn(
            0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, drawnRounds, Now));
        competition = competition.Apply(new DrawAccepted(0, Now));

        return new Field(definition, competition, subject, other, groups);
    }

    private static Entry Fly(
        Field field, int round, CompetitorId who, ReflightRole role, decimal raw, params Penalty[] penalties)
    {
        var entry = Entry.Create(new EntryOpened(
            EntryId.New(), field.Competition.Id, 0, round, 1, field.Groups[round - 1], who, role, Now))
            .Apply(new FlightOpened(1, Now));
        entry = entry.Apply(entry.CaptureMeasurement(1, "raw", MeasuredValue.Of(raw), Now, MetricDefs).Value);
        foreach (var penalty in penalties)
        {
            entry = entry.Apply(entry.RecordPenalty(penalty, field.Definition.Penalties).Value);
        }

        return entry;
    }

    private static Penalty UnsafeLaunch() => new() { InfractionType = ListedDeduction, Scope = PenaltyScope.Entry };

    private static Penalty Restart() => new() { InfractionType = Listed, Scope = PenaltyScope.Entry };

    private static Result<CompetitionResult> ScoreIn(Competition competition, params Entry[] entries) =>
        ScoringService.ScoreCompetition(competition, entries.ToDictionary(e => e.Id));

    private static Result<CompetitionResult> Score(Field field, params Entry[] entries) =>
        ScoreIn(field.Competition, entries);

    private static ReflightRuling Ruling(Field field, TaskRoundCoordinate at, ReflightSelection selection) => new()
    {
        TaskRound = at,
        CompetitorRef = field.Subject,
        Selection = selection,
        Reason = "CD decision",
        At = Now,
    };

    private static decimal SubjectScore(Field field, Result<CompetitionResult> result)
    {
        result.IsSuccess.Should().BeTrue(result.IsSuccess ? string.Empty : result.Code);
        return result.Value.Scores[field.Subject.ToString()].Score;
    }

    // --------------------------------------------------------------- undeclared task

    [Fact]
    public void A_task_round_naming_a_task_the_class_does_not_declare_refuses_the_score_with_a_stable_code()
    {
        var field = NewField(ClassWith(Silent), 1, taskRef: "Z");

        var result = Score(field, Fly(field, 1, field.Subject, ReflightRole.Original, 100m));

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("score.taskNotDeclared");
    }

    // --------------------------------------------------------------- reflight rulings

    private static Entry[] ReflightPair(Field field) =>
    [
        Fly(field, 2, field.Subject, ReflightRole.Original, 100m),
        Fly(field, 2, field.Subject, ReflightRole.Entitled, 50m),
        Fly(field, 1, field.Subject, ReflightRole.Original, 10m),
    ];

    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(0, 1, 1)]
    [InlineData(0, 2, 2)]
    public void A_ruling_for_another_phase_round_or_task_round_does_not_fill_this_task_rounds_silence(int phase, int round, int taskRound)
    {
        var field = NewField(ClassWith(Silent), 2);
        var competition = field.Competition with
        {
            Rulings = [Ruling(field, new TaskRoundCoordinate(phase, round, taskRound), ReflightSelection.BetterOf)],
        };

        var result = ScoreIn(competition, ReflightPair(field));

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("score.reflightRequiresRuling");
    }

    [Fact]
    public void A_ruling_for_this_task_round_fills_the_silence()
    {
        var field = NewField(ClassWith(Silent), 2);
        var competition = field.Competition with
        {
            Rulings = [Ruling(field, new TaskRoundCoordinate(0, 2, 1), ReflightSelection.BetterOf)],
        };

        var result = ScoreIn(competition, ReflightPair(field));

        SubjectScore(field, result).Should().Be(110m);
    }

    [Theory]
    [InlineData(false, 100)]
    [InlineData(true, 50)]
    public void When_the_ruling_is_logged_twice_the_last_one_governs_in_either_log_order(bool replacementLast, int roundScore)
    {
        var field = NewField(ClassWith(Silent), 1);
        var at = new TaskRoundCoordinate(0, 1, 1);
        ReflightRuling[] log = replacementLast
            ? [Ruling(field, at, ReflightSelection.BetterOf), Ruling(field, at, ReflightSelection.Replacement)]
            : [Ruling(field, at, ReflightSelection.Replacement), Ruling(field, at, ReflightSelection.BetterOf)];

        var result = ScoreIn(
            field.Competition with { Rulings = [.. log] },
            Fly(field, 1, field.Subject, ReflightRole.Original, 100m),
            Fly(field, 1, field.Subject, ReflightRole.Entitled, 50m));

        SubjectScore(field, result).Should().Be(roundScore);
    }

    // --------------------------------------------------------------- undroppable marker

    [Fact]
    public void A_clean_reflight_that_ties_the_penalised_original_takes_the_cell_so_the_zero_is_droppable()
    {
        var rule = new ReflightRule { EntitledScores = ReflightSelection.Replacement, OthersScore = ReflightSelection.BetterOf };
        var field = NewField(ClassWith(rule, DropLowestRound()), 2);

        var result = Score(
            field,
            Fly(field, 1, field.Subject, ReflightRole.Original, 300m, Restart()),
            Fly(field, 1, field.Subject, ReflightRole.Entitled, 0m),
            Fly(field, 2, field.Subject, ReflightRole.Original, 500m));

        SubjectScore(field, result).Should().Be(500m);
    }

    [Fact]
    public void A_marked_original_that_beats_a_clean_reflight_keeps_its_marker_so_its_cell_stays_in_the_total()
    {
        var rule = new ReflightRule { EntitledScores = ReflightSelection.BetterOf, OthersScore = ReflightSelection.BetterOf };
        var field = NewField(ClassWith(rule, DropLowestRound()), 2);

        var result = Score(
            field,
            Fly(field, 1, field.Subject, ReflightRole.Original, 400m, UnsafeLaunch()),
            Fly(field, 1, field.Subject, ReflightRole.Entitled, 250m),
            Fly(field, 2, field.Subject, ReflightRole.Original, 500m));

        SubjectScore(field, result).Should().Be(300m);
    }

    [Fact]
    public void A_penalised_reflight_that_loses_to_the_original_does_not_mark_the_originals_cell()
    {
        var rule = new ReflightRule { EntitledScores = ReflightSelection.BetterOf, OthersScore = ReflightSelection.BetterOf };
        var field = NewField(ClassWith(rule, DropLowestRound()), 2);

        var result = Score(
            field,
            Fly(field, 1, field.Subject, ReflightRole.Original, 300m),
            Fly(field, 1, field.Subject, ReflightRole.Entitled, 250m, Restart()),
            Fly(field, 2, field.Subject, ReflightRole.Original, 500m));

        SubjectScore(field, result).Should().Be(500m);
    }

    [Fact]
    public void An_entry_with_a_listed_infraction_is_undroppable_and_one_without_is_not()
    {
        var field = NewField(ClassWith(Silent, DropLowestRound()), 1);
        var phase = field.Definition.Phases[0];

        ScoringService.IsUndroppable(Fly(field, 1, field.Subject, ReflightRole.Original, 10m, Restart()), phase).Should().BeTrue();
        ScoringService.IsUndroppable(Fly(field, 1, field.Subject, ReflightRole.Original, 10m), phase).Should().BeFalse();
        ScoringService.IsUndroppable(Fly(field, 1, field.Subject, ReflightRole.Original, 10m, Restart()), phase with { Drops = [] }).Should().BeFalse();
    }

    // --------------------------------------------------------------- deductions and the total floor

    private static Competition WithRound1Deduction(Field field) => field.Competition with
    {
        Penalties =
        [
            new Penalty
            {
                InfractionType = Deduction,
                Scope = PenaltyScope.TaskRound,
                CompetitorRef = field.Subject,
                TaskRound = new TaskRoundCoordinate(0, 1, 1),
            },
        ],
    };

    [Theory]
    [InlineData(null, 300, 400, 600, 200, 600)]
    [InlineData(true, 300, 400, 600, 200, 600)]
    [InlineData(true, 50, 400, 350, 0, 350)]
    [InlineData(null, 50, 400, 350, -50, 350)]
    public void A_deduction_comes_off_the_final_total_and_every_round_total_and_the_floor_clamps_only_below_zero(
        bool? floor, int round1, int round2, int final, int totalAfterRound1, int totalAfterRound2)
    {
        var field = NewField(ClassWith(Silent, floorTotalAtZero: floor), 2);

        var result = ScoreIn(
            WithRound1Deduction(field),
            Fly(field, 1, field.Subject, ReflightRole.Original, round1),
            Fly(field, 2, field.Subject, ReflightRole.Original, round2));

        SubjectScore(field, result).Should().Be(final);
        var roundTotals = result.Value.RoundTotals[field.Subject.ToString()];
        roundTotals.Select(t => t.Score).Should().Equal(totalAfterRound1, totalAfterRound2);
    }

    // --------------------------------------------------------------- recorded tie-break outcome

    [Fact]
    public void A_recorded_outcome_for_the_ranked_phase_orders_a_tied_pair_and_clears_the_pending_tie_break()
    {
        var field = NewField(ClassWith(Silent, tieBreaks: [new AdditionalFullRound()]), 1);
        var competition = field.Competition with
        {
            TieBreakOutcomes =
            [
                new TieBreakOutcome
                {
                    PhaseOrdinal = 0,
                    Directive = new AdditionalFullRound(),
                    Placings = [new(field.Other, 1), new(field.Subject, 2)],
                    Reason = "extra round flown",
                    At = Now,
                },
            ],
        };

        var result = ScoreIn(
            competition,
            Fly(field, 1, field.Subject, ReflightRole.Original, 100m),
            Fly(field, 1, field.Other, ReflightRole.Original, 100m));

        result.IsSuccess.Should().BeTrue();
        result.Value.Placings[field.Other.ToString()].Should().Be(1);
        result.Value.Placings[field.Subject.ToString()].Should().Be(2);
        result.Value.PendingTieBreaks.Should().BeEmpty();
    }

    // --------------------------------------------------------------- phases

    [Fact]
    public void A_later_phases_scores_add_to_the_totals_carried_from_the_earlier_phase()
    {
        var single = ClassWith(Silent);
        var definition = single with { Phases = [single.Phases[0], single.Phases[0] with { Ordinal = 2, Type = PhaseType.Flyoff }] };
        var field = NewField(definition, 1);
        var flyoffGroup = GroupId.New();
        var competition = field.Competition.Apply(new PhaseDrawn(
            1,
            PhaseType.Flyoff,
            new Draw { CreatedAt = Now, Status = "drawn" },
            [new Round
            {
                Ordinal = 1,
                TaskRounds =
                [
                    new TaskRound
                    {
                        Ordinal = 1,
                        State = Competitions.TaskRoundState.Complete,
                        TaskRef = "T",
                        Groups = [new Group { Id = flyoffGroup, Ordinal = 1, CompetitorRefs = [field.Subject, field.Other] }],
                    },
                ],
            }],
            Now));

        var preliminary = Fly(field, 1, field.Subject, ReflightRole.Original, 100m);
        var flyoff = Entry.Create(new EntryOpened(
            EntryId.New(), field.Competition.Id, 1, 1, 1, flyoffGroup, field.Subject, ReflightRole.Original, Now))
            .Apply(new FlightOpened(1, Now));
        flyoff = flyoff.Apply(flyoff.CaptureMeasurement(1, "raw", MeasuredValue.Of(200m), Now, MetricDefs).Value);

        var result = ScoreIn(competition, preliminary, flyoff);

        SubjectScore(field, result).Should().Be(300m);
    }
}
