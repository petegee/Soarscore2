using System.Collections.Immutable;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// Property-based tests for NormalisationEngine (LADR-0003: CsCheck, for
/// scoring-engine invariants). Complements the example-based tests in
/// NormalisationEngineTests with invariants checked across generated inputs.
/// </summary>
public class NormalisationEnginePropertyTests
{
    private static readonly Gen<decimal> RawScore =
        Gen.Int[1, 100_000].Select(i => i / 100m);

    // Negative-capable raws for the lower-clamp properties — deliberately
    // separate from RawScore so the five pre-clamp properties keep their
    // positive-only domain (kanban/completed/normalisation-lower-clamp.md WI-3).
    private static readonly Gen<decimal> SignedRawScore =
        Gen.Int[-100_000, 100_000].Select(i => i / 100m);

    private static readonly Gen<int> WinnerScore = Gen.Int[1, 5000];

    private static readonly Gen<NormalisationDirection> Direction =
        Gen.OneOfConst(NormalisationDirection.HigherIsBetter, NormalisationDirection.LowerIsBetter);

    private static readonly Gen<RoundingMode> Mode =
        Gen.OneOfConst(RoundingMode.Truncate, RoundingMode.HalfUp, RoundingMode.Ceiling);

    private static readonly Gen<decimal> Precision = Gen.OneOfConst(1m, 0.1m, 0.01m, 0.001m);

    private static readonly Gen<Rounding> RoundingGen =
        from mode in Mode
        from precision in Precision
        select new Rounding(mode, precision);

    private static readonly Gen<TaskResultState> ResultState =
        Gen.OneOfConst(TaskResultState.Valid, TaskResultState.NoResult);

    private static readonly Gen<(TaskResultState state, decimal raw)> Entry =
        from state in ResultState
        from raw in RawScore
        select (state, raw);

    // Signed counterpart of Entry for the pre-normalisation-map properties:
    // RawScore (positive cents) never produces 0 or a negative, which would
    // leave the zero-winner guard and the LowerIsBetter zero-backstop
    // unreachable through generated inputs.
    private static readonly Gen<(TaskResultState state, decimal raw)> SignedEntry =
        from state in ResultState
        from raw in SignedRawScore
        select (state, raw);

    // -------------------------------------------------------------- winner

    [Fact]
    public void Winner_normalises_to_WinnerScore()
    {
        (from direction in Direction
         from winnerScore in WinnerScore
         from raws in RawScore.Array[2, 5]
         select (direction, winnerScore, raws))
        .Sample(t =>
        {
            var task = MakeTask(new Normalisation { Direction = t.direction, WinnerScore = t.winnerScore });

            var results = t.raws
                .Select((r, i) => ($"C{i}", ValidResult(r)))
                .ToDictionary(x => x.Item1, x => x.Item2);

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            // The entry whose raw score equals winnerRaw always normalises to
            // exactly WinnerScore, regardless of direction — because for that
            // entry raw == winnerRaw, so the ratio is 1.
            return group.WinnerRef is not null
                && group.Results[group.WinnerRef].RawScore == t.winnerScore;
        });
    }

    // ------------------------------------------------------------ monotonic

    [Fact]
    public void Normalised_score_is_monotonic_in_raw_score()
    {
        (from direction in Direction
         from winnerScore in WinnerScore
         from lo in RawScore
         from deltaCents in Gen.Int[1, 50_000]
         select (direction, winnerScore, lo, hi: lo + deltaCents / 100m))
        .Sample(t =>
        {
            var task = MakeTask(new Normalisation { Direction = t.direction, WinnerScore = t.winnerScore });

            var results = new Dictionary<string, TaskResult>
            {
                ["Lo"] = ValidResult(t.lo),
                ["Hi"] = ValidResult(t.hi),
            };

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            var loScore = group.Results["Lo"].RawScore;
            var hiScore = group.Results["Hi"].RawScore;

            return t.direction == NormalisationDirection.HigherIsBetter
                ? loScore <= hiScore
                : loScore >= hiScore;
        });
    }

    // ------------------------------------------------------------ NoResult

