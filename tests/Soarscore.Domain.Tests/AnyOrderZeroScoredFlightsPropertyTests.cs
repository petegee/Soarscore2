// The any-order target pairing rule as property tests (failing first): in a
// BestNFlights task with TargetAssignment.AnyOrder and Count equal to
// TargetValues.Length — the shape every class uses — a selected flight whose
// interpreted score is exactly 0 takes no target, the remaining selected
// flights take the largest targets in rank order (LINQ OrderByDescending is
// stable, so ties keep capture order), the smallest targets are left
// unfilled, and a zeroed flight still consumes its selection slot.
//
// Scope: the invariants hold only for this AnyOrder shape. The in-order and
// ladder shapes keep their own pairing — pinned unchanged by their own
// property below.
//
// All tests go through the real pipeline — FlightInterpreter.Interpret →
// FlightSelector.SelectAndScore, no mocks between stages — and assert on the
// resulting flight scores, never on target assignments.
//
// Zeroing arms the generators produce:
//   gate zero  — landedOnField=false, the F5K 5.5.10.12 flight-penalty b
//                zero: interpreted 0 with no term contributions;
//   exact zero — a compliant 0 s flight whose terms net exactly 0;
//   negative   — a 1–9 s flight with the −10 pilot-area deduction
//                (F5K 5.5.10.6 h): below zero, NOT zero-scored, keeps its
//                target;
//   bonus      — a 0 s flight 21–30 m below the 60 m reference launch
//                height: +10.5 … +15 of launch bonus, −10 when it lands
//                outside the pilot area, so 0.5 … 15 — NOT zero-scored,
//                keeps its target.
//
// CsCheck 4.9.1 has no Classify: Generator_reaches_the_hard_cases counts the
// branches the main generator reaches and asserts each one.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;
using Predicate = Soarscore.SeedData.Predicate;
using ScoreTerm = Soarscore.SeedData.ScoreTerm;

namespace Soarscore.Domain.Tests;

public class AnyOrderZeroScoredFlightsPropertyTests
{
    private const int BestNCount = 4;

    // F5K Task A's targets, written descending: rank 0 takes 240 (5.5.10.2).
    private static readonly ImmutableArray<decimal> FiveKTargetsDesc = [240m, 180m, 120m, 60m];

    // ------------------------------------------------------------- invariants

    /// <summary>
    /// A zero-scored flight takes no target: every selected flight scoring
    /// exactly 0 stays at 0, and each remaining selected flight, in rank
    /// order, pairs with the next-largest target — a smaller target is left
    /// unfilled. The generator arms are the gate zero, the exact 0 and clean
    /// flights, over 2–6 flights with random times that include ties and
    /// exact-target values.
    /// </summary>
    [Fact]
    public void P_a_zero_scored_flight_takes_no_target_and_the_others_pair_with_the_largest_targets()
    {
        var task = ResolveF5KTaskA();

        AnyOrderConfigGen.Sample(c => AssertPairing(task, c));
    }

    /// <summary>
    /// The zeroed flight still consumes its selection slot: the selected
    /// count is min(count, flights available) whatever the zero pattern, the
    /// selected flights are exactly the rank order's top min(count, n) and no
    /// further flight is promoted into the selection.
    /// </summary>
    [Fact]
    public void P_the_zeroed_flight_still_consumes_its_selection_slot_and_nothing_is_promoted()
    {
        var task = ResolveF5KTaskA();

        AnyOrderConfigGen.Sample(c =>
        {
            var result = FlightSelector.SelectAndScore(null, task, FiveKFlights(task, c));
            var model = PairingModel(c);

            result.State.Should().Be(TaskResultState.Valid, Describe(c));
            result.Selection.Should().NotBeNull();
            result.Selection!.Flights.Should().HaveCount(Math.Min(BestNCount, c.Length), Describe(c));
            Sequences(result).Should().Equal(model.SelectedRanks.Select(i => i + 1), Describe(c));
        });
    }

