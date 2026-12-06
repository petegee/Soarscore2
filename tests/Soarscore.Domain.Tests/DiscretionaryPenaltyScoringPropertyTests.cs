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
/// <para>Scoring properties for discretionary penalties, through
/// <see cref="ScoringService.ScoreCompetition"/>. The discretionary records are
/// built directly as stored <see cref="Penalty"/> values, because scoring reads what
/// the event log holds; the decide function has its own properties.</para>
/// <para>The class is synthetic and class-agnostic (NFR-1): a rate-1 task whose round
/// score is the captured value, so expected totals are plain arithmetic. Where a
/// property needs normalisation it is configured on the task, and the assertions are
/// metamorphic (with the penalty minus without it), so no normalisation is re-derived here.</para>
/// <para>Generators produce ties (values drawn from a small range), single-pilot
/// groups (one competitor), dropped rounds, and up to four competitors and three rounds.</para>
/// </summary>
public class DiscretionaryPenaltyScoringPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 9, 0, 0, TimeSpan.Zero);

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [new() { Name = "value", Kind = MeasuredKind.Number }];

    // Two declared penalties sharing an exclusion group: the group resolves declared penalties only,
    // so no discretionary record may be suppressed by it.
    private static readonly ImmutableArray<PenaltyDefinition> SafetyDefinitions =
    [
        new()
        {
            InfractionType = "safetyA",
            Accrual = PenaltyAccrual.OncePerAttempt,
            ExclusionGroups = ["safety"],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
        },
        new()
        {
            InfractionType = "safetyB",
            Accrual = PenaltyAccrual.OncePerAttempt,
            ExclusionGroups = ["safety"],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300m)],
        },
    ];

    private sealed record Field(Competition Competition, Dictionary<EntryId, Entry> Entries, CompetitorId[] Competitors);

    private static TaskDefinition MakeTask(Normalisation? normalise = null) => new()
    {
        Code = "T",
        Name = "Test task",
        Metrics = MetricDefs,
        Flights = new LastFlight(),
        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = [new RateTerm { MetricRef = "value", Rate = 1 }],
        Normalise = normalise,
    };

    private static ClassDefinition MakeClass(
        TaskDefinition task,
        bool? floorTotal = null,
        ImmutableArray<DropPolicy> drops = default,
        ImmutableArray<PenaltyDefinition> penalties = default) => new()
        {
            Name = "Synthetic",
            Version = "1.0",
            Reflight = new ReflightRule
            {
                EntitledScores = ReflightSelection.Replacement,
                OthersScore = ReflightSelection.BetterOf,
            },
            Penalties = penalties.IsDefault ? [] : penalties,
            FloorTotalAtZero = floorTotal,
            Phases =
            [
                new PhaseDefinition
                {
                    Ordinal = 1,
                    Type = PhaseType.Preliminary,
                    Validity = new ValidityRule { MinRounds = 1 },
                    Drops = drops.IsDefault ? [] : drops,
                    Tasks = [task],
                },
            ],
        };

    /// <summary>
    /// Builds a competition under <paramref name="classDefinition"/> with one competitor per
    /// row of <paramref name="values"/> and one round per column. Row i, column r is competitor
    /// i's captured value in round r+1. Entries open against the accepted draw, as in ScoreFloorTests.
    /// </summary>
    private static Field BuildField(ClassDefinition classDefinition, decimal[][] values)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = classDefinition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = classDefinition.Version,
            AdoptedAt = Now,
        };
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Discretionary Scoring Test", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, Now));

        var competitors = values.Select(_ => CompetitorId.New()).ToArray();
        foreach (var competitor in competitors)
        {
            var registered = competition.RegisterCompetitor(competitor, PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
        }

        var drawn = competition.DrawPhase(values[0].Length, [], Now);
        drawn.IsSuccess.Should().BeTrue();
        competition = competition.Apply(drawn.Value);
        competition = competition.Apply(new DrawAccepted(0, Now));

        var entries = new Dictionary<EntryId, Entry>();
        foreach (var round in competition.Phases[0].Rounds)
        {
            var taskRound = round.TaskRounds[0];
            foreach (var group in taskRound.Groups)
            {
                foreach (var competitorRef in group.CompetitorRefs)
                {
                    var row = values[Array.IndexOf(competitors, competitorRef)];
                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, competitorRef, ReflightRole.Original, Now);
                    opened.IsSuccess.Should().BeTrue();

                    var entry = Entry.Create(opened.Value).Apply(new FlightOpened(1, Now));
                    var captured = entry.CaptureMeasurement(1, "value", MeasuredValue.Of(row[round.Ordinal - 1]), Now, MetricDefs);
                    captured.IsSuccess.Should().BeTrue();
                    entries[entry.Id] = entry.Apply(captured.Value);
                }
            }
        }

        return new Field(competition, entries, competitors);
    }

    private static CompetitionResult Score(Competition competition, Field field)
    {
        var result = ScoringService.ScoreCompetition(competition, field.Entries);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private static Penalty Discretionary(CompetitorId subject, PenaltyEffectSpec effect, TaskRoundCoordinate? taskRound = null) =>
        new()
        {
            Scope = taskRound is null ? PenaltyScope.Competition : PenaltyScope.TaskRound,
            CompetitorRef = subject,
            TaskRound = taskRound,
            Discretionary = effect,
            Reason = "conduct at the launch point",
        };

    private static Penalty Declared(string infractionType, CompetitorId subject) => new()
    {
        InfractionType = infractionType,
        Scope = PenaltyScope.Competition,
        CompetitorRef = subject,
        TaskRound = new TaskRoundCoordinate(0, 1, 1),
    };

    // A competitor-by-round matrix of values 0..300 in steps of 10: small enough to tie often.
    private static Gen<decimal[][]> Matrix(int competitors, int rounds) =>
        Gen.Int[0, 30].Array[competitors * rounds, competitors * rounds].Select(flat =>
            Enumerable.Range(0, competitors)
                .Select(i => Enumerable.Range(0, rounds).Select(r => flat[(i * rounds) + r] * 10m).ToArray())
                .ToArray());

    // ================================================================ normalised total

    [Fact]
    public void Discretionary_deduction_reduces_the_normalised_total_by_exactly_its_points_on_every_task()
    {
        // Normalisation runs per task-round before the deduction. A discretionary DeductPoints
        // is applied to the normalised total, after it, so the subject's total falls by exactly
        // the points and no other competitor's total moves. Both directions are covered.
        var directions = Gen.OneOfConst(NormalisationDirection.HigherIsBetter, NormalisationDirection.LowerIsBetter);
        var gen = from direction in directions
                  from competitors in Gen.Int[1, 4]
                  from rounds in Gen.Int[1, 3]
                  from matrix in Matrix(competitors, rounds)
                  from subject in Gen.Int[0, competitors - 1]
                  from points in Gen.Int[1, 300]
                  select (direction, matrix, subject, points);

        gen.Sample(t =>
        {
            var (direction, matrix, subject, points) = t;
            // Values start at 10 so the lower-is-better direction never divides by a zero time.
            var positive = matrix.Select(row => row.Select(v => v + 10m).ToArray()).ToArray();
            var task = MakeTask(new Normalisation { Direction = direction, WinnerScore = 1000 });
            var field = BuildField(MakeClass(task), positive);
            var subjectRef = field.Competitors[subject];

            var baseline = Score(field.Competition, field);
            var penalised = Score(field.Competition with
            {
                Penalties = [Discretionary(subjectRef, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points))],
            }, field);

            penalised.Scores[subjectRef.ToString()].Score.Should().Be(baseline.Scores[subjectRef.ToString()].Score - points);
            foreach (var other in field.Competitors.Where(c => c != subjectRef))
            {
                penalised.Scores[other.ToString()].Score.Should().Be(baseline.Scores[other.ToString()].Score,
                    "a discretionary deduction is applied to its own competitor's total only");
            }
        });
    }

    [Theory]
    [InlineData(NormalisationDirection.HigherIsBetter)]
    [InlineData(NormalisationDirection.LowerIsBetter)]
    public void Discretionary_deduction_at_the_scale_ceiling_reduces_only_the_subject_total(NormalisationDirection direction)
    {
        // The scale ceiling (~65 pilots × ~16 rounds, the largest corpus fixtures). Values cycle
        // through ten levels, so the field is full of ties. Not a property: one fixed field at the ceiling.
        const int pilots = 65;
        const int rounds = 16;
        var matrix = Enumerable.Range(0, pilots)
            .Select(i => Enumerable.Range(0, rounds)
                .Select(r => (decimal)(10 + ((((i * 7) + (r * 3)) % 10) * 10)))
                .ToArray())
            .ToArray();
        var task = MakeTask(new Normalisation { Direction = direction, WinnerScore = 1000 });
        var field = BuildField(MakeClass(task), matrix);
        var subjectRef = field.Competitors[40];

        var baseline = Score(field.Competition, field);
        var penalised = Score(field.Competition with
        {
            Penalties = [Discretionary(subjectRef, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 250m))],
        }, field);

        penalised.Scores[subjectRef.ToString()].Score.Should().Be(baseline.Scores[subjectRef.ToString()].Score - 250m);
        foreach (var other in field.Competitors.Where(c => c != subjectRef))
        {
            penalised.Scores[other.ToString()].Score.Should().Be(baseline.Scores[other.ToString()].Score);
        }
    }

    // ================================================================= after the drop

    [Fact]
    public void Discretionary_deduction_counts_after_the_drop_when_its_round_is_dropped()
    {
        // Drop-worst discards the lowest round. A deduction recorded against that dropped round
        // is still taken from the total: it applies after the drop, not to the round before it.
        var drops = ImmutableArray.Create(new DropPolicy { Dimension = DropDimension.ByRound, DropCount = 1 });
        var gen = from subject in Matrix(1, 3)
                  from other in Matrix(1, 3)
                  from points in Gen.Int[1, 200]
                  select (subject: subject[0], other: other[0], points);

        gen.Sample(t =>
        {
            var (subjectRow, otherRow, points) = t;
            var field = BuildField(MakeClass(MakeTask(), drops: drops), [subjectRow, otherRow]);
            var subjectRef = field.Competitors[0];

            var dropped = Array.IndexOf(subjectRow, subjectRow.Min());
            var droppedRound = new TaskRoundCoordinate(0, dropped + 1, 1);

            var baseline = Score(field.Competition, field);
            baseline.Scores[subjectRef.ToString()].Score.Should().Be(subjectRow.Sum() - subjectRow.Min(),
                "drop-worst keeps the two best of three rounds");

            var penalised = Score(field.Competition with
            {
                Penalties = [Discretionary(subjectRef, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), droppedRound)],
            }, field);

            penalised.Scores[subjectRef.ToString()].Score.Should().Be(baseline.Scores[subjectRef.ToString()].Score - points);
        });
    }

    // ================================================================ cumulative and exclusion

    [Fact]
    public void Discretionary_deductions_are_cumulative_and_no_exclusion_group_suppresses_them()
    {
        // Each discretionary record counts once: n records of P take n × P, including when
        // the declared penalties beside them share an exclusion group. Measured against the
        // same competition with only the declared penalties, so the declared arithmetic cancels out.
        var gen = from declaredA in Gen.Bool
                  from declaredB in Gen.Bool
                  from records in Gen.Int[1, 4]
                  from points in Gen.OneOfConst(50m, 120m, 300m)
                  from matrix in Matrix(2, 1)
                  select (declaredA, declaredB, records, points, matrix);

        gen.Sample(t =>
        {
            var (declaredA, declaredB, records, points, matrix) = t;
            var field = BuildField(MakeClass(MakeTask(), penalties: SafetyDefinitions), matrix);
            var subjectRef = field.Competitors[0];

            var declared = new List<Penalty>();
            if (declaredA)
            {
                declared.Add(Declared("safetyA", subjectRef));
            }

            if (declaredB)
            {
                declared.Add(Declared("safetyB", subjectRef));
            }

            var declaredOnly = Score(field.Competition with { Penalties = [.. declared] }, field);
            var discretionary = Enumerable.Range(0, records)
                .Select(_ => Discretionary(subjectRef, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)));
            var withDiscretionary = Score(field.Competition with { Penalties = [.. declared, .. discretionary] }, field);

            withDiscretionary.Scores[subjectRef.ToString()].Score
                .Should().Be(declaredOnly.Scores[subjectRef.ToString()].Score - (records * points));
            foreach (var other in field.Competitors.Where(c => c != subjectRef))
            {
                withDiscretionary.Scores[other.ToString()].Score.Should().Be(declaredOnly.Scores[other.ToString()].Score);
            }
        });
    }

    // ==================================================================== floor

    [Fact]
    public void Discretionary_deduction_is_floored_only_where_the_class_floors_its_total()
    {
        // Where the class states FloorTotalAtZero, no total goes below zero (§6). Where it does not,
        // the negative total stands as scored. Non-negative totals are never changed by the floor.
        var gen = from floor in Gen.Bool
                  from competitors in Gen.Int[1, 3]
                  from rounds in Gen.Int[1, 2]
                  from matrix in Matrix(competitors, rounds)
                  from subject in Gen.Int[0, competitors - 1]
                  from points in Gen.Int[1, 2000]
                  select (floor, matrix, subject, points);

        gen.Sample(t =>
        {
            var (floor, matrix, subject, points) = t;
            var field = BuildField(MakeClass(MakeTask(), floorTotal: floor ? true : null), matrix);
            var subjectRef = field.Competitors[subject];

            var baseline = Score(field.Competition, field);
            var penalised = Score(field.Competition with
            {
                Penalties = [Discretionary(subjectRef, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points))],
            }, field);

            var expected = baseline.Scores[subjectRef.ToString()].Score - points;
            penalised.Scores[subjectRef.ToString()].Score.Should().Be(floor ? Math.Max(0m, expected) : expected);

            if (floor)
            {
                penalised.Scores.Values.Should().OnlyContain(s => s.Score >= 0m, "the class floors its total at zero");
            }

            foreach (var other in field.Competitors.Where(c => c != subjectRef))
            {
                penalised.Scores[other.ToString()].Score.Should().Be(baseline.Scores[other.ToString()].Score);
            }
        });
    }

    // ================================================================= zeroing

    [Fact]
    public void Discretionary_zero_removes_only_its_named_task_round_and_is_not_deducted_again()
    {
        // A discretionary ZeroRound or ZeroTask zeroes its named task-round and nothing else. The
        // competitor's total falls by that round's captured score, once. No normalisation here,
        // so the arithmetic is exact: normalisation, if configured, runs on the zeroed round.
        var effects = Gen.OneOfConst(PenaltyEffect.ZeroRound, PenaltyEffect.ZeroTask);
        var gen = from effect in effects
                  from competitors in Gen.Int[1, 3]
                  from rounds in Gen.Int[2, 3]
                  from matrix in Matrix(competitors, rounds)
                  from subject in Gen.Int[0, competitors - 1]
                  from zeroed in Gen.Int[0, rounds - 1]
                  select (effect, matrix, subject, zeroed);

        gen.Sample(t =>
        {
            var (effect, matrix, subject, zeroed) = t;
            var field = BuildField(MakeClass(MakeTask()), matrix);
            var subjectRef = field.Competitors[subject];
            var zeroedRound = new TaskRoundCoordinate(0, zeroed + 1, 1);

            var baseline = Score(field.Competition, field);
            var penalised = Score(field.Competition with
            {
                Penalties = [Discretionary(subjectRef, new PenaltyEffectSpec(effect), zeroedRound)],
            }, field);

            penalised.Scores[subjectRef.ToString()].Score
                .Should().Be(baseline.Scores[subjectRef.ToString()].Score - matrix[subject][zeroed]);
            foreach (var other in field.Competitors.Where(c => c != subjectRef))
            {
                penalised.Scores[other.ToString()].Score.Should().Be(baseline.Scores[other.ToString()].Score);
            }
        });
    }

    [Fact]
    public void Discretionary_zero_round_is_applied_before_normalisation_so_the_field_renormalises()
    {
        // One round, three pilots, higher-is-better with winner 1000. Zeroing P1's round before
        // normalisation makes P2 (400) the winner, so P2 normalises to 1000 and P3 (300) to 750.
        // Zeroing after normalisation would leave P2 at 800 and P3 at 600.
        var task = MakeTask(new Normalisation { Direction = NormalisationDirection.HigherIsBetter, WinnerScore = 1000 });
        var field = BuildField(MakeClass(task), [[500m], [400m], [300m]]);
        var p1 = field.Competitors[0];
        var p2 = field.Competitors[1];
        var p3 = field.Competitors[2];

        var penalised = Score(field.Competition with
        {
            Penalties = [Discretionary(p1, new PenaltyEffectSpec(PenaltyEffect.ZeroRound), new TaskRoundCoordinate(0, 1, 1))],
        }, field);

        penalised.Scores[p1.ToString()].Score.Should().Be(0m);
        penalised.Scores[p2.ToString()].Score.Should().Be(1000m);
        penalised.Scores[p3.ToString()].Score.Should().Be(750m);
    }

    // ============================================================== disqualification

    [Fact]
    public void Discretionary_disqualify_gives_no_placing_and_leaves_the_score_unchanged()
    {
        // A discretionary Disqualify marks the competitor disqualified and removes their placing,
        // as a declared disqualification does. It makes no arithmetic change; the rest keep their order.
        var gen = from competitors in Gen.Int[2, 5]
                  from ranks in Gen.Int[0, 9].Array[competitors, competitors]
                  from subject in Gen.Int[0, competitors - 1]
                  select (competitors, ranks, subject);

        gen.Sample(t =>
        {
            var (competitors, ranks, subject) = t;
            // Distinct scores: the last digit is the competitor's index, so no two tie.
            var matrix = Enumerable.Range(0, competitors)
                .Select(i => new[] { (decimal)((ranks[i] * 10) + i) })
                .ToArray();
            var field = BuildField(MakeClass(MakeTask()), matrix);
            var subjectRef = field.Competitors[subject];

            var baseline = Score(field.Competition, field);
            var penalised = Score(field.Competition with
            {
                Penalties = [Discretionary(subjectRef, new PenaltyEffectSpec(PenaltyEffect.Disqualify))],
            }, field);

            penalised.Scores[subjectRef.ToString()].Disqualified.Should().BeTrue();
            penalised.Scores[subjectRef.ToString()].Score.Should().Be(baseline.Scores[subjectRef.ToString()].Score);
            penalised.Placings.Should().NotContainKey(subjectRef.ToString(), "a disqualified competitor holds no placing");

            foreach (var other in field.Competitors.Where(c => c != subjectRef))
            {
                var otherScore = baseline.Scores[other.ToString()].Score;
                var placeAmongRest = 1 + field.Competitors.Count(c => c != subjectRef && baseline.Scores[c.ToString()].Score > otherScore);
                penalised.Placings[other.ToString()].Should().Be(placeAmongRest);
            }
        });
    }
}