    [Fact]
    public void NoResult_entries_always_score_zero()
    {
        (from direction in Direction
         from winnerScore in WinnerScore
         from entries in Entry.Array[1, 6]
         select (direction, winnerScore, entries))
        .Sample(t =>
        {
            var task = MakeTask(new Normalisation { Direction = t.direction, WinnerScore = t.winnerScore });

            var keyed = t.entries
                .Select((e, i) => (Key: $"C{i}", e.state, e.raw))
                .ToList();

            var results = keyed.ToDictionary(
                k => k.Key,
                k => k.state == TaskResultState.Valid ? ValidResult(k.raw) : NoResultResult());

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            return keyed
                .Where(k => k.state == TaskResultState.NoResult)
                .All(k => group.Results[k.Key].RawScore == 0m);
        });
    }

    // ------------------------------------------------------------ pass-through

    [Fact]
    public void No_normalisation_is_identity_on_raw_score()
    {
        Entry.Array[1, 6].Sample(entries =>
        {
            var task = MakeUnnormalisedTask();

            var keyed = entries
                .Select((e, i) => (Key: $"C{i}", e.state, e.raw))
                .ToList();

            var results = keyed.ToDictionary(
                k => k.Key,
                k => k.state == TaskResultState.Valid ? ValidResult(k.raw) : NoResultResult());

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            return keyed.TrueForAll(k => group.Results[k.Key].RawScore == results[k.Key].RawScore);
        });
    }

    // ------------------------------------------------------------ rounding

    [Fact]
    public void Rounded_normalised_score_is_exact_multiple_of_precision()
    {
        (from direction in Direction
         from winnerScore in WinnerScore
         from rounding in RoundingGen
         from entries in Entry.Array[1, 6]
         select (direction, winnerScore, rounding, entries))
        .Sample(t =>
        {
            var task = MakeTask(new Normalisation
            {
                Direction = t.direction,
                WinnerScore = t.winnerScore,
                Round = t.rounding,
            });

            var keyed = t.entries
                .Select((e, i) => (Key: $"C{i}", e.state, e.raw))
                .ToList();

            var results = keyed.ToDictionary(
                k => k.Key,
                k => k.state == TaskResultState.Valid ? ValidResult(k.raw) : NoResultResult());

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            return keyed.TrueForAll(k => group.Results[k.Key].RawScore % t.rounding.Precision == 0m);
        });
    }

    // ------------------------------------------------------------ clamp

    // Invariant: with a Normalisation present, every emitted normalised value
    // is ≥ 0, whatever the raws. A positive basis raw coexists with signed
    // raws; the winner's own result is exactly WinnerScore whenever the
    // winning raw > 0 (a winnerRaw ≤ 0 group is zeroed wholesale before the
    // clamp is even reached).
    [Fact]
    public void No_normalised_cell_is_negative()
    {
        (from direction in Direction
         from winnerScore in WinnerScore
         from basis in RawScore
         from others in SignedRawScore.Array[1, 4]
         select (direction, winnerScore, basis, others))
        .Sample(t =>
        {
            var task = MakeTask(new Normalisation { Direction = t.direction, WinnerScore = t.winnerScore });

            var raws = new[] { t.basis }.Concat(t.others).ToArray();
            var results = raws
                .Select((r, i) => ($"C{i}", ValidResult(r)))
                .ToDictionary(x => x.Item1, x => x.Item2);

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            if (group.Results.Values.Any(v => v.RawScore < 0m))
                return false;

            if (group.WinnerRef is not null)
            {
                var winnerRaw = t.direction == NormalisationDirection.HigherIsBetter
                    ? raws.Max()
                    : raws.Min();

                if (winnerRaw > 0m && group.Results[group.WinnerRef].RawScore != t.winnerScore)
                    return false;
            }

            return true;
        });
    }

