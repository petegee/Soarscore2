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
/// The eleven invariants of the ladder flight selection. A ladder walks the
/// flights in capture order against a target that starts at StartTarget and
/// rises by Step only when a flight reaches it; a reaching flight is credited
/// the target (its clamped metric), a miss credits nothing.
/// <para>Generator coverage (asserted in
/// <see cref="Generator_reaches_the_hard_cases"/>): ladders of 1 to 10 rungs
/// with tenths-of-a-unit operands; flight sequences simulated against the
/// ladder so that each flight is, in rough proportion, a near miss, a deep miss
/// (below startTarget), an exact hit or an overshoot; sequences that are empty,
/// that never reach the first rung, that interleave misses between credited
/// flights, and that fill the whole ladder and carry flights beyond it.</para>
/// <para>Invariants 2, 5, 6 and 10 are stated for one uncapped
/// 1-point-per-unit rate term with no flight gate and no rounding, so the task
/// built here is exactly that; invariant 11 adds a flight gate.</para>
/// </summary>
public class LadderFlightSelectionPropertyTests
{
    // ------------------------------------------------------------ generators

    private sealed record LadderCase(decimal Start, decimal Step, int Count, decimal[] Metrics)
    {
        public decimal Rung(int index) => Start + (index * Step);
    }

    private static readonly Gen<decimal> Tenths = Gen.Int[1, 600].Select(i => i / 10m);

    private static readonly Gen<(int Choice, int Delta)> PlanStep =
        from choice in Gen.Int[0, 5]
        from delta in Gen.Int[1, 300]
        select (choice, delta);

    // Each plan step is simulated against the ladder: 0 near miss, 1 deep miss
    // (below the first rung), 2-3 exact hit, 4-5 overshoot.
    private static readonly Gen<LadderCase> CaseGen =
        from start in Tenths
        from step in Gen.Int[1, 300].Select(i => i / 10m)
        from count in Gen.Int[1, 10]
        from length in Gen.Int[0, (count * 2) + 6]
        from plan in PlanStep.Array[length]
        select Simulate(start, step, count, plan);

    private static LadderCase Simulate(decimal start, decimal step, int count, (int Choice, int Delta)[] plan)
    {
        var target = start;
        var metrics = new decimal[plan.Length];
        for (var i = 0; i < plan.Length; i++)
        {
            var (choice, delta) = plan[i];
            var d = delta / 10m;
            switch (choice)
            {
                case 0:
                    metrics[i] = Math.Max(0m, target - d);
                    break;
                case 1:
                    metrics[i] = Math.Max(0m, start - d);
                    break;
                case 2:
                case 3:
                    metrics[i] = target;
                    target += step;
                    break;
                default:
                    metrics[i] = target + d;
                    target += step;
                    break;
            }
        }

        return new LadderCase(start, step, count, metrics);
    }

    // ------------------------------------------------------------- the task

    private static ResolvedTask LadderTask(LadderCase c, bool gated = false) =>
        LadderTask(c.Start, c.Step, c.Count, gated);