    /// <summary>
    /// A gate-zeroed flight adds nothing and subtracts nothing: the raw score
    /// of a selection holding one equals the raw score of the same selection
    /// without it, under the same per-task caps. Scoped to 2–4 flights so the
    /// twin scores exactly the same selection minus the removed flight.
    /// </summary>
    [Fact]
    public void P_a_gate_zeroed_flight_adds_nothing_and_subtracts_nothing_from_the_raw_score()
    {
        var task = ResolveF5KTaskA();

        GateZeroConfigGen.Sample(c =>
        {
            var gateAt = c.Arms.Index().First(a => a.Item == 1).Index;
            var withFlights = FiveKFlights(task, c);
            var withZero = FlightSelector.SelectAndScore(null, task, withFlights);
            var without = FlightSelector.SelectAndScore(null, task,
                [.. withFlights.Where(f => (int)f.Metrics["flight.sequence"].Number!.Value != gateAt + 1)]);

            without.State.Should().Be(withZero.State, Describe(c));
            Sequences(without).Should().Equal(Sequences(withZero).Where(s => s != gateAt + 1), Describe(c));
            without.RawScore.Should().Be(withZero.RawScore, Describe(c));
        });
    }

    /// <summary>
    /// The zeroed flight does not demote the others: no selected flight takes
    /// a smaller target than it would with the zeroed flight absent — its
    /// per-flight score is the same in both scorings. Same 2–4-flight scope
    /// as the raw twin above.
    /// </summary>
    [Fact]
    public void P_the_zeroed_flight_does_not_demote_the_other_selected_flights()
    {
        var task = ResolveF5KTaskA();

        // Times above the smallest target: a demotion to the 60 s target is
        // then always visible in the score, so the property cannot pass by
        // landing only on invisible demotions.
        (from n in Gen.Int[2, 4]
         from times in Gen.Int[61, 239].Array[n]
         from arms in Gen.Int[0, 2].Array[n]
         from gateAt in Gen.Int[0, n - 1]
         select new Config([.. times], [.. arms.Select((a, i) => i == gateAt ? 1 : a)]))
        .Sample(c =>
        {
            var gateAt = c.Arms.Index().First(a => a.Item == 1).Index;
            var withFlights = FiveKFlights(task, c);
            var withZero = FlightSelector.SelectAndScore(null, task, withFlights);
            var without = FlightSelector.SelectAndScore(null, task,
                [.. withFlights.Where(f => (int)f.Metrics["flight.sequence"].Number!.Value != gateAt + 1)]);

            foreach (var sequence in Sequences(withZero).Where(s => s != gateAt + 1))
            {
                ScoreOf(withZero, sequence).Should().Be(
                    ScoreOf(without, sequence),
                    $"{Describe(c)}: flight {sequence} with the zeroed flight present vs absent");
            }
        });
    }

    /// <summary>
    /// No zero, no change: with no selected flight scoring 0, the pairing is
    /// exactly the rank pairing — best flight to the largest target. Runs
    /// green before and after the rule: it is the regression pin.
    /// </summary>
    [Fact]
    public void P_no_zero_no_change_best_flight_to_largest_target()
    {
        var task = ResolveF5KTaskA();

        (from n in Gen.Int[2, 6]
         from times in Gen.Int[1, 239].Array[n]
         select new Config([.. times], [.. Enumerable.Repeat(0, n)]))
        .Sample(c => AssertPairing(task, c));
    }

    /// <summary>
    /// In-order and ladder shapes are unchanged by a zeroed flight: in
    /// ExactlyNInOrder the zeroed flight still takes its position's target
    /// (its slot, clamped to 0) and the other positions keep theirs; in
    /// LadderFlights a zeroed flight is a miss — the target moves only when a
    /// flight reaches it, and the zeroed flight is never selected.
    /// </summary>
    [Fact]
    public void P_in_order_and_ladder_shapes_are_unaffected_by_zeroed_flights()
    {
        (from shape in Gen.Int[0, 1]
         from n in Gen.Int[2, 5]
         from times in Gen.Int[1, 200].Array[n]
         from gates in Gen.Bool.Array[n]
         select (shape, times, gates))
        .Sample(t =>
        {
            if (t.shape == 0)
            {
                AssertExactlyNInOrderUnchanged(t.times, t.gates);
            }
            else
            {
                AssertLadderUnchanged(t.times, t.gates);
            }
        }, threads: 1);
    }

    /// <summary>
    /// A fully zeroed task is a valid zero: a cell whose every selected
    /// flight is zeroed by the flight gate is Valid with raw 0 and every
    /// selected flight at 0.
    /// </summary>
    [Fact]
    public void P_a_fully_zeroed_task_is_a_valid_zero()
    {
        var task = ResolveF5KTaskA();

        (from n in Gen.Int[2, 4]
         from times in Gen.Int[1, 239].Array[n]
         select new Config([.. times], [.. Enumerable.Repeat(1, n)]))
        .Sample(c =>
        {
            var result = FlightSelector.SelectAndScore(null, task, FiveKFlights(task, c));

            result.State.Should().Be(TaskResultState.Valid, Describe(c));
            result.RawScore.Should().Be(0m, Describe(c));
            result.Selection.Should().NotBeNull();
            result.Selection!.Flights.Should().HaveCount(c.Length, Describe(c));
            result.Selection!.Flights.Should().OnlyContain(f => f.Score == 0m, Describe(c));
        });
    }