    // Invariant: the clamp collapses but never inverts — for raws a ≥ b the
    // normalised pair satisfies n(a) ≥ n(b) (HigherIsBetter) / n(a) ≤ n(b)
    // (LowerIsBetter), signed raws included; strict order may collapse to
    // equality at the floor but never flips. Guarded on winnerRaw > 0: that is
    // the domain where the pre-clamp transform is order-preserving (a negative
    // winnerRaw inverts the ratio formula itself — unreachable for today's
    // metrics, whose raws cannot go negative below a positive winner, and out
    // of scope for the clamp per normalisation-lower-clamp.md D1).
    [Fact]
    public void Clamping_preserves_weak_order()
    {
        (from direction in Direction
         from winnerScore in WinnerScore
         from basis in RawScore
         from lo in SignedRawScore
         from deltaCents in Gen.Int[0, 100_000]
         select (direction, winnerScore, basis, lo, hi: lo + deltaCents / 100m))
        .Sample(t =>
        {
            var task = MakeTask(new Normalisation { Direction = t.direction, WinnerScore = t.winnerScore });

            var raws = new[] { t.basis, t.lo, t.hi };
            var results = raws
                .Select((r, i) => ($"C{i}", ValidResult(r)))
                .ToDictionary(x => x.Item1, x => x.Item2);

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            var winnerRaw = t.direction == NormalisationDirection.HigherIsBetter
                ? raws.Max()
                : raws.Min();

            if (winnerRaw <= 0m)
                return true;  // zeroed wholesale, or the out-of-scope inverted domain

            var loScore = group.Results["C1"].RawScore;
            var hiScore = group.Results["C2"].RawScore;

            return t.direction == NormalisationDirection.HigherIsBetter
                ? loScore <= hiScore
                : loScore >= hiScore;
        });
    }

    // ------------------------------------------- pre-normalisation map (WI-1)

    // P1 — pre-normalisation preservation
    // (kanban/completed/pre-normalisation-score-view-field.md, "Property-based
    // testing"): for any group of arbitrary task results under any task
    // definition, Normalise preserves every row's received raw score —
    // ∀k: output.PreNormalisationScores[k] == input[k].RawScore — with the
    // map's key set EQUAL to the results' key set, while Results[k].RawScore
    // legitimately changes. TaskResults are built DIRECTLY from the generated
    // (state, raw) pairs so NoResult rows can carry non-zero raws (story trap
    // 1); raws come from the signed domain so 0 and negatives are reachable,
    // exercising all four branches (pass-through, valid-scale, zero-winner
    // guard, LowerIsBetter backstop). Signed raws are sound here: P1 pins
    // map-vs-input, orthogonal to the final-value arithmetic that the
    // negative-winner "inverted domain" caveat concerns.
    [Fact]
    public void PreNormalisationScores_preserve_every_received_raw_score()
    {
        (from direction in Direction
         from winnerScore in WinnerScore
         from rounding in RoundingGen
         from normalised in Gen.Bool
         from entries in SignedEntry.Array[1, 6]
         select (direction, winnerScore, rounding, normalised, entries))
        .Sample(t =>
        {
            var norm = new Normalisation
            {
                Direction = t.direction,
                WinnerScore = t.winnerScore,
                Round = t.rounding,
            };
            var task = t.normalised ? MakeTask(norm) : MakeUnnormalisedTask();

            var keyed = t.entries
                .Select((e, i) => (Key: $"C{i}", e.state, e.raw))
                .ToList();

            // Built DIRECTLY from (state, raw): a NoResult row keeps its
            // generated raw instead of collapsing to 0 (story trap 1).
            var results = keyed.ToDictionary(
                k => k.Key,
                k => new TaskResult(k.state, null, k.raw));

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            if (!results.Keys.ToHashSet()
                    .SetEquals(group.PreNormalisationScores.Keys))
            {
                return false;
            }

            return keyed.TrueForAll(k =>
                group.PreNormalisationScores[k.Key] == results[k.Key].RawScore);
        });
    }

    // P2 — pass-through transparency: when task.Normalise is null the map
    // equals the final results — ∀k: PreNormalisationScores[k] ==
    // Results[k].RawScore; they are the same number there (story D1). Added
    // as a distinct invariant from P1 on explicit user request: P1 pins
    // map-vs-input, P2 pins map-vs-output for the identity branch.
    [Fact]
    public void Pass_through_map_equals_final_results()
    {
        SignedEntry.Array[1, 6].Sample(entries =>
        {
            var task = MakeUnnormalisedTask();

            var keyed = entries
                .Select((e, i) => (Key: $"C{i}", e.state, e.raw))
                .ToList();

            var results = keyed.ToDictionary(
                k => k.Key,
                k => new TaskResult(k.state, null, k.raw));

            var group = NormalisationEngine.Normalise(
                "G1", results.ToImmutableDictionary(), task);

            if (!results.Keys.ToHashSet()
                    .SetEquals(group.PreNormalisationScores.Keys))
            {
                return false;
            }

            return keyed.TrueForAll(k =>
                group.PreNormalisationScores[k.Key] == group.Results[k.Key].RawScore);
        });
    }