    private static ResolvedTask LadderTask(decimal start, decimal step, int count, bool gated = false) => new(
        Code: "L", Name: "Ladder",
        Metrics: [],
        Flights: new LadderFlights { StartTarget = start, Step = step, Count = count },
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: null,
        ValidWhen: null,
        FlightValidWhen: gated
            ? new Comparison
            {
                LeftMetricRef = "landedWithinWindow",
                Op = Comparator.EqualTo,
                RightValue = MeasuredValue.Of(true),
            }
            : null,
        RawScore: null,
        Reflight: null,
        Score: [new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = null, CapScope = CapScope.PerFlight }],
        ScoreNormalised: []);

    // null metric = a flight awaiting capture; sequence numbers are positions.
    private static ImmutableArray<InterpretedFlight> Flights(
        ResolvedTask task, IReadOnlyList<decimal?> metrics, bool[]? landed = null) =>
        [.. metrics.Select((m, i) => m is null ? Pending(i + 1) : FlightInterpreter.Interpret(task, i + 1,
            new Dictionary<string, MeasuredValue>
            {
                ["flightTime"] = MeasuredValue.Of(m.Value),
                ["landedWithinWindow"] = MeasuredValue.Of(landed?[i] ?? true),
                ["flight.sequence"] = MeasuredValue.Of(i + 1),
            }))];

    private static InterpretedFlight Pending(int sequence) => new(
        new FlightResult(
            FlightResultState.Pending,
            new ResolvedMeasurements(new Dictionary<string, MeasuredValue> { ["flight.sequence"] = MeasuredValue.Of(sequence) }),
            new PendingFlightDiagnostic(sequence, "flightTime")),
        0m,
        new Dictionary<int, TermContribution>());

    private static TaskResult Score(ResolvedTask task, params decimal[] metrics) =>
        FlightSelector.SelectAndScore(null, task, Flights(task, [.. metrics.Select(m => (decimal?)m)]));

    private static TaskResult Score(LadderCase c) => Score(LadderTask(c), c.Metrics);

    private static IReadOnlyList<int> Sequences(TaskResult r) =>
        r.Selection is null
            ? []
            : [.. r.Selection.Flights.Select(f => (int)f.Metrics["flight.sequence"].Number!.Value)];

    private static IReadOnlyList<decimal> Rungs(TaskResult r) =>
        r.Selection is null
            ? []
            : [.. r.Selection.Flights.Select(f => f.TermContributions[0].MetricConsumed)];

    private static decimal LadderSum(decimal start, decimal step, int credited) =>
        (credited * start) + (step * credited * (credited - 1) / 2m);

    // ------------------------------------------------- the acceptance numbers

    [Fact]
    public void Sam_34_41_52_58_71_scores_135_with_flights_1_3_5_credited_at_30_45_60()
    {
        var result = Score(LadderTask(30m, 15m, 7), 34m, 41m, 52m, 58m, 71m);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(135m);
        Sequences(result).Should().Equal(1, 3, 5);
        Rungs(result).Should().Equal(30m, 45m, 60m);
        result.Selection!.Flights.Select(f => f.Score).Should().Equal(30m, 45m, 60m);
    }

    [Fact]
    public void Removing_the_two_misses_from_Sams_round_still_scores_135()
    {
        var result = Score(LadderTask(30m, 15m, 7), 34m, 52m, 71m);

        result.RawScore.Should().Be(135m);
        Sequences(result).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Seven_reached_rungs_score_525_and_an_eighth_reached_flight_adds_nothing()
    {
        var task = LadderTask(30m, 15m, 7);

        var seven = Score(task, 30m, 45m, 60m, 75m, 90m, 105m, 120m);
        var eight = Score(task, 30m, 45m, 60m, 75m, 90m, 105m, 120m, 135m);

        seven.RawScore.Should().Be(525m);
        eight.RawScore.Should().Be(525m);
        Sequences(eight).Should().Equal(1, 2, 3, 4, 5, 6, 7);
    }

    // ------------------------------------------------------------ coverage

    [Fact]
    public void Generator_reaches_the_hard_cases()
    {
        int total = 0, empty = 0, neverStart = 0, interleaved = 0, full = 0, beyondFull = 0, overshoot = 0;
        CaseGen.Sample(c =>
        {
            var r = Score(c);
            var seq = Sequences(r);
            total++;
            if (c.Metrics.Length == 0)
                empty++;
            if (c.Metrics.Length > 0 && seq.Count == 0)
                neverStart++;
            if (seq.Count > 1 && seq[^1] - seq[0] + 1 > seq.Count)
                interleaved++;
            if (seq.Count == c.Count)
                full++;
            if (seq.Count == c.Count && c.Metrics.Length > seq[^1])
                beyondFull++;
            if (Rungs(r).Zip(seq).Any(p => c.Metrics[p.Second - 1] > p.First))
                overshoot++;
        }, iter: 400, threads: 1);

        total.Should().BeGreaterThan(0);
        (empty, neverStart, interleaved, full, beyondFull, overshoot)
            .Should().Match<(int, int, int, int, int, int)>(t =>
                t.Item1 > 0 && t.Item2 > 0 && t.Item3 > 0 && t.Item4 > 0 && t.Item5 > 0 && t.Item6 > 0);
    }

    // ============================================================ invariant 1

    [Fact]
    public void P1_credited_rungs_are_exactly_startTarget_then_each_step_in_order_and_at_most_count()
    {
        CaseGen.Sample(c =>
        {
            var r = Score(c);
            var rungs = Rungs(r);

            rungs.Count.Should().BeLessThanOrEqualTo(c.Count);
            rungs.Should().Equal(Enumerable.Range(0, rungs.Count).Select(c.Rung));
        });
    }

    // ============================================================ invariant 2

    [Fact]
    public void P2_score_is_the_sum_of_credited_rungs()
    {
        CaseGen.Sample(c =>
        {
            var r = Score(c);
            var credited = Sequences(r).Count;

            if (c.Metrics.Length == 0)
                return;
            r.State.Should().Be(TaskResultState.Valid);
            r.RawScore.Should().Be(LadderSum(c.Start, c.Step, credited));
        });
    }

    // ============================================================ invariant 3

    [Fact]
    public void P3_a_flight_below_startTarget_inserted_anywhere_changes_nothing()
    {
        (from c in CaseGen
         from position in Gen.Int[0, c.Metrics.Length]
         from belowTenths in Gen.Int[0, (int)(c.Start * 10m) - 1]
         select (c, position, below: belowTenths / 10m))
        .Sample(t =>
        {
            var before = Score(t.c);
            var withInsert = t.c.Metrics.ToList();
            withInsert.Insert(t.position, t.below);

            var after = Score(LadderTask(t.c), [.. withInsert]);

            after.RawScore.Should().Be(before.RawScore);
            Rungs(after).Should().Equal(Rungs(before));
            Sequences(after).Select(s => s - (s > t.position ? 1 : 0))
                .Should().Equal(Sequences(before));
        });
    }

    // ============================================================ invariant 4

    [Fact]
    public void P4_every_credited_flight_is_the_first_after_the_previous_one_to_reach_its_rung()
    {
        CaseGen.Sample(c =>
        {
            var seq = Sequences(Score(c));
            var previous = 0;
            for (var i = 0; i < seq.Count; i++)
            {
                c.Metrics[seq[i] - 1].Should().BeGreaterThanOrEqualTo(c.Rung(i), $"credited flight {seq[i]} reaches rung {i}");
                for (var s = previous + 1; s < seq[i]; s++)
                    c.Metrics[s - 1].Should().BeLessThan(c.Rung(i), $"flight {s} before credit {i} missed rung {i}");
                previous = seq[i];
            }

            if (seq.Count < c.Count)
            {
                for (var s = previous + 1; s <= c.Metrics.Length; s++)
                    c.Metrics[s - 1].Should().BeLessThan(c.Rung(seq.Count), $"trailing flight {s} missed rung {seq.Count}");
            }
        });
    }

    // ============================================================ invariant 5

    [Fact]
    public void P5_raising_a_credited_flight_above_its_rung_leaves_the_score_unchanged()
    {
        (from c in CaseGen
         where c.Metrics.Length > 0
         from pick in Gen.Int[0, 1_000]
         from extraTenths in Gen.Int[1, 5_000]
         select (c, pick, extra: extraTenths / 10m))
        .Sample(t =>
        {
            var before = Score(t.c);
            var seq = Sequences(before);
            if (seq.Count == 0)
                return;

            var which = t.pick % seq.Count;
            var raised = (decimal[])t.c.Metrics.Clone();
            raised[seq[which] - 1] = t.c.Rung(which) + t.extra;

            var after = Score(LadderTask(t.c), raised);

            after.RawScore.Should().Be(before.RawScore);
            Sequences(after).Should().Equal(seq);
            Rungs(after).Should().Equal(Rungs(before));
        });
    }

    // ============================================================ invariant 6

    [Fact]
    public void P6_when_every_flight_reaches_its_slot_rung_the_ladder_equals_exactlyN_in_order()
    {
        (from start in Tenths
         from step in Gen.Int[1, 300].Select(i => i / 10m)
         from count in Gen.Int[1, 10]
         from overs in Gen.Int[0, 500].Array[count]
         from extras in Gen.Int[0, 5_000].Array[0, 3]
         select (start, step, count, overs, extras))
        .Sample(t =>
        {
            var rungs = Enumerable.Range(0, t.count).Select(i => t.start + (i * t.step)).ToArray();
            var metrics = rungs.Select((r, i) => r + (t.overs[i] / 10m))
                .Concat(t.extras.Select(e => e / 10m)).ToArray();

            var ladderTask = LadderTask(t.start, t.step, t.count);
            var exactTask = ladderTask with
            {
                Flights = new ExactlyNInOrder { Count = t.count, TargetValues = [.. rungs] },
            };

            var ladder = Score(ladderTask, metrics);
            var exact = Score(exactTask, metrics);

            ladder.State.Should().Be(exact.State);
            ladder.RawScore.Should().Be(exact.RawScore);
            Sequences(ladder).Should().Equal(Sequences(exact));
            ladder.Selection!.Flights.Select(f => f.Score)
                .Should().Equal(exact.Selection!.Flights.Select(f => f.Score));
        });
    }

    // ============================================================ invariant 7

    [Fact]
    public void P7_flights_after_the_count_th_credit_are_never_selected()
    {
        (from c in CaseGen
         from extra in Gen.Int[0, 20_000].Select(i => i / 10m).Array[1, 4]
         select (c, extra))
        .Sample(t =>
        {
            var baseline = Score(t.c);
            var seq = Sequences(baseline);
            if (seq.Count != t.c.Count)
                return;

            var cutoff = seq[^1];
            var truncated = Score(LadderTask(t.c), [.. t.c.Metrics.Take(cutoff)]);
            var extended = Score(LadderTask(t.c), [.. t.c.Metrics.Concat(t.extra)]);

            foreach (var other in new[] { truncated, extended })
            {
                other.RawScore.Should().Be(baseline.RawScore);
                Sequences(other).Should().Equal(seq);
            }
        });
    }

    // ============================================================ invariant 8

    [Fact]
    public void P8_flying_without_reaching_startTarget_is_a_valid_zero_with_nothing_selected()
    {
        (from start in Tenths
         from step in Gen.Int[1, 300].Select(i => i / 10m)
         from count in Gen.Int[1, 10]
         from belowTenths in Gen.Int[0, (int)(start * 10m) - 1].Array[1, 8]
         from pendingAt in Gen.Int[0, 8]
         select (start, step, count, below: belowTenths.Select(b => b / 10m).ToArray(), pendingAt))
        .Sample(t =>
        {
            var task = LadderTask(t.start, t.step, t.count);
            var plain = Score(task, t.below);
            var mixed = t.below.Select(b => (decimal?)b).ToList();
            mixed.Insert(t.pendingAt % (mixed.Count + 1), null);
            var withPending = FlightSelector.SelectAndScore(null, task, Flights(task, mixed));

            foreach (var r in new[] { plain, withPending })
            {
                r.State.Should().Be(TaskResultState.Valid);
                r.RawScore.Should().Be(0m);
                (r.Selection?.Flights ?? []).Should().BeEmpty();
            }
        });
    }

    [Fact]
    public void P8_no_flights_or_only_pending_flights_stay_no_result()
    {
        (from start in Tenths
         from count in Gen.Int[1, 10]
         from pendings in Gen.Int[0, 5]
         select (start, count, pendings))
        .Sample(t =>
        {
            var task = LadderTask(t.start, 15m, t.count);
            var result = FlightSelector.SelectAndScore(null, task,
                Flights(task, [.. Enumerable.Repeat((decimal?)null, t.pendings)]));

            result.State.Should().Be(TaskResultState.NoResult);
            result.RawScore.Should().Be(0m);
        });
    }

    [Fact]
    public void P8_an_aggregate_penalty_on_a_zero_ladder_round_still_comes_off_the_total()
    {
        (from deduction in Gen.Int[1, 500]
         from belowTenths in Gen.Int[0, 299].Array[1, 5]
         select (deduction, below: belowTenths.Select(b => b / 10m).ToArray()))
        .Sample(t =>
        {
            var (competition, entries, competitors) = BuildLadderCompetition(
                deduction: t.deduction, zeroRoundFlights: t.below, otherFlights: [30m, 45m]);
            competition = competition with
            {
                Penalties = [new Penalty
                {
                    InfractionType = "landing",
                    Scope = PenaltyScope.Competition,
                    CompetitorRef = competitors[0],
                }],
            };

            var result = ScoringService.ScoreCompetition(competition, entries);

            result.IsSuccess.Should().BeTrue();
            result.Value.Scores[competitors[0].ToString()].Score.Should().Be(-t.deduction);
            result.Value.Scores[competitors[1].ToString()].Score.Should().Be(75m);
        });
    }

    // ============================================================ invariant 9

    [Fact]
    public void P9_pending_flights_are_skipped_never_counted_as_misses()
    {
        (from c in CaseGen
         where c.Metrics.Length > 0
         from slots in Gen.Int[0, 1_000].Array[1, 5]
         select (c, slots))
        .Sample(t =>
        {
            var baseline = Score(t.c);

            var mixed = t.c.Metrics.Select(m => (decimal?)m).ToList();
            foreach (var slot in t.slots)
                mixed.Insert(slot % (mixed.Count + 1), null);
            var task = LadderTask(t.c);
            var withPending = FlightSelector.SelectAndScore(null, task, Flights(task, mixed));

            withPending.State.Should().Be(baseline.State);
            withPending.RawScore.Should().Be(baseline.RawScore);
            Rungs(withPending).Should().Equal(Rungs(baseline));

            var completeRank = new Dictionary<int, int>();
            var rank = 0;
            for (var i = 0; i < mixed.Count; i++)
            {
                if (mixed[i] is not null)
                    completeRank[i + 1] = ++rank;
            }

            Sequences(withPending).Select(s => completeRank[s]).Should().Equal(Sequences(baseline));
        });
    }

    // ============================================================ invariant 10

    [Fact]
    public void P10_scaling_startTarget_step_and_every_metric_scales_the_score_and_keeps_the_selection()
    {
        (from c in CaseGen
         from quarter in Gen.Int[1, 40]
         select (c, k: quarter / 4m))
        .Sample(t =>
        {
            var scaled = new LadderCase(t.c.Start * t.k, t.c.Step * t.k, t.c.Count,
                [.. t.c.Metrics.Select(m => m * t.k)]);

            var original = Score(t.c);
            var after = Score(scaled);

            after.State.Should().Be(original.State);
            after.RawScore.Should().Be(original.RawScore * t.k);
            Sequences(after).Should().Equal(Sequences(original));
        });
    }

    // ============================================================ invariant 11

    [Fact]
    public void P11_a_flight_zeroed_by_the_flight_gate_never_moves_the_target_and_is_never_selected()
    {
        (from c in CaseGen
         from landed in Gen.Bool.Array[c.Metrics.Length]
         select (c, landed))
        .Sample(t =>
        {
            var task = LadderTask(t.c, gated: true);
            var gated = FlightSelector.SelectAndScore(null, task,
                Flights(task, [.. t.c.Metrics.Select(m => (decimal?)m)], t.landed));

            var keptIndexes = Enumerable.Range(0, t.c.Metrics.Length).Where(i => t.landed[i]).ToArray();
            var twin = FlightSelector.SelectAndScore(null, task,
                Flights(task, [.. keptIndexes.Select(i => (decimal?)t.c.Metrics[i])]));

            if (t.c.Metrics.Length > 0 && keptIndexes.Length == 0)
            {
                gated.State.Should().Be(TaskResultState.Valid);
                gated.RawScore.Should().Be(0m);
            }

            Sequences(gated).Should().OnlyContain(s => t.landed[s - 1]);
            gated.RawScore.Should().Be(keptIndexes.Length == 0 ? 0m : twin.RawScore);
            Rungs(gated).Should().Equal(Rungs(twin));
            Sequences(gated).Select(s => keptIndexes.ToList().IndexOf(s - 1) + 1)
                .Should().Equal(Sequences(twin));
        });
    }

    // ----------------------------------------------- invariant 8 penalty fixture

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number }];

    private static (Competition Competition, Dictionary<EntryId, Entry> Entries, List<CompetitorId> Competitors)
        BuildLadderCompetition(int deduction, decimal[] zeroRoundFlights, decimal[] otherFlights)
    {
        var now = new DateTimeOffset(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);
        var task = new TaskDefinition
        {
            Code = "L",
            Name = "Ladder",
            Metrics = MetricDefs,
            Flights = new LadderFlights { StartTarget = 30m, Step = 15m, Count = 7 },
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
        };
        var definition = new ClassDefinition
        {
            Name = "Synthetic ladder",
            Version = "1.0",
            Reflight = new ReflightRule
            {
                EntitledScores = ReflightSelection.Replacement,
                OthersScore = ReflightSelection.BetterOf,
            },
            Penalties =
            [
                new PenaltyDefinition
                {
                    InfractionType = "landing",
                    Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, deduction)],
                },
            ],
            Phases =
            [
                new PhaseDefinition
                {
                    Ordinal = 1,
                    Type = PhaseType.Preliminary,
                    Validity = new ValidityRule { MinRounds = 1 },
                    Tasks = [task],
                },
            ],
        };
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Ladder", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15), "1.0.0",
            new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-synthetic-ladder",
                SourceVersion = definition.Version,
                AdoptedAt = now,
            },
            now));

        var competitors = new List<CompetitorId>();
        for (var i = 0; i < 2; i++)
        {
            var id = CompetitorId.New();
            competition = competition.Apply(competition.RegisterCompetitor(id, PersonId.New(), now).Value);
            competitors.Add(id);
        }

        competition = competition.Apply(competition.DrawPhase(1, [], now).Value);
        competition = competition.Apply(new DrawAccepted(0, now));

        var entries = new Dictionary<EntryId, Entry>();
        foreach (var round in competition.Phases[0].Rounds)
        {
            var taskRound = round.TaskRounds[0];
            foreach (var group in taskRound.Groups)
            {
                foreach (var competitorRef in group.CompetitorRefs)
                {
                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, competitorRef, ReflightRole.Original, now);
                    var entry = Entry.Create(opened.Value);
                    var flights = competitorRef == competitors[0] ? zeroRoundFlights : otherFlights;
                    for (var f = 0; f < flights.Length; f++)
                    {
                        entry = entry.Apply(new FlightOpened(f + 1, now));
                        entry = entry.Apply(entry.CaptureMeasurement(
                            f + 1, "flightTime", MeasuredValue.Of(flights[f]), now, MetricDefs).Value);
                    }

                    entries[entry.Id] = entry;
                }
            }
        }

        return (competition, entries, competitors);
    }
}