    /// <summary>
    /// Ties keep capture order: two flights tied on the ranking metric pair
    /// in flight-sequence order — the earlier sequence takes the larger
    /// target. The tied time is drawn above 180 s so consecutive targets
    /// clamp differently and a tie-break inversion is visible in the scores.
    /// </summary>
    [Fact]
    public void P_ties_keep_capture_order()
    {
        var task = ResolveF5KTaskA();

        (from n in Gen.Int[3, 4]
         from tieTime in Gen.Int[181, 239]
         from others in Gen.Int[0, 239].Array[n - 2]
         from arms in Gen.Int[0, 2].Array[n]
         let times = new[] { tieTime, tieTime }.Concat(others).ToArray()
         select new Config([.. times], [.. arms]))
        .Sample(c => AssertPairing(task, c));
    }

    /// <summary>
    /// A negative pre-target score is not zeroed and keeps its target: a
    /// 1–9 s flight with the −10 pilot-area deduction nets below zero, takes
    /// the target its rank dictates, and the flights around it pair exactly
    /// as the rank model says — a rule over-extended to score ≤ 0 would move
    /// them up and fail here.
    /// </summary>
    [Fact]
    public void P_a_negative_pre_target_score_is_not_zeroed_and_keeps_its_target()
    {
        var task = ResolveF5KTaskA();

        (from n in Gen.Int[2, 4]
         from negAt in Gen.Int[0, n - 1]
         from shortTime in Gen.Int[1, 9].Array[1]
         from cleanTimes in Gen.Int[60, 239].Array[n - 1]
         let times = (int[])[.. cleanTimes.Take(negAt), shortTime[0], .. cleanTimes.Skip(negAt)]
         select (times, negAt))
        .Sample(t =>
        {
            var flights = Enumerable.Range(1, t.times.Length)
                .Select(i => InterpretFiveK(task, i, t.times[i - 1], inPilotArea: i != t.negAt + 1))
                .ToImmutableArray();
            var result = FlightSelector.SelectAndScore(null, task, flights);
            var model = RankOrder(t.times.Length, t.times.Select(i => (decimal)i))
                .Take(Math.Min(BestNCount, t.times.Length));

            // Keyed by flight index; AssertScores maps index → sequence.
            var expected = new Dictionary<int, decimal>();
            var nextTarget = 0;
            foreach (var i in model)
            {
                var target = FiveKTargetsDesc[nextTarget++];
                expected[i] = i == t.negAt
                    ? t.times[i] - 10m
                    : Math.Min(t.times[i], target);
            }

            result.State.Should().Be(TaskResultState.Valid);
            result.Selection!.Flights.Should().HaveCount(t.times.Length);
            AssertScores(result, expected);
            result.RawScore.Should().Be(expected.Values.Sum());
        });
    }

