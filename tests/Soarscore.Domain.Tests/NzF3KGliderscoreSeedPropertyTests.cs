using System.Collections.Immutable;
using System.Text.Json;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// Properties of the NZ F3K class that carries GliderScore's task table. Each
/// property reads the class through SeedNzF3KGliderscore.Definition on every
/// call, never from a static field, so a missing class fails inside the test.
/// </summary>
public class NzF3KGliderscoreSeedPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 16, 9, 0, 0, TimeSpan.Zero);

    private static ClassDefinition Gs => SeedNzF3KGliderscore.Definition;

    private static ImmutableArray<TaskDefinition> GsCatalogue =>
        Gs.Phases.Single(p => p.Type == PhaseType.Preliminary).Tasks;

    private static readonly string[] ExpectedCodes =
    [
        "A(1)", "A(2)", "B(1)", "B(2)", "C(1)", "C(2)", "C(3)", "D", "D(1)", "E", "E(1)", "E(2)",
        "F", "G", "H", "I", "J", "K", "L", "L(1)", "M", "N",
    ];

    private static ResolvedTask ResolveGs(string code) =>
        ParameterResolver.ResolveTask(
            GsCatalogue.Single(t => t.Code == code), new Dictionary<string, MeasuredValue>(), Gs.Parameters);

    private static string Json(TaskDefinition task) => JsonSerializer.Serialize(task, SoarscoreJson.Canonical);

    // ------------------------------------------------------ flight plumbing

    private sealed record FlightIn(decimal Time, decimal Target, bool Landed);

    private static TaskResult Run(ResolvedTask task, IReadOnlyList<FlightIn> flights) =>
        FlightSelector.SelectAndScore(null, task, [.. flights.Select((f, i) => FlightInterpreter.Interpret(
            task, i + 1, MetricsOf(task, f)))]);

    private static Dictionary<string, MeasuredValue> MetricsOf(ResolvedTask task, FlightIn f)
    {
        var metrics = new Dictionary<string, MeasuredValue>
        {
            ["flightTime"] = MeasuredValue.Of(f.Time),
            ["landedWithinWindow"] = MeasuredValue.Of(f.Landed),
        };
        if (task.Metrics.Any(m => m.Name == "targetTime"))
            metrics["targetTime"] = MeasuredValue.Of(f.Target);
        foreach (var flag in task.Metrics.Where(m => m.Kind == MeasuredKind.Flag && !metrics.ContainsKey(m.Name)))
            metrics[flag.Name] = MeasuredValue.Of(true);
        return metrics;
    }

    private static IReadOnlyList<int> Sequences(TaskResult r) =>
        r.Selection is null
            ? []
            : [.. r.Selection.Flights.Select(f => (int)f.Metrics["flight.sequence"].Number!.Value)];

    // ============================================================ invariant 1

    private sealed record Mapped(string Code, string Fai, bool Flyoff, (string Name, decimal Value)[] Bindings);

    private static readonly Mapped[] MappedTasks =
    [
        new("A(1)", "A", false, [("workingTime.A", 600)]),
        new("A(2)", "A", false, [("workingTime.A", 420)]),
        new("B(1)", "B", false, [("workingTime.B", 600), ("maxFlight.B", 240)]),
        new("B(2)", "B", false, [("workingTime.B", 420), ("maxFlight.B", 180)]),
        new("C(1)", "C", false, [("launches.C", 3)]),
        new("C(2)", "C", false, [("launches.C", 4)]),
        new("C(3)", "C", false, [("launches.C", 5)]),
        new("D(1)", "D", false, []),
        new("E(1)", "E", false, [("workingTime.E", 600)]),
        new("E(2)", "E", false, [("workingTime.E", 900)]),
        new("F", "F", false, []),
        new("G", "G", false, []),
        new("H", "H", false, []),
        new("I", "I", false, []),
        new("J", "J", false, []),
        new("K", "K", false, []),
        new("L", "L", false, [("workingTime.L", 600), ("maxFlight.L", 599)]),
        new("L(1)", "L", false, [("workingTime.L", 420), ("maxFlight.L", 419)]),
        new("M", "M", true, []),
        new("N", "N", false, []),
    ];

    private static ResolvedTask ResolveFai(Mapped m)
    {
        var fai = SeedF3K.Definition;
        var task = fai.Phases[m.Flyoff ? 1 : 0].Tasks.Single(t => t.Code == m.Fai);
        return ParameterResolver.ResolveTask(
            task,
            m.Bindings.ToDictionary(b => b.Name, b => MeasuredValue.Of(b.Value)),
            fai.Parameters);
    }

    // Times reach zero, each cap and one tenth past it, and 70 s beyond every
    // cap; targets straddle the time so some poker flights miss; one flight in
    // six lands outside the landing window and scores zero.
    private static readonly Gen<decimal> TimeGen = Gen.OneOf(
        Gen.Const(0m),
        Gen.OneOfConst(60m, 90m, 120m, 150m, 180m, 200m, 240m, 300m, 419m, 420m, 599m, 600m),
        Gen.OneOfConst(60.1m, 180.1m, 240.1m, 300.1m, 419.1m, 599.1m),
        Gen.Int[0, 7_000].Select(i => i / 10m));

    private static readonly Gen<FlightIn> FlightGen =
        from time in TimeGen
        from target in Gen.Int[1, 700]
        from landedRoll in Gen.Int[0, 5]
        select new FlightIn(time, target, landedRoll != 0);

    private static readonly Gen<(Mapped Task, FlightIn[] Flights)> EquivalenceCase =
        from m in Gen.OneOfConst(MappedTasks)
        from count in Gen.Int[0, m.Code.StartsWith("C(", StringComparison.Ordinal) ? 3 : 8]
        from flights in FlightGen.Array[count]
        select (m, flights);

    [Fact]
    public void P1_every_mapped_task_scores_like_the_FAI_task_it_copies()
    {
        EquivalenceCase.Sample(t =>
        {
            var gs = Run(ResolveGs(t.Task.Code), t.Flights);
            var fai = Run(ResolveFai(t.Task), t.Flights);

            gs.State.Should().Be(fai.State, t.Task.Code);
            gs.RawScore.Should().Be(fai.RawScore, t.Task.Code);
            Sequences(gs).Should().Equal(Sequences(fai), t.Task.Code);
        });
    }

    [Fact]
    public void P1_generator_reaches_every_mapped_code_and_the_hard_flights()
    {
        var codes = new HashSet<string>();
        int empty = 0, overCap = 0, unlanded = 0, fullC = 0;
        EquivalenceCase.Sample(t =>
        {
            codes.Add(t.Task.Code);
            if (t.Flights.Length == 0)
                empty++;
            if (t.Flights.Any(f => f.Time > 240m))
                overCap++;
            if (t.Flights.Any(f => !f.Landed))
                unlanded++;
            if (t.Task.Code.StartsWith("C(", StringComparison.Ordinal) && t.Flights.Length == 3)
                fullC++;
        }, iter: 600, threads: 1);

        codes.Should().BeEquivalentTo(MappedTasks.Select(m => m.Code));
        (empty, overCap, unlanded, fullC).Should().Match<(int, int, int, int)>(
            c => c.Item1 > 0 && c.Item2 > 0 && c.Item3 > 0 && c.Item4 > 0);
        GsCatalogue.Select(t => t.Code).Should().Contain(codes);
    }

    // ============================================================ invariant 2

    // How GliderScore reads a code: Slots values are read positionally; Caps are
    // the per-slot ceilings the scorer may enter (empty for the ladder); Cut is
    // the window the slot total is checked against, and MinusFlights says the
    // check lowers the window by one second per non-zero slot.
    private sealed record GsCode(string Code, int Slots, decimal[] Caps, int? Cut, bool MinusFlights, bool Poker = false);

    private static decimal[] Same(decimal cap, int n) => [.. Enumerable.Repeat(cap, n)];

    private static readonly GsCode[] GsCodes =
    [
        new("A(1)", 1, [300], null, false),
        new("A(2)", 1, [300], null, false),
        new("B(1)", 2, Same(240, 2), null, false),
        new("B(2)", 2, Same(180, 2), null, false),
        new("C(1)", 3, Same(180, 3), null, false),
        new("C(2)", 4, Same(180, 4), null, false),
        new("C(3)", 5, Same(180, 5), null, false),
        new("D", 7, [], null, false),
        new("D(1)", 2, Same(300, 2), 600, true),
        new("E", 5, [], 600, false, Poker: true),
        new("E(1)", 3, [], 600, true, Poker: true),
        new("E(2)", 3, [], 900, true, Poker: true),
        new("F", 3, Same(180, 3), 600, true),
        new("G", 5, Same(120, 5), 600, true),
        new("H", 4, Same(240, 4), 600, true),
        new("I", 3, Same(200, 3), 600, true),
        new("J", 3, Same(180, 3), 600, true),
        new("K", 5, [60, 90, 120, 150, 180], 600, true),
        new("L", 1, [599], 600, true),
        new("L(1)", 1, [419], 420, true),
        new("M", 3, [180, 300, 420], 900, true),
        new("N", 1, [599], 600, true),
    ];

    private static decimal Limit(GsCode c, decimal[] values) =>
        c.Cut!.Value - (c.MinusFlights ? values.Count(v => v > 0) : 0);

    // Lowers values from the last slot back until the total passes the cut.
    private static decimal[] Shave(GsCode c, decimal[] values)
    {
        if (c.Cut is null)
            return values;
        var shaved = (decimal[])values.Clone();
        while (shaved.Sum() > Limit(c, shaved))
        {
            var excess = shaved.Sum() - Limit(c, shaved);
            foreach (var i in Enumerable.Range(0, shaved.Length).Reverse().TakeWhile(_ => excess > 0))
            {
                var take = Math.Min(shaved[i], excess);
                shaved[i] -= take;
                excess -= take;
            }
        }

        return shaved;
    }

    // Step 0 zero slot, 1-3 below the rung, 4-5 on it, 6-7 over it.
    private static readonly Gen<(int Kind, int Tenths)> LadderStep =
        from kind in Gen.Int[0, 7]
        from tenths in Gen.Int[1, 600]
        select (kind, tenths);

    private static decimal[] LadderValues((int Kind, int Tenths)[] plan)
    {
        var target = 30m;
        var values = new decimal[plan.Length];
        foreach (var i in Enumerable.Range(0, plan.Length))
        {
            var d = plan[i].Tenths / 10m;
            switch (plan[i].Kind)
            {
                case 0:
                    values[i] = 0m;
                    break;
                case <= 3:
                    values[i] = Math.Max(0m, target - d);
                    break;
                case <= 5:
                    values[i] = target;
                    target += 15;
                    break;
                default:
                    values[i] = target + d;
                    target += 15;
                    break;
            }
        }

        return values;
    }

    // Poker slots are whole seconds and at least one, shared out so the total
    // stays inside the cut.
    private static decimal[] PokerValues(GsCode c, int[] weights)
    {
        var budget = c.Cut!.Value - (c.MinusFlights ? c.Slots : 0) - c.Slots;
        var sum = weights.Sum();
        return [.. weights.Select(w => Math.Floor((decimal)budget * w / sum) + 1)];
    }

    private static readonly Gen<(GsCode Code, decimal[] Values)> SlotCase =
        from c in Gen.OneOfConst(GsCodes)
        from values in SlotValuesFor(c)
        select (c, values);

    private static Gen<decimal[]> SlotValuesFor(GsCode c)
    {
        if (c.Code == "D")
            return LadderStep.Array[c.Slots].Select(LadderValues);
        if (c.Poker)
            return Gen.Int[1, 1_000].Array[c.Slots].Select(w => PokerValues(c, w));
        return Gen.Int[0, 20].Array[c.Slots].Select(fr =>
            Shave(c, [.. fr.Select((f, i) => f == 20 ? c.Caps[i] : Math.Floor(c.Caps[i] * f / 20m * 10m) / 10m)]));
    }

    private static TaskResult RunSlots(GsCode c, decimal[] values) =>
        Run(ResolveGs(c.Code), [.. values.Select(v => new FlightIn(v, v, true))]);

    // Transliterates the desktop application's per-code score: seven positional
    // slots, a zero for a slot over its ceiling or a total over the window less
    // one second per non-zero slot, the ladder's target rising only on a rung
    // reached, the sorted clamp for the 1-2-3-4 minute task and the in-order
    // clamp for the two ladders.
    private static decimal GliderScoreRawF3K(string code, decimal[] given)
    {
        var s = new decimal[7];
        given.CopyTo(s, 0);
        var nonZero = s.Count(v => v > 0);

        bool Cut(int slots, int window) => s.Take(slots).Sum() > window - nonZero;
        bool Over(decimal cap, int slots) => s.Take(slots).Any(v => v > cap);
        decimal Sum(int slots) => s.Take(slots).Sum();
        decimal Clamped(params decimal[] targets) => targets.Select((t, i) => Math.Min(s[i], t)).Sum();

        switch (code)
        {
            case "A(1)":
            case "A(2)":
                return Over(300, 1) ? 0 : s[0];
            case "B(1)":
                return Over(240, 2) ? 0 : Sum(2);
            case "B(2)":
                return Over(180, 2) ? 0 : Sum(2);
            case "C(1)":
                return Over(180, 3) ? 0 : Sum(3);
            case "C(2)":
                return Over(180, 4) ? 0 : Sum(4);
            case "C(3)":
                return Over(180, 5) ? 0 : Sum(5);
            case "D":
                {
                    var target = 30m;
                    var points = 0m;
                    foreach (var v in s)
                    {
                        if (v >= target)
                        {
                            points += target;
                            target += 15;
                        }
                    }

                    return points;
                }

            case "D(1)":
                return Cut(2, 600) || Over(300, 2) ? 0 : Sum(2);
            case "E":
                return Sum(5) > 600 ? 0 : Sum(5);
            case "E(1)":
                return Cut(3, 600) ? 0 : Sum(3);
            case "E(2)":
                return Cut(3, 900) ? 0 : Sum(3);
            case "F":
                return Cut(3, 600) || Over(180, 3) ? 0 : Sum(3);
            case "G":
                return Cut(5, 600) || Over(120, 5) ? 0 : Sum(5);
            case "H":
                {
                    if (Cut(4, 600))
                        return 0;
                    var sorted = s.Take(4).Order().ToArray();
                    var target = 240m;
                    var points = 0m;
                    foreach (var x in Enumerable.Range(0, 4).Reverse())
                    {
                        points += Math.Min(sorted[x], target);
                        target -= 60;
                    }

                    return points;
                }

            case "I":
                return Cut(3, 600) || Over(200, 3) ? 0 : Clamped(200, 200, 200);
            case "J":
                return Cut(3, 600) || Over(180, 3) ? 0 : Clamped(180, 180, 180);
            case "K":
                return Cut(5, 600) || s[0] > 60 || s[1] > 90 || s[2] > 120 || s[3] > 150 || s[4] > 180
                    ? 0
                    : Clamped(60, 90, 120, 150, 180);
            case "L":
                return Cut(1, 600) ? 0 : Math.Min(s[0], 599);
            case "L(1)":
                return Cut(1, 420) ? 0 : Math.Min(s[0], 419);
            case "M":
                return Cut(3, 900) || s[0] > 180 || s[1] > 300 || s[2] > 420 ? 0 : Clamped(180, 300, 420);
            case "N":
                return Cut(1, 600) ? 0 : Math.Min(s[0], 599);
            default:
                throw new ArgumentOutOfRangeException(nameof(code), code, null);
        }
    }

    [Fact]
    public void P2_the_engine_scores_one_flight_per_GliderScore_slot_as_GliderScore_does()
    {
        SlotCase.Sample(t =>
        {
            var result = RunSlots(t.Code, t.Values);

            result.State.Should().Be(TaskResultState.Valid, t.Code.Code);
            result.RawScore.Should().Be(GliderScoreRawF3K(t.Code.Code, t.Values), $"{t.Code.Code} {string.Join(',', t.Values)}");
        }, iter: 2_000);
    }

    [Fact]
    public void P2_ladder_D_retries_the_same_rung_after_a_miss_and_advances_only_when_it_is_reached()
    {
        var d = GsCodes.Single(c => c.Code == "D");

        // 20 and 29 miss 30; 30 reaches it; 44 misses 45; 50 reaches 45; 60 reaches 60.
        RunSlots(d, [20m, 29m, 30m, 44m, 50m, 60m, 0m]).RawScore.Should().Be(30m + 45m + 60m);
        // A ladder run reaching every rung scores the seven rungs 30..120.
        RunSlots(d, [30m, 45m, 60m, 75m, 90m, 105m, 120m]).RawScore.Should().Be(525m);
    }

    private static readonly decimal[] HTargets = [60m, 120m, 180m, 240m];

    private static bool MissThenHit(decimal[] values)
    {
        var target = 30m;
        var missed = false;
        foreach (var v in values)
        {
            if (v >= target)
            {
                if (missed)
                    return true;
                target += 15;
            }
            else if (v > 0)
            {
                missed = true;
            }
        }

        return false;
    }

    [Fact]
    public void P2_generator_reaches_the_hard_cases()
    {
        var codes = new HashSet<string>();
        int atLimit = 0, hClamped = 0, dMissThenHit = 0, atCap = 0, zeroSlot = 0;
        SlotCase.Sample(t =>
        {
            codes.Add(t.Code.Code);
            if (t.Code.Cut is not null && t.Values.Sum() == Limit(t.Code, t.Values))
                atLimit++;
            if (t.Code.Code == "H" && t.Values.Order().Zip(HTargets).Any(p => p.First > p.Second))
                hClamped++;
            if (t.Code.Code == "D" && MissThenHit(t.Values))
                dMissThenHit++;
            if (t.Code.Caps.Length > 0 && t.Values.Zip(t.Code.Caps).Any(p => p.First == p.Second))
                atCap++;
            if (!t.Code.Poker && t.Values.Any(v => v == 0m))
                zeroSlot++;
        }, iter: 2_000, threads: 1);

        codes.Should().BeEquivalentTo(GsCodes.Select(c => c.Code));
        (atLimit, hClamped, dMissThenHit, atCap, zeroSlot).Should().Match<(int, int, int, int, int)>(
            c => c.Item1 > 0 && c.Item2 > 0 && c.Item3 > 0 && c.Item4 > 0 && c.Item5 > 0);
        GsCatalogue.Select(t => t.Code).Should().Contain(codes);
    }

    // ============================================================ invariant 3

    private static readonly Gen<FlightIn[]> PokerFlights =
        (from time in Gen.Int[0, 400]
         from target in Gen.Int[1, 300]
         select new FlightIn(time, target, true)).Array[0, 10];

    [Fact]
    public void P3_poker_E_credits_at_most_five_targets_each_one_reached_and_none_for_a_miss()
    {
        PokerFlights.Sample(flights =>
        {
            var result = Run(ResolveGs("E"), flights);

            if (flights.Length == 0)
            {
                result.State.Should().Be(TaskResultState.NoResult);
                return;
            }

            var selected = result.Selection!.Flights;
            selected.Length.Should().BeLessThanOrEqualTo(5);
            foreach (var f in selected)
            {
                var time = f.Metrics["flightTime"].Number!.Value;
                var target = f.Metrics["targetTime"].Number!.Value;
                f.Score.Should().Be(time >= target ? target : 0m, $"flight {time} against target {target}");
            }

            result.RawScore.Should().Be(selected.Sum(f => f.Score));
            result.RawScore.Should().Be(flights.Where(f => f.Time >= f.Target)
                .Select(f => f.Target).OrderDescending().Take(5).Sum());
        });
    }

    // ============================================================ invariant 4

    private sealed record Differs(string A, string B, (decimal, decimal)? Window, (decimal, decimal)? Cap, (decimal, decimal)? Launches);

    private static readonly Differs[] Pairs =
    [
        new("A(1)", "A(2)", (600, 420), null, null),
        new("B(1)", "B(2)", (600, 420), (240, 180), null),
        new("C(1)", "C(2)", null, null, (3, 4)),
        new("C(2)", "C(3)", null, null, (4, 5)),
        new("L", "L(1)", (600, 420), (599, 419), null),
        new("E(1)", "E(2)", (600, 900), null, null),
    ];

    private static decimal Literal(NumberOrParam? value) =>
        value.Should().BeOfType<NumberOrParam.Literal>("a mapped task carries its number as a literal").Subject.Value;

    private static NumberOrParam? CapOf(TaskDefinition t) => ((RateTerm)t.Score.Single()).Cap;

    [Fact]
    public void P4_variant_pairs_differ_only_in_window_cap_or_launches_and_carry_them_as_literals()
    {
        Gen.OneOfConst(Pairs).Sample(p =>
        {
            var a = GsCatalogue.Single(t => t.Code == p.A);
            var b = GsCatalogue.Single(t => t.Code == p.B);

            var neutral = a with { Code = b.Code, Name = b.Name };
            if (p.Window is { } w)
            {
                Literal(a.Timing.WorkingTime).Should().Be(w.Item1);
                Literal(b.Timing.WorkingTime).Should().Be(w.Item2);
                neutral = neutral with { Timing = neutral.Timing with { WorkingTime = b.Timing.WorkingTime } };
            }

            if (p.Launches is { } l)
            {
                Literal(a.Timing.MaxLaunches).Should().Be(l.Item1);
                Literal(b.Timing.MaxLaunches).Should().Be(l.Item2);
                neutral = neutral with { Timing = neutral.Timing with { MaxLaunches = b.Timing.MaxLaunches } };
            }

            if (p.Cap is { } c)
            {
                Literal(CapOf(a)).Should().Be(c.Item1);
                Literal(CapOf(b)).Should().Be(c.Item2);
                neutral = neutral with { Score = [((RateTerm)a.Score.Single()) with { Cap = CapOf(b) }] };
            }

            Json(neutral).Should().Be(Json(b), $"{p.A} and {p.B} differ in nothing else");
        });
    }

    private static readonly (string Code, decimal Window)[] Windows =
    [
        ("A(1)", 600), ("A(2)", 420), ("B(1)", 600), ("B(2)", 420),
        ("D", 600), ("D(1)", 600), ("E", 600), ("E(1)", 600), ("E(2)", 900),
        ("F", 600), ("G", 600), ("H", 600), ("I", 600), ("J", 600), ("K", 600),
        ("L", 600), ("L(1)", 420), ("M", 900), ("N", 600),
    ];

    private static readonly (string Code, decimal Launches)[] LaunchCaps =
        [("D(1)", 2), ("F", 6), ("L", 1), ("L(1)", 1)];

    [Fact]
    public void P4_every_code_carries_its_working_time_window_and_launch_cap_as_literals()
    {
        var timed = Windows.Select(w => w.Code).Append("C(1)").Append("C(2)").Append("C(3)");
        timed.Should().BeEquivalentTo(ExpectedCodes);

        foreach (var (code, window) in Windows)
        {
            var timing = GsCatalogue.Single(t => t.Code == code).Timing;
            timing.Kind.Should().Be(WorkingTimeKind.Fixed, code);
            Literal(timing.WorkingTime).Should().Be(window, code);
        }

        foreach (var code in new[] { "C(1)", "C(2)", "C(3)" })
        {
            var timing = GsCatalogue.Single(t => t.Code == code).Timing;
            timing.Kind.Should().Be(WorkingTimeKind.UntilAllFlightsComplete, code);
            timing.WorkingTime.Should().BeNull(code);
        }

        foreach (var (code, launches) in LaunchCaps)
            Literal(GsCatalogue.Single(t => t.Code == code).Timing.MaxLaunches).Should().Be(launches, code);

        var ladder = GsCatalogue.Single(t => t.Code == "D").Flights.Should().BeOfType<LadderFlights>().Subject;
        (ladder.StartTarget, ladder.Step, ladder.Count).Should().Be((30m, 15m, 7));
    }

    // ============================================================ invariant 5

    [Fact]
    public void P5_the_preliminary_catalogue_is_exactly_the_twenty_two_GliderScore_codes_once_each()
    {
        var codes = GsCatalogue.Select(t => t.Code).ToArray();

        codes.Should().BeEquivalentTo(ExpectedCodes);
        codes.Should().OnlyHaveUniqueItems();
        codes.Should().NotContain(["X", "O", "U10", "U15"]);
    }

    [Fact]
    public void P5_the_class_labels_itself_as_GliderScore_club_practice_and_has_one_preliminary_phase()
    {
        var definition = Gs;

        definition.FaiDesignation.Should().Be("F3K");
        definition.Version.Should().Be("GliderScore F3K task table, NZ club practice (not NZMAA or FAI)");
        definition.Phases.Should().ContainSingle().Which.Type.Should().Be(PhaseType.Preliminary);
    }

    // ============================================================ invariant 6

    private static Competition CompetitionAdopting(ClassDefinition definition, int competitors)
    {
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "GliderScore F3K Draw", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15), "1.0.0",
            new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-abc123",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            },
            Now));
        foreach (var _ in Enumerable.Range(0, competitors))
            competition = competition.Apply(competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now).Value);
        return competition;
    }

    [Fact]
    public void P6_a_schedule_that_repeats_a_task_draws_in_the_order_named()
    {
        (from rounds in Gen.Int[2, 16]
         from field in Gen.Int[5, 20]
         from picks in Gen.Int[0, 1_000].Array[rounds]
         select (rounds, field, picks))
        .Sample(t =>
        {
            var definition = Gs;
            var codes = definition.Phases[0].Tasks.Select(c => c.Code).ToArray();
            var selection = t.picks.Select(p => codes[p % codes.Length]).ToArray();
            selection[1] = selection[0];

            definition.Phases[0].Rounds.RequireDistinctTaskPerRound.Should().BeFalse();

            var result = CompetitionAdopting(definition, t.field).DrawPhase(t.rounds, [.. selection], Now);

            result.IsSuccess.Should().BeTrue(result.Code);
            result.Value.Rounds.Select(r => r.TaskRounds[0].TaskRef).Should().Equal(selection);
        });
    }

    // ============================================================ invariant 8

    [Fact]
    public void P8_the_class_passes_the_adoption_checks_and_the_ingestion_limits()
    {
        var definition = Gs;

        ClassDefinitionValidation.Validate(definition).Should().BeEmpty();
        ClassDefinitionIngestion.CheckLimits(definition).Should().BeEmpty();
    }

    [Fact]
    public void P8_the_class_json_round_trips_byte_for_byte()
    {
        var canonical = JsonSerializer.Serialize(Gs, SoarscoreJson.Canonical);

        var reread = JsonSerializer.Deserialize<ClassDefinition>(canonical, SoarscoreJson.Ingestion);

        JsonSerializer.Serialize(reread, SoarscoreJson.Canonical).Should().Be(canonical);
    }

    [Fact]
    public void P8_the_corpus_holds_twenty_three_classes_with_the_GliderScore_class_after_85d_and_before_86()
    {
        var names = Corpus.All.Select(c => c.FileName).ToArray();

        Corpus.ExpectedCount.Should().Be(23);
        names.Should().HaveCount(23);
        var index = Array.IndexOf(names, "85e-nz-f3k-gliderscore");
        index.Should().BeGreaterThan(Array.IndexOf(names, "85d-nz-f5k-ndc"));
        index.Should().BeLessThan(Array.IndexOf(names, "86-nz-x5j"));
        JsonSerializer.Serialize(Corpus.All[index].Definition, SoarscoreJson.Canonical)
            .Should().Be(JsonSerializer.Serialize(Gs, SoarscoreJson.Canonical));
    }
}