    // ------------------------------------------- normalised-term carrier
    //
    // CarrierKeysMatchResults, CarrierFlightsMirrorSelection and
    // AbsenceNeverZero checked across generated inputs, and
    // SurfacedPointsAreEngineAwards against an independent
    // FlightInterpreter.EvaluateTerm call. The pre-existing MakeTask/ValidResult
    // pair couple an empty ScoreNormalised to an empty Selection and would take
    // step 7's "did not evaluate" branch, so these generators are separate and
    // are built to reach it:
    //   * terms cover every ScoreTerm shape — rate, lookup, piecewise and
    //     constant, plus a conditional both with and without an Else;
    //   * a flight may name the declared tape instrument on the tape-read
    //     metric, so a lookup there composes (the oracle is handed the same
    //     declaredInstruments and metric-unit map Normalise built);
    //   * direction is HigherIsBetter or LowerIsBetter;
    //   * rows mix Valid (each with 1..3 selected flights) and NoResult, with
    //     signed non-zero raws so the winner is never zero, every Valid row
    //     reaches step 7, and at least one row always has a non-empty carrier.

    private const string CarrierTapeMetric = "m2";

    private static readonly ImmutableArray<MetricDefinition> CarrierMetrics =
    [
        new() { Name = "m0", Kind = MeasuredKind.Number, Unit = "u" },
        new() { Name = "m1", Kind = MeasuredKind.Number, Unit = "u" },
        new() { Name = CarrierTapeMetric, Kind = MeasuredKind.Number, Unit = "m" },
    ];

    // The class table the tape composes against. Every generated lookup on the
    // tape-read metric carries these rows, so the composed path never straddles
    // and never throws.
    private static readonly ImmutableArray<LookupRow> CarrierTapeRows =
        [new(5, 50), new(10, 25), new(null, 0)];

    private static readonly ImmutableArray<DeclaredInstrument> CarrierDeclaredInstruments =
    [
        new()
        {
            Instrument = "tape",
            Metric = CarrierTapeMetric,
            Scale = new ReadingScale
            {
                Unit = "m",
                Marks = [new ScaleMark(5, 5), new ScaleMark(10, 10)],
                OffScaleReading = 0,
            },
        },
    ];

    private static readonly Gen<decimal> CarrierSignedRaw =
        Gen.Int[-5000, 5000].Where(i => i != 0).Select(i => i / 10m);

    private static readonly Gen<string> AnyMetric = Gen.OneOfConst("m0", "m1", CarrierTapeMetric);
    private static readonly Gen<string> PlainMetric = Gen.OneOfConst("m0", "m1");

    private static readonly Gen<ScoreTerm> CarrierLeafTerm =
        Gen.OneOf(
            Gen.Int[-5, 5].Select(CarrierConstant),
            from metric in AnyMetric
            from rate in Gen.Int[-3, 3]
            select (ScoreTerm)new RateTerm { MetricRef = metric, Rate = rate },
            from metric in PlainMetric
            from upTo in Gen.Int[0, 12]
            from points in Gen.Int[-50, 50]
            select (ScoreTerm)new LookupTerm
            {
                MetricRef = metric,
                Rows = [new LookupRow(upTo, points), new LookupRow(null, 0)],
            },
            Gen.Const<ScoreTerm>(new LookupTerm { MetricRef = CarrierTapeMetric, Rows = CarrierTapeRows }),
            from metric in AnyMetric
            from origin in Gen.Int[-5, 5]
            from rateBelow in Gen.Int[-3, 3]
            from rateAbove in Gen.Int[-3, 3]
            select (ScoreTerm)new PiecewiseTerm
            {
                MetricRef = metric,
                Origin = NumberOrParam.FromInt32(origin),
                Bands =
                [
                    new Band(null, NumberOrParam.FromInt32(0), rateBelow),
                    new Band(NumberOrParam.FromInt32(0), null, rateAbove),
                ],
            });

    private static readonly Gen<ScoreTerm> CarrierTerm =
        from gated in Gen.Bool
        from then in CarrierLeafTerm
        from hasElse in Gen.Bool
        from otherwise in CarrierLeafTerm
        from gateMetric in AnyMetric
        from threshold in Gen.Int[-10, 10]
        select CarrierGatedTerm(gated, then, hasElse, otherwise, gateMetric, threshold);