    /// <summary>
    /// A 0 s flight whose bonus outweighs its penalty is not zero-scored and
    /// keeps its target: on a task whose launch term credits 0.5 points per
    /// metre below the 60 m reference with no minimum flight time, a
    /// compliant 0 s flight nets 0.5 … 15 — never 0 — so it takes the target
    /// its rank dictates while the gate-zeroed flights around it take none.
    /// A mutation that zeroes it, or skips it by flight time, moves the raw
    /// score.
    /// </summary>
    [Fact]
    public void P_a_zero_second_flight_whose_bonus_outweighs_its_penalty_is_not_zero_scored()
    {
        (from n in Gen.Int[2, 4]
         from bonusAt in Gen.Int[0, n - 1]
         from below in Gen.Int[21, 30]
         from inPilotArea in Gen.Bool
         from cleanTimes in Gen.Int[60, 239].Array[n - 1]
         from otherGates in Gen.Bool.Array[n - 1]
         select (n, bonusAt, below, inPilotArea, cleanTimes, otherGates))
        .Sample(t =>
        {
            var times = new List<decimal>();
            var gates = new List<bool>();
            var bonuses = new List<(decimal Below, bool InPilotArea)?>();
            foreach (var i in Enumerable.Range(0, t.n))
            {
                if (i == t.bonusAt)
                {
                    times.Add(0m);
                    gates.Add(true);
                    bonuses.Add((t.below, t.inPilotArea));
                }
                else
                {
                    var index = i < t.bonusAt ? i : i - 1;
                    times.Add(t.cleanTimes[index]);
                    gates.Add(t.otherGates[index]);
                    bonuses.Add(null);
                }
            }

            var flights = new List<InterpretedFlight>();
            foreach (var i in Enumerable.Range(0, t.n))
            {
                var bonus = bonuses[i];
                flights.Add(InterpretBonusTask(BonusTask, i + 1, times[i],
                    onField: bonus is not null || !gates[i],
                    altitude: bonus is null ? 60m : 60m - bonus.Value.Below,
                    inPilotArea: bonus?.InPilotArea ?? true));
            }

            var result = FlightSelector.SelectAndScore(null, BonusTask, [.. flights]);
            var rank = RankOrder(t.n, times);

            // Keyed by flight index; AssertScores maps index → sequence.
            var expected = new Dictionary<int, decimal>();
            var nextTarget = 0;
            foreach (var i in rank)
            {
                if (gates[i] && bonuses[i] is null)
                {
                    expected[i] = 0m;
                    continue;
                }

                var target = FiveKTargetsDesc[nextTarget++];
                if (bonuses[i] is not { } bonus)
                {
                    expected[i] = Math.Min(times[i], target);
                    continue;
                }

                expected[i] = 0.5m * bonus.Below - (bonus.InPilotArea ? 0m : 10m);
            }

            result.State.Should().Be(TaskResultState.Valid);
            AssertScores(result, expected);
            result.RawScore.Should().Be(expected.Values.Sum());
        });
    }

    // ------------------------------------------------------------- coverage

    /// <summary>
    /// The main generator's coverage, asserted: gate-zeroed and exact-0
    /// flights selected, a zeroed flight ranking above a scoring one, a
    /// fully zeroed selection, ties among the selected times, times exactly
    /// at and above their targets, the smallest target left unfilled, and
    /// the selection trimmed by BestN.
    /// </summary>
    [Fact]
    public void Generator_reaches_the_hard_cases()
    {
        var coverage = new Coverage();

        AnyOrderConfigGen.Sample(c =>
        {
            var model = PairingModel(c);
            var selectedRanks = model.SelectedRanks;

            if (selectedRanks.Any(c.GateZero))
                coverage.Hit("gateZeroSelected");
            if (selectedRanks.Any(i => c.Arms[i] == 2))
                coverage.Hit("exactZeroSelected");
            if (selectedRanks.Any(c.ScoresZero) && selectedRanks.Any(i => !c.ScoresZero(i)))
            {
                var firstZero = selectedRanks.Index().First(p => c.ScoresZero(p.Item)).Index;
                if (selectedRanks.Index().Any(p => p.Index > firstZero && !c.ScoresZero(p.Item)))
                    coverage.Hit("zeroAboveScoringFlight");
            }
            if (selectedRanks.All(c.ScoresZero))
                coverage.Hit("allFlightsZero");
            if (selectedRanks.Select(c.Time).Distinct().Count() < selectedRanks.Length)
                coverage.Hit("tieInSelectedTimes");
            var assigned = model.Scores.Where(p => p.Value > 0m)
                .Select(p => (Rank: p.Key, Target: model.Targets[p.Key]))
                .Where(p => c.Time(p.Rank) == p.Target)
                .ToList();
            if (assigned.Count > 0)
                coverage.Hit("timeExactlyAtTarget");
            if (model.Scores.Any(p => p.Value > 0m && c.Time(p.Key) > model.Targets[p.Key]))
                coverage.Hit("timeAboveTargetClamped");
            if (selectedRanks.Count(i => !c.ScoresZero(i)) < BestNCount)
                coverage.Hit("smallestTargetUnfilled");
            if (c.Length > BestNCount)
                coverage.Hit("selectionTrimmed");
        }, iter: 500, threads: 1);

        coverage.RequireReached(
            "gateZeroSelected", "exactZeroSelected", "zeroAboveScoringFlight", "allFlightsZero",
            "tieInSelectedTimes", "timeExactlyAtTarget", "timeAboveTargetClamped",
            "smallestTargetUnfilled", "selectionTrimmed");
    }

    // ------------------------------------------------- exact-value examples

