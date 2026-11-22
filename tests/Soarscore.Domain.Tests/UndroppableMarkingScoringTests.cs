using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// Through ScoringService: a flight zeroed by an infraction the drop policy
/// lists keeps its zero in the total; any other zero is still the worst cell.
/// The class is synthetic and un-normalised (raw score passes through), so every
/// expected number is plain arithmetic over the raw scores. An oracle re-derives
/// the expected total from each cell's (score, undroppable) pair.
/// </summary>
public class UndroppableMarkingScoringTests
{
    private const string Listed = "propellerTurningAfterRun";
    private const string Unlisted = "launchOutsideCorridor";

    private static readonly DateTimeOffset Now = new(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [new() { Name = "raw", Kind = MeasuredKind.Number }];

    private static readonly ImmutableArray<PenaltyDefinition> Penalties =
    [
        new() { InfractionType = Listed, Effects = [new(PenaltyEffect.ZeroFlight)] },
        new() { InfractionType = Unlisted, Effects = [new(PenaltyEffect.ZeroFlight)] },
    ];

    internal enum Kind
    {
        Plain,
        ListedFlightScope,
        ListedEntryScope,
        UnlistedFlightScope,
        UnlistedEntryScope,
        ListedTaskRoundScope,
    }

    private static bool Marks(Kind kind) => kind is Kind.ListedFlightScope or Kind.ListedEntryScope;

    private static decimal Expected(Kind kind, decimal raw) => kind == Kind.Plain ? raw : 0m;

    private static ClassDefinition MakeClass(
        DropDimension dimension, int dropCount, DropTieBreak tieBreak, bool withList, int? roundsGate = null) => new()
        {
            Name = "Synthetic",
            Version = "1.0",
            Reflight = new ReflightRule
            {
                EntitledScores = ReflightSelection.Replacement,
                OthersScore = ReflightSelection.BetterOf,
            },
            Penalties = Penalties,
            Phases =
            [
                new PhaseDefinition
                {
                    Ordinal = 1,
                    Type = PhaseType.Preliminary,
                    Validity = new ValidityRule { MinRounds = 1 },
                    Drops =
                    [
                        new DropPolicy
                        {
                            Dimension = dimension,
                            DropCount = dropCount,
                            TieBreak = tieBreak,
                            ApplyWhenRoundsCompletedAtLeast = roundsGate,
                            UndroppableInfractions = withList ? [Listed] : null,
                        },
                    ],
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

    private sealed record Field(
        CompetitionId Id, ClassDefinition Definition, CompetitorId Subject, CompetitorId Other, GroupId[] Groups);

    private static Field NewField(ClassDefinition definition, int rounds) =>
        new(CompetitionId.New(), definition, CompetitorId.New(), CompetitorId.New(),
            [.. Enumerable.Range(0, rounds).Select(_ => GroupId.New())]);

    private static Competition BuildCompetition(Field field, Competitions.TaskRoundState state, params Penalty[] competitionPenalties)
    {
        var adopted = new AdoptedRules
        {
            Definition = field.Definition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = field.Definition.Version,
            AdoptedAt = Now,
        };
        var competition = Competition.Create(new CompetitionCreated(
            field.Id, "Undroppable Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15), "1.0.0", adopted, Now));
        competition = competition.Apply(competition.RegisterCompetitor(field.Subject, PersonId.New(), Now).Value);
        competition = competition.Apply(competition.RegisterCompetitor(field.Other, PersonId.New(), Now).Value);

        var rounds = field.Groups.Select((g, i) => new Round
        {
            Ordinal = i + 1,
            TaskRounds =
            [
                new TaskRound
                {
                    Ordinal = 1,
                    State = state,
                    TaskRef = "T",
                    Groups = [new Group { Id = g, Ordinal = 1, CompetitorRefs = [field.Subject, field.Other] }],
                },
            ],
        }).ToImmutableArray();

        competition = competition.Apply(new PhaseDrawn(
            0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, rounds, Now));
        competition = competition.Apply(new DrawAccepted(0, Now));
        return competition with { Penalties = [.. competitionPenalties] };
    }

    private static Entry NewEntry(
        Field field, int round, CompetitorId who, ReflightRole role, decimal raw, params Penalty[] penalties)
    {
        // Entries open only against a drawn competition: arrangement uses an
        // un-completed copy sharing the same ids.
        var drawn = BuildCompetition(field, Competitions.TaskRoundState.Drawn);
        var opened = drawn.OpenEntry(EntryId.New(), 0, round, 1, field.Groups[round - 1], who, role, Now).Value;
        var entry = Entry.Create(opened).Apply(new FlightOpened(1, Now));
        entry = entry.Apply(entry.CaptureMeasurement(1, "raw", MeasuredValue.Of(raw), Now, MetricDefs).Value);
        foreach (var penalty in penalties)
        {
            entry = entry.Apply(entry.RecordPenalty(penalty, Penalties).Value);
        }

        return entry;
    }

    private static Penalty FlightScope(string infraction) =>
        new() { InfractionType = infraction, Scope = PenaltyScope.Flight, FlightSequence = 1 };

    private static Penalty EntryScope(string infraction) =>
        new() { InfractionType = infraction, Scope = PenaltyScope.Entry };

    private static FinalCompetitorScore Score(Field field, IEnumerable<Entry> entries, params Penalty[] competitionPenalties)
    {
        var competition = BuildCompetition(field, Competitions.TaskRoundState.Complete, competitionPenalties);
        var result = ScoringService.ScoreCompetition(competition, entries.ToDictionary(e => e.Id));
        result.IsSuccess.Should().BeTrue(result.IsSuccess ? string.Empty : result.Code);
        return result.Value.Scores[field.Subject.ToString()];
    }

    private static Penalty[] PenaltiesFor(Kind kind) => kind switch
    {
        Kind.ListedFlightScope => [FlightScope(Listed)],
        Kind.ListedEntryScope => [EntryScope(Listed)],
        Kind.UnlistedFlightScope => [FlightScope(Unlisted)],
        Kind.UnlistedEntryScope => [EntryScope(Unlisted)],
        _ => [],
    };

    // ---------------------------------------------------------------- generator

    private static readonly Gen<Kind> AnyKind = Gen.Frequency(
        (3, Gen.Const(Kind.Plain)),
        (1, Gen.Const(Kind.ListedFlightScope)),
        (1, Gen.Const(Kind.ListedEntryScope)),
        (1, Gen.Const(Kind.UnlistedFlightScope)),
        (1, Gen.Const(Kind.UnlistedEntryScope)),
        (1, Gen.Const(Kind.ListedTaskRoundScope)));

    // Tie-heavy raw scores, so plain zeros and equal cells reach the drop boundary.
    private static readonly Gen<decimal> Raw = Gen.Frequency(
        (3, Gen.Int[0, 3].Select(i => i * 100m)),
        (1, Gen.Int[0, 100_000].Select(i => i / 100m)));

    private static readonly Gen<(int Rounds, int DropCount, DropTieBreak TieBreak, DropDimension Dimension, (Kind Kind, decimal Raw)[] Cells)> Scenarios =
        from rounds in Gen.Frequency((4, Gen.Int[3, 8]), (1, Gen.Int[14, 16]))
        from dropCount in Gen.Int[1, 3]
        from latest in Gen.Bool
        from byRound in Gen.Bool
        from cells in Gen.Select(AnyKind, Raw).Array[rounds]
        select (rounds, dropCount, latest ? DropTieBreak.Latest : DropTieBreak.Earliest,
            byRound ? DropDimension.ByRound : DropDimension.ByTask, cells);

    private static (decimal Score, decimal PreDrop, decimal BestDropped) Oracle(
        (Kind Kind, decimal Raw)[] cells, int dropCount, DropTieBreak tieBreak, bool honourMarks)
    {
        var rows = cells.Select((c, i) => (Round: i + 1, Score: Expected(c.Kind, c.Raw), Marked: honourMarks && Marks(c.Kind))).ToArray();
        var dropped = rows.Where(r => !r.Marked)
            .OrderBy(r => r.Score).ThenBy(r => tieBreak == DropTieBreak.Latest ? -r.Round : r.Round)
            .Take(dropCount).ToArray();
        var total = rows.Sum(r => r.Score);
        return (total - dropped.Sum(r => r.Score), total, dropped.Length == 0 ? 0m : dropped.Max(r => r.Score));
    }

    private static (FinalCompetitorScore Actual, Field Field) Fly(
        (int Rounds, int DropCount, DropTieBreak TieBreak, DropDimension Dimension, (Kind Kind, decimal Raw)[] Cells) s, bool withList)
    {
        var field = NewField(MakeClass(s.Dimension, s.DropCount, s.TieBreak, withList), s.Rounds);
        var entries = new List<Entry>();
        var competitionPenalties = new List<Penalty>();
        for (var round = 1; round <= s.Rounds; round++)
        {
            var (kind, raw) = s.Cells[round - 1];
            entries.Add(NewEntry(field, round, field.Subject, ReflightRole.Original, raw, PenaltiesFor(kind)));
            entries.Add(NewEntry(field, round, field.Other, ReflightRole.Original, 100m));
            if (kind == Kind.ListedTaskRoundScope)
            {
                competitionPenalties.Add(new Penalty
                {
                    InfractionType = Listed,
                    Scope = PenaltyScope.TaskRound,
                    CompetitorRef = field.Subject,
                    TaskRound = new TaskRoundCoordinate(0, round, 1),
                });
            }
        }

        return (Score(field, entries, [.. competitionPenalties]), field);
    }

    private static void Classify(UndroppableDropPropertyTests.Coverage coverage, (Kind Kind, decimal Raw)[] cells, int dropCount)
    {
        foreach (var kind in cells.Select(c => c.Kind).Distinct())
        {
            coverage.Hit(kind.ToString());
        }

        var markedZeros = cells.Count(c => Marks(c.Kind));
        if (markedZeros > 0 && cells.Any(c => !Marks(c.Kind) && Expected(c.Kind, c.Raw) > 0))
        {
            coverage.Hit("markedZeroBesideDroppableCells");
        }

        if (markedZeros >= dropCount && cells.Length - markedZeros < dropCount)
        {
            coverage.Hit("fewerEligibleThanDropCount");
        }

        if (cells.Count(c => !Marks(c.Kind) && Expected(c.Kind, c.Raw) == 0) >= 2 && markedZeros > 0)
        {
            coverage.Hit("droppableZeroTiesAMarkedZero");
        }

        if (cells.Length >= 14)
        {
            coverage.Hit("scaleCeiling");
        }
    }

    // ----------------------------------------------------------------- properties

    [Fact]
    public void A_flight_zeroed_by_a_listed_infraction_at_flight_or_entry_scope_is_kept_while_every_other_zero_stays_droppable_and_a_task_round_scope_record_never_marks()
    {
        var coverage = new UndroppableDropPropertyTests.Coverage();
        Scenarios.Sample(s =>
        {
            Classify(coverage, s.Cells, s.DropCount);

            var (actual, _) = Fly(s, withList: true);

            var expected = Oracle(s.Cells, s.DropCount, s.TieBreak, honourMarks: true);
            actual.Score.Should().Be(expected.Score);
            actual.PreDropScore.Should().Be(expected.PreDrop);
            actual.BestDroppedScore.Should().Be(expected.BestDropped);
        }, iter: 60);

        coverage.RequireReached(
            nameof(Kind.ListedFlightScope), nameof(Kind.ListedEntryScope), nameof(Kind.UnlistedFlightScope),
            nameof(Kind.UnlistedEntryScope), nameof(Kind.ListedTaskRoundScope),
            "markedZeroBesideDroppableCells", "droppableZeroTiesAMarkedZero", "scaleCeiling");
    }

    [Fact]
    public void A_class_with_no_infraction_list_scores_every_input_as_the_plain_lowest_cells_dropped()
    {
        var coverage = new UndroppableDropPropertyTests.Coverage();
        Scenarios.Sample(s =>
        {
            Classify(coverage, s.Cells, s.DropCount);

            var (actual, _) = Fly(s, withList: false);

            var expected = Oracle(s.Cells, s.DropCount, s.TieBreak, honourMarks: false);
            actual.Score.Should().Be(expected.Score);
            actual.PreDropScore.Should().Be(expected.PreDrop);
            actual.BestDroppedScore.Should().Be(expected.BestDropped);
        }, iter: 60);

        coverage.RequireReached(nameof(Kind.ListedFlightScope), nameof(Kind.ListedEntryScope), "scaleCeiling");
    }

    // ------------------------------------------------------------ re-flight

    [Theory]
    [InlineData(PenaltyScope.Flight)]
    [InlineData(PenaltyScope.Entry)]
    public void A_re_flight_that_replaces_the_penalised_entry_clears_the_original_restart_so_the_cell_is_droppable(PenaltyScope scope)
    {
        // Round 1: the original attempt (restart, zero) is annulled by a whole-group re-flight
        // that scores 100. Rounds 2-5 score 500. The re-flown 100 is the worst round and goes.
        var field = NewField(MakeClass(DropDimension.ByRound, 1, DropTieBreak.Latest, withList: true), 5);
        var entries = Rounds2To5(field);
        entries.Add(NewEntry(field, 1, field.Subject, ReflightRole.Original, 300m, Restart(scope)));
        entries.Add(NewEntry(field, 1, field.Subject, ReflightRole.Entitled, 100m));
        entries.Add(NewEntry(field, 1, field.Other, ReflightRole.Original, 100m));

        var score = Score(field, entries);

        score.PreDropScore.Should().Be(2100m);
        score.Score.Should().Be(2000m);
        score.BestDroppedScore.Should().Be(100m);
    }

    [Theory]
    [InlineData(PenaltyScope.Flight)]
    [InlineData(PenaltyScope.Entry)]
    public void A_re_flights_own_listed_penalty_marks_its_cell(PenaltyScope scope)
    {
        // Round 1: the original flew 300 clean; the re-flight has its own restart (zero) and
        // replaces it. The zero is kept, so a 500 round is dropped instead.
        var field = NewField(MakeClass(DropDimension.ByRound, 1, DropTieBreak.Latest, withList: true), 5);
        var entries = Rounds2To5(field);
        entries.Add(NewEntry(field, 1, field.Subject, ReflightRole.Original, 300m));
        entries.Add(NewEntry(field, 1, field.Subject, ReflightRole.Entitled, 250m, Restart(scope)));
        entries.Add(NewEntry(field, 1, field.Other, ReflightRole.Original, 100m));

        var score = Score(field, entries);

        score.PreDropScore.Should().Be(2000m);
        score.Score.Should().Be(1500m);
        score.BestDroppedScore.Should().Be(500m);
    }

    private static Penalty Restart(PenaltyScope scope) =>
        scope == PenaltyScope.Flight ? FlightScope(Listed) : EntryScope(Listed);

    private static List<Entry> Rounds2To5(Field field)
    {
        var entries = new List<Entry>();
        for (var round = 2; round <= 5; round++)
        {
            entries.Add(NewEntry(field, round, field.Subject, ReflightRole.Original, 500m));
            entries.Add(NewEntry(field, round, field.Other, ReflightRole.Original, 100m));
        }

        return entries;
    }

    // ------------------------------------------------------------ first scenario

    private static (decimal[] Raws, int RestartRound) Scenario => ([600m, 250m, 362m, 580m, 700m], 2);

    private static FinalCompetitorScore FlyMotorRestartScenario(bool withList)
    {
        var field = NewField(
            MakeClass(DropDimension.ByRound, 1, DropTieBreak.Latest, withList, roundsGate: 5), 5);
        var entries = new List<Entry>();
        for (var round = 1; round <= 5; round++)
        {
            var penalties = round == Scenario.RestartRound ? new[] { EntryScope(Listed) } : [];
            entries.Add(NewEntry(field, round, field.Subject, ReflightRole.Original, Scenario.Raws[round - 1], penalties));
            entries.Add(NewEntry(field, round, field.Other, ReflightRole.Original, 100m));
        }

        return Score(field, entries);
    }

    [Fact]
    public void A_motor_restart_zero_is_kept_and_the_next_lowest_round_is_dropped_in_the_total()
    {
        // Rounds 600, 0 (restart), 362, 580, 700 with the F5J-style drop of 1 from five rounds.
        var score = FlyMotorRestartScenario(withList: true);

        score.PreDropScore.Should().Be(2242m);
        score.BestDroppedScore.Should().Be(362m);
        score.Score.Should().Be(1880m);
    }

    [Fact]
    public void Without_the_opt_in_the_same_motor_restart_zero_is_dropped_as_the_worst_round()
    {
        var score = FlyMotorRestartScenario(withList: false);

        score.PreDropScore.Should().Be(2242m);
        score.BestDroppedScore.Should().Be(0m);
        score.Score.Should().Be(2242m);
    }
}