    private static ScoreTerm CarrierConstant(int value) => new ConstantTerm { Value = value };

    private static ScoreTerm CarrierGatedTerm(
        bool gated, ScoreTerm then, bool hasElse, ScoreTerm otherwise, string gateMetric, int threshold)
    {
        if (!gated)
            return then;

        var otherwiseBranch = hasElse ? otherwise : null;
        return new ConditionalTerm
        {
            When = new Comparison
            {
                LeftMetricRef = gateMetric,
                Op = Comparator.GreaterThan,
                RightValue = MeasuredValue.Of(threshold),
            },
            Then = then,
            Else = otherwiseBranch,
        };
    }

    private sealed record CarrierFlight(
        IReadOnlyDictionary<string, MeasuredValue> Metrics,
        IReadOnlyDictionary<string, string>? Instruments);

    private sealed record CarrierRow(
        bool IsNoResult,
        decimal Raw,
        ImmutableArray<CarrierFlight> Flights);

    private static readonly Gen<CarrierFlight> CarrierFlightGen =
        from marked in Gen.Bool
        from m0 in Gen.Int[-1000, 1000].Select(i => i / 10m)
        from m1 in Gen.Int[-1000, 1000].Select(i => i / 10m)
        from distance in Gen.Int[-1000, 1000].Select(i => i / 10m)
        from reading in Gen.OneOfConst(0m, 5m, 10m)
        select new CarrierFlight(
            new Dictionary<string, MeasuredValue>(StringComparer.Ordinal)
            {
                ["m0"] = MeasuredValue.Of(m0),
                ["m1"] = MeasuredValue.Of(m1),
                [CarrierTapeMetric] = MeasuredValue.Of(marked ? reading : distance),
            },
            marked
                ? new Dictionary<string, string>(StringComparer.Ordinal) { [CarrierTapeMetric] = "tape" }
                : null);

    private static readonly Gen<CarrierRow> CarrierValidRow =
        from raw in CarrierSignedRaw
        from flights in CarrierFlightGen.Array[1, 3]
        select new CarrierRow(false, raw, [.. flights]);

    private static readonly Gen<CarrierRow> CarrierNoResultRow =
        Gen.Int[-5000, 5000]
            .Select(i => i / 10m)
            .Select(raw => new CarrierRow(true, raw, []));

    // At least one Valid row, so the winner's raw is never zero: every sample
    // reaches step 7 and the coverage assertion below fails rather than passes
    // vacuously.
    private static readonly Gen<ImmutableArray<CarrierRow>> CarrierRows =
        from anchor in CarrierValidRow.Array[1, 1]
        from rest in Gen.OneOf(CarrierValidRow, CarrierNoResultRow).Array[0, 4]
        select ImmutableArray.CreateRange(anchor.Concat(rest));

    [Fact]
    public void SurfacedPointsAreEngineAwards()
    {
        (from direction in Direction
         from terms in CarrierTerm.Array[1, 3]
         from rows in CarrierRows
         select (direction, terms, rows))
        .Sample(t =>
        {
            var task = MakeCarrierTask(t.direction, [.. t.terms]);
            var metricUnits = CarrierMetricUnits(task);

            var results = t.rows
                .Select((row, i) => (Key: $"C{i}", row))
                .ToImmutableDictionary(x => x.Key, x => BuildCarrierResult(x.row));

            var group = NormalisationEngine.Normalise("G1", results, task, CarrierDeclaredInstruments);

            // CarrierKeysMatchResults.
            if (!results.Keys.ToHashSet().SetEquals(group.NormalisedTermScores.Keys))
                return false;

            var winnerRaw = CarrierWinnerRaw(t.direction, t.rows);
            var evaluatedAny = false;

            foreach (var (key, result) in results)
            {
                var carrier = group.NormalisedTermScores[key];
                var evaluated = EngineEvaluatedRow(result, task, winnerRaw);

                // CarrierFlightsMirrorSelection: non-empty exactly when the
                // engine evaluated the row.
                if (carrier.IsEmpty == evaluated)
                    return false;

                if (!evaluated)
                    continue;

                evaluatedAny = true;
                var selection = result.Selection!;
                if (carrier.Length != selection.Flights.Length)
                    return false;

                for (var flightIndex = 0; flightIndex < carrier.Length; flightIndex++)
                {
                    var flight = selection.Flights[flightIndex];

                    // AbsenceNeverZero: one contribution per ScoreNormalised
                    // term, a gated-out term included, never dropped or invented.
                    if (carrier[flightIndex].Length != task.ScoreNormalised.Length)
                        return false;

                    for (var termIndex = 0; termIndex < carrier[flightIndex].Length; termIndex++)
                    {
                        var expected = FlightInterpreter.EvaluateTerm(
                            task.ScoreNormalised[termIndex],
                            flight.Metrics,
                            flight.Result.Measurements.Instruments,
                            CarrierDeclaredInstruments,
                            metricUnits);

                        // SurfacedPointsAreEngineAwards: exact decimal equality
                        // against the engine's own evaluation — never re-derived,
                        // rounded, rescaled or recomposed.
                        if (carrier[flightIndex][termIndex].Points != expected.Points
                            || carrier[flightIndex][termIndex].MetricConsumed != expected.MetricConsumed)
                        {
                            return false;
                        }
                    }
                }
            }

            return evaluatedAny;
        });
    }