    /// <summary>
    /// F5K Task A through the scorer's pipeline (F5K 5.5.10.2 targets
    /// 60/120/180/240 s in any order; 5.5.10.12 flight penalty b zeroes "that
    /// flight only"): flights 250, 200 (landed outside the field), 170 and
    /// 110 s, each launched at the 60 m reference height. The zeroed 200 s
    /// flight takes no target; the 250, 170 and 110 s flights take the 240,
    /// 180 and 120 s targets — 240 + 170 + 110 = 520, the 60 s target
    /// unfilled.
    /// </summary>
    [Fact]
    public void F5K_TaskA_off_field_flight_takes_no_target_and_the_rest_move_up_to_520()
    {
        var task = ResolveF5KTaskA();

        var flights = new List<InterpretedFlight>
        {
            InterpretFiveK(task, 1, 250m),
            InterpretFiveK(task, 2, 200m, onField: false),
            InterpretFiveK(task, 3, 170m),
            InterpretFiveK(task, 4, 110m),
        };

        var result = FlightSelector.SelectAndScore(null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        ScoreOf(result, 1).Should().Be(240m);
        ScoreOf(result, 2).Should().Be(0m);
        ScoreOf(result, 3).Should().Be(170m);
        ScoreOf(result, 4).Should().Be(110m);
        result.RawScore.Should().Be(520m);
    }

    /// <summary>
    /// NZ Class Q Task D through the scorer's pipeline (NZ.7.8(l)(iv): a
    /// flight landed outside the Launch and Landing Area scores zero;
    /// NZ.7.8(ll)(iv): three flights of 3, 3 and 4 minutes in any order):
    /// flights 250 (landed outside), 230 and 200 s at the 60 m reference
    /// height. The zeroed flight takes no target; the 230 and 200 s flights
    /// take the 240 and 180 s targets — 230 + 180 = 410, one 180 s target
    /// unfilled.
    /// </summary>
    [Fact]
    public void NZ_ClassQ_TaskD_flight_landed_outside_the_LLA_takes_no_target_raw_410()
    {
        var task = ResolveNzQTaskD();

        var flights = new List<InterpretedFlight>
        {
            InterpretNzQ(task, 1, 250m, insideLandingArea: false),
            InterpretNzQ(task, 2, 230m),
            InterpretNzQ(task, 3, 200m),
        };

        var result = FlightSelector.SelectAndScore(null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        ScoreOf(result, 1).Should().Be(0m);
        ScoreOf(result, 2).Should().Be(230m);
        ScoreOf(result, 3).Should().Be(180m);
        result.RawScore.Should().Be(410m);
    }

    /// <summary>
    /// F3K Task H through the scorer's pipeline (F3K.11.8 assigns the
    /// 60/120/180/240 s targets to the four scoring flights; F3K.9.3 zeroes a
    /// flight that lands after the 30 s window): flights 240, 200 (late
    /// landing), 180 and 120 s. The zeroed 200 s flight takes no target; the
    /// 240, 180 and 120 s flights take the 240, 180 and 120 s targets — 540,
    /// the 60 s target unfilled.
    /// </summary>
    [Fact]
    public void F3K_TaskH_late_landing_flight_takes_no_target_raw_540()
    {
        var task = ResolveSeedTask(SeedF3K.Definition, "H", new Dictionary<string, MeasuredValue>());

        var flights = new List<InterpretedFlight>
        {
            InterpretF3K(task, 1, 240m),
            InterpretF3K(task, 2, 200m, withinWindow: false),
            InterpretF3K(task, 3, 180m),
            InterpretF3K(task, 4, 120m),
        };

        var result = FlightSelector.SelectAndScore(null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        ScoreOf(result, 1).Should().Be(240m);
        ScoreOf(result, 2).Should().Be(0m);
        ScoreOf(result, 3).Should().Be(180m);
        ScoreOf(result, 4).Should().Be(120m);
        result.RawScore.Should().Be(540m);
    }

    /// <summary>
    /// F3K.11.8's zero-free worked example still scores 569: flights 63, 239,
    /// 182 and 90 s against the 60, 120, 180 and 240 s targets — 60 + 239 +
    /// 180 + 90 = 569. No flight scores zero, so the pairing is exactly the
    /// rank pairing.
    /// </summary>
    [Fact]
    public void F3K_11_8_worked_example_without_zeroes_still_scores_569()
    {
        var task = ResolveSeedTask(SeedF3K.Definition, "H", new Dictionary<string, MeasuredValue>());

        var flights = new List<InterpretedFlight>
        {
            InterpretF3K(task, 1, 63m),
            InterpretF3K(task, 2, 239m),
            InterpretF3K(task, 3, 182m),
            InterpretF3K(task, 4, 90m),
        };

        var result = FlightSelector.SelectAndScore(null, task, [.. flights]);

        result.State.Should().Be(TaskResultState.Valid);
        ScoreOf(result, 1).Should().Be(60m);
        ScoreOf(result, 2).Should().Be(239m);
        ScoreOf(result, 3).Should().Be(180m);
        ScoreOf(result, 4).Should().Be(90m);
        result.RawScore.Should().Be(569m);
    }

    // ------------------------------------------------------------- helpers

    /// <summary>CsCheck 4.9.1 has no Classify: a per-run branch counter, Hit()
    /// during Sample and RequireReached() after it, both records the
    /// generator's coverage and asserts every branch was reached.</summary>
    private sealed class Coverage
    {
        // Sample runs its iterations in parallel: a plain HashSet corrupts
        // under concurrent Add, so the labels go in a thread-safe store.
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> labels = new();

        public void Hit(string label) => this.labels.TryAdd(label, 0);

        public void RequireReached(params string[] expected) =>
            expected.Where(label => !this.labels.ContainsKey(label)).Should().BeEmpty(
                "branches [{0}] were never reached; hit: [{1}]",
                string.Join(", ", expected), string.Join(", ", this.labels.Keys));
    }

    /// <summary>The generated card: a flight time and a zeroing arm per
    /// launch. Arm 0 is clean, 1 the flight-gate zero, 2 the exact 0 (its
    /// time is forced to 0 s).</summary>
    private sealed record Config(int[] Times, int[] Arms)
    {
        public int Length => Times.Length;

        public decimal Time(int i) => Arms[i] == 2 ? 0m : Times[i];

        public bool GateZero(int i) => Arms[i] == 1;

        public bool ScoresZero(int i) => Arms[i] == 1 || Time(i) == 0m;
    }

    // Every third-or-so draw an exact target value (60, 120, 180).
    private static readonly Gen<int> FlightTimeGen =
        from pick in Gen.Int[0, 3]
        from raw in Gen.Int[0, 239]
        select pick switch { 0 => 60, 1 => 120, 2 => 180, _ => raw };

    // 2–6 flights; times 0–239 s so every selected flight clamps at or below
    // the 599 s per-task cap — the F5K Task A shape the invariants scope to.
    private static readonly Gen<Config> AnyOrderConfigGen =
        from n in Gen.Int[2, 6]
        from times in FlightTimeGen.Array[n]
        from arms in Gen.Int[0, 2].Array[n]
        select new Config([.. times], [.. arms]);

    // 2–4 flights with a forced gate-zeroed launch, so the twin scorings
    // below compare exactly the same selection minus one flight.
    private static readonly Gen<Config> GateZeroConfigGen =
        from n in Gen.Int[2, 4]
        from times in FlightTimeGen.Array[n]
        from arms in Gen.Int[0, 2].Array[n]
        from gateAt in Gen.Int[0, n - 1]
        select new Config([.. times], [.. arms.Select((a, i) => i == gateAt ? 1 : a)]);

    /// <summary>
    /// The rule as a model: rank the flights by flightTime (ties keep capture
    /// order — OrderByDescending is stable), select the top
    /// min(count, available), walk the ranks and hand the next-largest target
    /// to each flight that does not score exactly 0. A zero-scored flight
    /// takes none.
    /// </summary>
    private static (ImmutableArray<int> SelectedRanks, Dictionary<int, decimal> Scores, Dictionary<int, decimal> Targets, decimal Raw)
        PairingModel(Config c)
    {
        var selected = RankOrder(c.Length, Enumerable.Range(0, c.Length).Select(c.Time))
            .Take(Math.Min(BestNCount, c.Length))
            .ToImmutableArray();

        var scores = new Dictionary<int, decimal>();
        var targets = new Dictionary<int, decimal>();
        var nextTarget = 0;
        var raw = 0m;
        foreach (var i in selected)
        {
            if (c.ScoresZero(i))
            {
                scores[i] = 0m;
                continue;
            }

            var target = FiveKTargetsDesc[nextTarget++];
            scores[i] = Math.Min(c.Time(i), target);
            targets[i] = target;
            raw += scores[i];
        }

        return (selected, scores, targets, raw);
    }

    /// <summary>Rank order by the model's sort key: value descending, capture
    /// order kept for ties (LINQ OrderByDescending is stable).</summary>
    private static IReadOnlyList<int> RankOrder(int length, IEnumerable<decimal> keys)
    {
        var materialised = keys.ToImmutableArray();
        return [.. Enumerable.Range(0, length).OrderByDescending(i => materialised[i])];
    }

    private static void AssertPairing(ResolvedTask task, Config c)
    {
        var result = FlightSelector.SelectAndScore(null, task, FiveKFlights(task, c));
        var model = PairingModel(c);

        result.State.Should().Be(TaskResultState.Valid, Describe(c));
        result.Selection!.Flights.Should().HaveCount(Math.Min(BestNCount, c.Length), Describe(c));
        AssertScores(result, model.Scores);
        result.RawScore.Should().Be(model.Raw, Describe(c));
    }

    private static void AssertScores(TaskResult result, IReadOnlyDictionary<int, decimal> expected)
    {
        foreach (var (sequence, score) in expected.Select(p => (p.Key + 1, p.Value)))
            ScoreOf(result, sequence).Should().Be(score, $"flight {sequence}'s score");
    }

    private static void AssertExactlyNInOrderUnchanged(int[] times, bool[] gates)
    {
        // The in-order shape pairs launch k with the k-th target whatever the
        // zero pattern: the zeroed flight keeps its position's target
        // (clamped to 0) and the other positions keep theirs.
        var task = ResolveSeedTask(SeedF3K.Definition, "K", new Dictionary<string, MeasuredValue>()) with
        {
            Flights = new ExactlyNInOrder
            {
                Count = times.Length,
                TargetValues = [.. Enumerable.Range(0, times.Length).Select(i => 60m + (30m * i))],
            },
        };

        var flights = Enumerable.Range(1, times.Length)
            .Select(i => InterpretF3K(task, i, times[i - 1], withinWindow: !gates[i - 1]))
            .ToImmutableArray();
        var result = FlightSelector.SelectAndScore(null, task, flights);

        // Keyed by flight index; AssertScores maps index → sequence.
        var expected = Enumerable.Range(0, times.Length).ToDictionary(
            i => i,
            i => gates[i] ? 0m : Math.Min(times[i], 60m + (30m * i)));

        result.State.Should().Be(TaskResultState.Valid);
        Sequences(result).Should().Equal(Enumerable.Range(1, times.Length));
        AssertScores(result, expected);
        result.RawScore.Should().Be(expected.Values.Sum());
    }

    private static void AssertLadderUnchanged(int[] times, bool[] gates)
    {
        // The ladder walks the flights in order against a target that rises
        // only when a flight reaches it; a zeroed flight is a miss — never
        // selected, target unmoved.
        var task = new ResolvedTask(
            Code: "L",
            Name: "Ladder",
            Metrics: [],
            Flights: new LadderFlights { StartTarget = 30m, Step = 15m, Count = 7 },
            Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
            Group: null,
            Normalise: null,
            ValidWhen: null,
            FlightValidWhen: new Comparison
            {
                LeftMetricRef = "landedWithinWindow",
                Op = Comparator.EqualTo,
                RightValue = MeasuredValue.Of(true),
            },
            RawScore: null,
            Reflight: null,
            Score: [new RateTerm { MetricRef = "flightTime", Rate = 1, Cap = null, CapScope = CapScope.PerFlight }],
            ScoreNormalised: []);

        var flights = Enumerable.Range(1, times.Length)
            .Select(i => InterpretF3K(task, i, times[i - 1], withinWindow: !gates[i - 1]))
            .ToImmutableArray();
        var result = FlightSelector.SelectAndScore(null, task, flights);

        var target = 30m;
        var raw = 0m;
        var credited = new List<int>();
        foreach (var i in Enumerable.Range(0, times.Length))
        {
            if (gates[i] || times[i] < target)
                continue;
            credited.Add(i + 1);
            raw += target;
            target += 15m;
        }

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(raw);
        Sequences(result).Should().Equal(credited);
    }

    private static IReadOnlyList<int> Sequences(TaskResult result) =>
        result.Selection is null
            ? []
            : [.. result.Selection.Flights.Select(f => (int)f.Metrics["flight.sequence"].Number!.Value)];

    private static decimal ScoreOf(TaskResult result, int sequence) =>
        result.Selection!.Flights.Single(f =>
            (int)f.Metrics["flight.sequence"].Number!.Value == sequence).Score;

    private static string Describe(Config c) =>
        $"times=[{string.Join(", ", c.Times)}], arms=[{string.Join(", ", c.Arms)}]";

    /// <summary>A F5K Task A-shaped task with an unconditional launch bonus
    /// of 0.5 points per metre below the 60 m reference and the −10
    /// pilot-area penalty, so a compliant 0 s flight nets above 0.</summary>
    private static readonly ResolvedTask BonusTask = new(
        Code: "B",
        Name: "Bonus synthetic",
        Metrics:
        [
            Metric.Number("flightTime", "s", RoundingMode.Truncate, 1, duration: true),
            Metric.Number("launchAltitude", "m", RoundingMode.Truncate, 1),
            Metric.Flag("landedOnField", whenNotRecorded: true),
            Metric.Flag("landedInPilotArea", whenNotRecorded: true),
        ],
        Flights: new BestNFlights
        {
            Count = BestNCount,
            RankByMetric = "flightTime",
            Targets = TargetAssignment.AnyOrder,
            TargetValues = [60, 120, 180, 240],
        },
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: null,
        ValidWhen: null,
        FlightValidWhen: Predicate.Is("landedOnField", true),
        RawScore: null,
        Reflight: null,
        Score:
        [
            ScoreTerm.Rate("flightTime", 1),
            ScoreTerm.Piecewise("launchAltitude", [new Band(null, 0, -0.5m)], 60),
            ScoreTerm.When(Predicate.Is("landedInPilotArea", false), ScoreTerm.Constant(-10)),
        ],
        ScoreNormalised: []);

    private static ImmutableArray<InterpretedFlight> FiveKFlights(ResolvedTask task, Config c) =>
        [.. Enumerable.Range(1, c.Length).Select(i =>
            InterpretFiveK(task, i, c.Time(i - 1), onField: !c.GateZero(i - 1)))];

    private static InterpretedFlight InterpretFiveK(
        ResolvedTask task, int seq, decimal flightTime, bool onField = true, bool inPilotArea = true)
    {
        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(flightTime),
            ["launchAltitude"] = MeasuredValue.Of(60m), // exactly at the NLH → no adjustment
            ["landedOnField"] = MeasuredValue.Of(onField),
            ["landedInPilotArea"] = MeasuredValue.Of(inPilotArea),
            ["overflewLandingWindow"] = MeasuredValue.Of(false),
        };
        return FlightInterpreter.Interpret(task, seq, metrics);
    }

    private static InterpretedFlight InterpretNzQ(
        ResolvedTask task, int seq, decimal flightTime, bool insideLandingArea = true)
    {
        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(flightTime),
            ["launchAltitude"] = MeasuredValue.Of(60m), // at the NLH → no adjustment
            ["landedInLandingArea"] = MeasuredValue.Of(insideLandingArea),
            ["overflewLandingWindow"] = MeasuredValue.Of(false),
            ["launchedInWindow"] = MeasuredValue.Of(true),
            ["touchedBeforeStop"] = MeasuredValue.Of(false),
        };
        return FlightInterpreter.Interpret(task, seq, metrics);
    }

    private static InterpretedFlight InterpretF3K(
        ResolvedTask task, int seq, decimal flightTime, bool withinWindow = true)
    {
        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(flightTime),
            ["landedWithinWindow"] = MeasuredValue.Of(withinWindow),
            ["launchedInWorkingTime"] = MeasuredValue.Of(true),
        };
        return FlightInterpreter.Interpret(task, seq, metrics);
    }

    private static InterpretedFlight InterpretBonusTask(
        ResolvedTask task, int seq, decimal flightTime, bool onField, decimal altitude, bool inPilotArea)
    {
        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(flightTime),
            ["launchAltitude"] = MeasuredValue.Of(altitude),
            ["landedOnField"] = MeasuredValue.Of(onField),
            ["landedInPilotArea"] = MeasuredValue.Of(inPilotArea),
        };
        return FlightInterpreter.Interpret(task, seq, metrics);
    }

    private static ResolvedTask ResolveF5KTaskA() =>
        ResolveSeedTask(SeedF5K.Definition, "A", new Dictionary<string, MeasuredValue>
        {
            ["nlh"] = MeasuredValue.Of(60m),
            ["minPerGroup"] = MeasuredValue.Of(5m),
        });

    private static ResolvedTask ResolveNzQTaskD() =>
        ResolveSeedTask(SeedNzQf5K.Definition, "D", new Dictionary<string, MeasuredValue>
        {
            ["minPerGroup"] = MeasuredValue.Of(2m),
        });

    private static ResolvedTask ResolveSeedTask(
        ClassDefinition definition, string code, IReadOnlyDictionary<string, MeasuredValue> bindings) =>
        ParameterResolver.ResolveTask(
            definition.Phases[0].Tasks.Single(t => t.Code == code), bindings, []);
}