    private static ResolvedTask MakeCarrierTask(NormalisationDirection direction, ImmutableArray<ScoreTerm> terms) => new(
        Code: "T", Name: "Test",
        Metrics: CarrierMetrics,
        Flights: new AllFlights(),
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: new Normalisation { Direction = direction, WinnerScore = 1000 },
        ValidWhen: null,
        FlightValidWhen: null,
        RawScore: null,
        Reflight: null,
        Score: [],
        ScoreNormalised: terms
    );

    private static Dictionary<string, string?> CarrierMetricUnits(ResolvedTask task)
    {
        var units = new Dictionary<string, string?>(task.Metrics.Length, StringComparer.Ordinal);
        foreach (var metric in task.Metrics)
            units[metric.Name] = metric.Unit;
        return units;
    }

    private static TaskResult BuildCarrierResult(CarrierRow row)
    {
        if (row.IsNoResult)
            return new TaskResult(TaskResultState.NoResult, null, row.Raw);

        var flights = row.Flights
            .Select(flight => new InterpretedFlight(
                new FlightResult(FlightResultState.Valid, new ResolvedMeasurements(flight.Metrics, flight.Instruments)),
                Score: 0m,
                TermContributions: new Dictionary<int, TermContribution>()))
            .ToImmutableArray();

        return new TaskResult(
            TaskResultState.Valid,
            new SelectedFlights(flights, new Dictionary<int, decimal?>()),
            row.Raw);
    }

    private static decimal CarrierWinnerRaw(NormalisationDirection direction, ImmutableArray<CarrierRow> rows)
    {
        var raws = rows.Where(r => !r.IsNoResult).Select(r => r.Raw);
        return direction == NormalisationDirection.HigherIsBetter ? raws.Max() : raws.Min();
    }

    // The engine's step 7 gate, restated so the property can say whether a row's
    // carrier must be empty.
    private static bool EngineEvaluatedRow(TaskResult result, ResolvedTask task, decimal winnerRaw) =>
        task.Normalise is not null
        && result.State == TaskResultState.Valid
        && winnerRaw != 0m
        && !(task.Normalise.Direction == NormalisationDirection.LowerIsBetter && result.RawScore == 0m)
        && !task.ScoreNormalised.IsDefaultOrEmpty
        && result.Selection is not null;

    // ------------------------------------------------------------- helpers

    private static TaskResult ValidResult(decimal rawScore) => new(
        TaskResultState.Valid,
        new SelectedFlights(
            [],
            new Dictionary<int, decimal?>()),
        rawScore);

    private static TaskResult NoResultResult() => new(
        TaskResultState.NoResult, null, 0m);

    private static ResolvedTask MakeTask(Normalisation? norm) => new(
        Code: "T", Name: "Test",
        Metrics: [],
        Flights: new AllFlights(),
        Timing: new ResolvedTiming(WorkingTimeKind.Fixed, null, null, null),
        Group: null,
        Normalise: norm,
        ValidWhen: null,
        FlightValidWhen: null,
        RawScore: null,
        Reflight: null,
        Score: [],
        ScoreNormalised: []
    );

    private static ResolvedTask MakeUnnormalisedTask() => MakeTask(null);
}
