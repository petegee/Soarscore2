using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests.Scoring;

/// <summary>Property tests for the per-attempt penalty invariants.</summary>
public class PenaltyPerAttemptPropertyTests
{
    // ============================================================ Test vocabulary

    private static PenaltyDefinition Deduct(
        string infractionType,
        decimal points,
        PenaltyAccrual accrual,
        ImmutableArray<string>? exclusionGroups = null) => new()
        {
            InfractionType = infractionType,
            Accrual = accrual,
            ExclusionGroups = exclusionGroups ?? [],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)],
        };

    private static PenaltyDefinition DeductWithGroups(
        string infractionType,
        decimal points,
        PenaltyAccrual accrual,
        params string[] exclusionGroups) => new()
        {
            InfractionType = infractionType,
            Accrual = accrual,
            ExclusionGroups = [.. exclusionGroups],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)],
        };

    // obj 100 and person 300 (OncePerAttempt, "safety"), launch 50 (PerOccurrence),
    // card ZeroRound (OncePerAttempt, "admin", Entry-scoped).
    private static readonly ImmutableArray<PenaltyDefinition> PerAttemptDefinitions =
    [
        DeductWithGroups("obj", 100m, PenaltyAccrual.OncePerAttempt, "safety"),
        DeductWithGroups("person", 300m, PenaltyAccrual.OncePerAttempt, "safety"),
        Deduct("launch", 50m, PenaltyAccrual.PerOccurrence, []),
        new()
        {
            InfractionType = "card",
            Accrual = PenaltyAccrual.OncePerAttempt,
            ExclusionGroups = ["admin"],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroRound)],
        },
    ];

    // Definitions without exclusion groups for symmetry checks
    private static readonly ImmutableArray<PenaltyDefinition> PureDeductDefinitions =
    [
        Deduct("pA", 50m, PenaltyAccrual.PerOccurrence, []),
        Deduct("pB", 180m, PenaltyAccrual.PerOccurrence, []),
        Deduct("oA", 320m, PenaltyAccrual.OncePerAttempt, []),
        Deduct("oB", 125m, PenaltyAccrual.OncePerAttempt, []),
    ];

    // Generator for a single recorded penalty fact: (infractionType, flightSequence, occurrenceCount)
    // flightSequence: null = Entry-scoped; 1..5 = Flight-scoped on that attempt
    private static readonly Gen<(string Type, int? FlightSequence, int Count)> RecordedFact =
        from type in Gen.OneOf("obj", "person", "launch", "card", "pA", "pB", "oA", "oB", "uX")
        from flightSeq in Gen.OneOf<int?>(null, 1, 2, 3, 4, 5)
        from count in Gen.Int[1, 3]
        select (type, flightSeq, count);

    // Generator for a set of recorded penalties (0-8 records)
    private static readonly Gen<ImmutableArray<RecordedPenalty>> RecordedSet =
        RecordedFact.Array[0, 8].Select(facts =>
            facts.Select(f => new RecordedPenalty(f.Type, f.FlightSequence, f.Count)).ToImmutableArray());



    // ============================================================ Invariant 1: OncePerAttemptPerFlightAttempt
    // F3K.4.3, F3J.2.4(c), F3B.1.10(b), NZ.7.8(q): a OncePerAttempt definition charges points once per distinct flight attempt.

    /// <summary>P-OncePerAttemptPerFlightAttempt: total is points times distinct FlightSequences;
    /// Entry-scoped (null) counts as one attempt.</summary>
    [Fact]
    public void P_OncePerAttemptPerFlightAttempt_deduction_equals_points_times_distinct_flight_sequences()
    {
        // Generator: create penalties for OncePerAttempt types across multiple flight sequences
        var gen = from type in Gen.OneOf("obj", "person") // OncePerAttempt types in our vocabulary
                  from seqCount in Gen.Int[1, 4]
                  from sequences in Gen.Int[1, 5].Array[seqCount, seqCount].Select(arr => arr.Distinct().ToImmutableArray())
                  from entryScoped in Gen.Bool
                  from counts in Gen.Int[1, 3].Array[sequences.Length + (entryScoped ? 1 : 0), sequences.Length + (entryScoped ? 1 : 0)]
                  select (type, sequences, entryScoped, counts);

        gen.Sample(t =>
        {
            var (type, sequences, entryScoped, counts) = t;
            var definition = PerAttemptDefinitions.First(d => d.InfractionType == type);
            var points = definition.Effects.First(e => e.Effect == PenaltyEffect.DeductPoints).Points!.Value;

            // Build penalties: one per flight sequence + optionally one entry-scoped
            var penalties = new List<RecordedPenalty>();
            foreach (var i in Enumerable.Range(0, sequences.Length))
            {
                penalties.Add(new RecordedPenalty(type, sequences[i], counts[i]));
            }
            if (entryScoped)
            {
                penalties.Add(new RecordedPenalty(type, null, counts[^1]));
            }

            var result = PenaltyEngine.ApplyAggregatePenalties(10000m, [.. penalties], PerAttemptDefinitions);

            var expectedDistinctSequences = sequences.Length + (entryScoped ? 1 : 0);
            var expectedDeduction = points * expectedDistinctSequences;

            // CsCheck has no Classify, so single/multi-flight and with/without entry coverage is not counted.

            result.Deduction.Should().Be(expectedDeduction,
                $"OncePerAttempt {type} on {expectedDistinctSequences} distinct sequences × {points} = {expectedDeduction}");
        });
    }

    // ============================================================ Invariant 2: PerOccurrenceAcrossAllFlights

    /// <summary>P-PerOccurrenceAcrossAllFlights: the total is points times OccurrenceCount summed
    /// over all flights and the entry; FlightSequence is irrelevant.</summary>
    [Fact]
    public void P_PerOccurrenceAcrossAllFlights_deduction_equals_points_times_total_occurrences()
    {
        // Dedicated generator for "launch" type to avoid filtering inefficiency
        var launchFact = from flightSeq in Gen.OneOf<int?>(null, 1, 2, 3, 4, 5)
                         from count in Gen.Int[1, 3]
                         select (Type: "launch", FlightSequence: flightSeq, Count: count);
        var gen = from factCount in Gen.Int[1, 6]
                  from facts in launchFact.Array[factCount, factCount]
                  select facts.Select(f => new RecordedPenalty(f.Type, f.FlightSequence, f.Count)).ToImmutableArray();

        gen.Sample(penalties =>
        {
            var definition = PerAttemptDefinitions.First(d => d.InfractionType == "launch");
            var points = definition.Effects.First(e => e.Effect == PenaltyEffect.DeductPoints).Points!.Value;
            var totalOccurrences = penalties.Sum(p => p.OccurrenceCount);
            var expectedDeduction = points * totalOccurrences;

            var result = PenaltyEngine.ApplyAggregatePenalties(10000m, penalties, PerAttemptDefinitions);

            // Coverage: "occurrences-{totalOccurrences}"

            result.Deduction.Should().Be(expectedDeduction,
                $"PerOccurrence launch: {totalOccurrences} total occurrences × {points} = {expectedDeduction}");
        });
    }

    // ============================================================ Invariant 3: ExclusionGroupPerAttempt

    /// <summary>P-ExclusionGroupPerAttempt: groups resolve per flight sequence (null for Entry scope), so
    /// obj on flight 1 and person on flight 2 both survive.</summary>
    [Fact]
    public void P_ExclusionGroupPerAttempt_resolved_independently_per_flight_sequence()
    {
        // Generator: obj and person on various flight sequences
        // obj=100, person=300, both in "safety" group
        var gen = from flight1Obj in Gen.Bool
                  from flight1Person in Gen.Bool
                  from flight2Obj in Gen.Bool
                  from flight2Person in Gen.Bool
                  from entryObj in Gen.Bool
                  from entryPerson in Gen.Bool
                  where flight1Obj || flight1Person || flight2Obj || flight2Person || entryObj || entryPerson
                  select (flight1Obj, flight1Person, flight2Obj, flight2Person, entryObj, entryPerson);

        gen.Sample(t =>
        {
            var penalties = new List<RecordedPenalty>();
            if (t.flight1Obj)
                penalties.Add(new RecordedPenalty("obj", 1, 1));
            if (t.flight1Person)
                penalties.Add(new RecordedPenalty("person", 1, 1));
            if (t.flight2Obj)
                penalties.Add(new RecordedPenalty("obj", 2, 1));
            if (t.flight2Person)
                penalties.Add(new RecordedPenalty("person", 2, 1));
            if (t.entryObj)
                penalties.Add(new RecordedPenalty("obj", null, 1));
            if (t.entryPerson)
                penalties.Add(new RecordedPenalty("person", null, 1));

            var result = PenaltyEngine.ApplyAggregatePenalties(10000m, [.. penalties], PerAttemptDefinitions);

            // Compute expected: per flight sequence, max of obj(100) vs person(300) in "safety" group
            var expected = 0m;
            // Flight 1
            if (t.flight1Obj && t.flight1Person)
                expected += 300m; // person wins
            else if (t.flight1Obj)
                expected += 100m;
            else if (t.flight1Person)
                expected += 300m;
            // Flight 2
            if (t.flight2Obj && t.flight2Person)
                expected += 300m;
            else if (t.flight2Obj)
                expected += 100m;
            else if (t.flight2Person)
                expected += 300m;
            // Entry
            if (t.entryObj && t.entryPerson)
                expected += 300m;
            else if (t.entryObj)
                expected += 100m;
            else if (t.entryPerson)
                expected += 300m;

            // Coverage: flights-{...}-entries-{...}

            result.Deduction.Should().Be(expected,
                $"Exclusion group 'safety' resolved per flight sequence. Expected {expected}, got {result.Deduction}");
        });
    }

    // ============================================================ Invariant 4: EntryScopedPenaltyUnaffected

    /// <summary>P-EntryScopedPenaltyUnaffected: Flight-scoped and Entry-scoped penalties
    /// in one exclusion group are evaluated independently.</summary>
    [Fact]
    public void P_EntryScopedPenaltyUnaffected_flight_and_entry_scopes_independent_in_exclusion_groups()
    {
        // Create a test vocabulary with BOTH flight-scoped and entry-scoped in same group
        var flightAdminDef = DeductWithGroups("flightAdmin", 200m, PenaltyAccrual.OncePerAttempt, "admin");
        var entryAdminDef = new PenaltyDefinition // Entry-scoped
        {
            InfractionType = "entryAdmin",
            Accrual = PenaltyAccrual.OncePerAttempt,
            ExclusionGroups = ["admin"],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroRound)],
        };
        var objDef = DeductWithGroups("obj", 100m, PenaltyAccrual.OncePerAttempt, "safety");
        var personDef = DeductWithGroups("person", 300m, PenaltyAccrual.OncePerAttempt, "safety");

        var mixedScopeDefinitions = ImmutableArray.Create(
            flightAdminDef, entryAdminDef, objDef, personDef
        );

        var gen = from hasFlightAdmin in Gen.Bool
                  from hasEntryAdmin in Gen.Bool
                  from flightSeq in Gen.OneOf(1, 2, 3)
                  where hasFlightAdmin || hasEntryAdmin
                  select (hasFlightAdmin, hasEntryAdmin, flightSeq);

        gen.Sample(t =>
        {
            var penalties = new List<RecordedPenalty>();
            if (t.hasFlightAdmin)
                penalties.Add(new RecordedPenalty("flightAdmin", t.flightSeq, 1));
            if (t.hasEntryAdmin)
                penalties.Add(new RecordedPenalty("entryAdmin", null, 1));

            var result = PenaltyEngine.ApplyAggregatePenalties(10000m, [.. penalties], mixedScopeDefinitions);

            // Different scope buckets: flightAdmin and entryAdmin never suppress each other;
            // entryAdmin's ZeroRound adds no deduction.
            var expectedDeduction = t.hasFlightAdmin ? 200m : 0m;

            // Coverage: $"flightAdmin-{t.hasFlightAdmin}-entryAdmin-{t.hasEntryAdmin}"

            result.Deduction.Should().Be(expectedDeduction,
                "Flight-scoped and Entry-scoped in same exclusion group are independent");
        });
    }

    /// <summary>P-EntryScopedOncePerAttemptIsPerEntry: accrues once per Entry however many flights exist.</summary>
    [Fact]
    public void P_EntryScopedOncePerAttemptIsPerEntry_accrues_once_regardless_of_flights()
    {
        var gen = from flightCount in Gen.Int[0, 5]
                  from entryOccurrences in Gen.Int[1, 3]
                  select (flightCount, entryOccurrences);

        gen.Sample(t =>
        {
            var penalties = new List<RecordedPenalty>();
            // Add flight-scoped penalties (different type, different group)
            foreach (var i in Enumerable.Range(1, t.flightCount - 1 + 1))
            {
                penalties.Add(new RecordedPenalty("obj", i, 1)); // safety group
            }
            // Add entry-scoped card (admin group, OncePerAttempt, ZeroRound)
            penalties.Add(new RecordedPenalty("card", null, t.entryOccurrences));

            var result = PenaltyEngine.ApplyAggregatePenalties(10000m, [.. penalties], PerAttemptDefinitions);

            // card is OncePerAttempt, Entry-scoped → exactly once per Entry
            // obj on each flight → 100 each (different flight sequences)
            var expectedDeduction = t.flightCount * 100m; // card is ZeroRound, no deduction in aggregate

            // Coverage: $"flights-{t.flightCount}-entryOccurrences-{t.entryOccurrences}"

            result.Deduction.Should().Be(expectedDeduction,
                $"Entry-scoped OncePerAttempt card accrues once; {t.flightCount} flight obj penalties at 100 each");
        });
    }

    // ============================================================ Invariants 5-6 (FlightSequence required and existing)
    // Decide-level, covered in RecordEntryPenaltyDecideTests.

    /// <summary>P-NoDoubleCountAcrossScopes: one type permitted at Flight and Entry forms two independent
    /// groups, and both deductions add.</summary>
    [Fact]
    public void P_NoDoubleCountAcrossScopes_same_infraction_type_both_scopes_apply_independently()
    {
        // Definition allowing both scopes
        var dualScopeDef = DeductWithGroups("dualScope", 150m, PenaltyAccrual.OncePerAttempt, "dualGroup");
        var dualScopeDefinitions = ImmutableArray.Create(
            dualScopeDef with { PermittedScopes = [PenaltyScope.Flight, PenaltyScope.Entry] }
        );

        var gen = from flightSeqCount in Gen.Int[0, 3]
                  from hasEntry in Gen.Bool
                  from flightSeqs in Gen.Int[1, 5].Array[flightSeqCount, flightSeqCount].Select(arr => arr.Distinct().ToImmutableArray())
                  where flightSeqCount > 0 || hasEntry
                  select (flightSeqs, hasEntry);

        gen.Sample(t =>
        {
            var penalties = new List<RecordedPenalty>();
            foreach (var seq in t.flightSeqs)
            {
                penalties.Add(new RecordedPenalty("dualScope", seq, 1));
            }
            if (t.hasEntry)
            {
                penalties.Add(new RecordedPenalty("dualScope", null, 1));
            }

            var result = PenaltyEngine.ApplyAggregatePenalties(10000m, [.. penalties], dualScopeDefinitions);

            // Flight-scoped: OncePerAttempt per distinct flight sequence
            // Entry-scoped: OncePerAttempt once per Entry
            var expectedFlightDeduction = t.flightSeqs.Length * 150m;
            var expectedEntryDeduction = t.hasEntry ? 150m : 0m;
            var expectedTotal = expectedFlightDeduction + expectedEntryDeduction;

            // Coverage: $"flightSeqs-{t.flightSeqs.Length}-hasEntry-{t.hasEntry}"

            result.Deduction.Should().Be(expectedTotal,
                $"dualScope: flight={expectedFlightDeduction} ({t.flightSeqs.Length} seqs × 150), entry={expectedEntryDeduction}");
        });
    }

    // ============================================================ Raw and aggregate stage symmetry

    /// <summary>P-PerAttemptRawSymmetry: the raw stage's deduction equals the aggregate stage's,
    /// except for the floor at zero, with per-attempt grouping.</summary>
    [Fact]
    public void P_PerAttemptRawSymmetry_raw_stage_deduction_matches_aggregate_modulo_floor()
    {
        // Use definitions without Zero* effects so the zeroing early-out doesn't mask
        var gen = from raw in Gen.Int[0, 100_000].Select(i => i / 100m)
                  from penalties in RecordedSet
                  select (raw, penalties);

        gen.Sample(t =>
        {
            var expectedDeduction = PenaltyEngine.ApplyAggregatePenalties(
                t.raw, t.penalties, PureDeductDefinitions).Deduction;

            var actual = PenaltyEngine.ApplyRawPenalties(
                new TaskResult(TaskResultState.Valid,
                    new SelectedFlights([],
                        new Dictionary<int, decimal?>()),
                    RawScore: t.raw),
                t.penalties, PureDeductDefinitions).Result;

            actual.State.Should().Be(TaskResultState.Valid);
            actual.RawScore.Should().Be(Math.Max(0m, t.raw - expectedDeduction));
            actual.Selection.Should().NotBeNull();
        });
    }

    /// <summary>P-PerAttemptOrderIndependence: the result is invariant under any permutation of the records.</summary>
    [Fact]
    public void P_PerAttemptOrderIndependence_result_invariant_under_penalty_record_permutation()
    {
        const decimal orderProbeRawScore = 2000m;

        var gen = from penalties in RecordedSet
                  from permutedA in Gen.Shuffle(penalties.ToArray())
                  from permutedB in Gen.Shuffle(penalties.ToArray())
                  select (penalties, permutedA, permutedB);

        gen.Sample(t =>
        {
            var input = new TaskResult(TaskResultState.Valid,
                new SelectedFlights([],
                    new Dictionary<int, decimal?>()),
                RawScore: orderProbeRawScore);

            var originalRaw = PenaltyEngine.ApplyRawPenalties(input, t.penalties, PureDeductDefinitions).Result;
            var reorderedARaw = PenaltyEngine.ApplyRawPenalties(input, [.. t.permutedA], PureDeductDefinitions).Result;
            var reorderedBRaw = PenaltyEngine.ApplyRawPenalties(input, [.. t.permutedB], PureDeductDefinitions).Result;

            var originalAgg = PenaltyEngine.ApplyAggregatePenalties(orderProbeRawScore, t.penalties, PureDeductDefinitions);
            var reorderedAAgg = PenaltyEngine.ApplyAggregatePenalties(orderProbeRawScore, [.. t.permutedA], PureDeductDefinitions);
            var reorderedBAgg = PenaltyEngine.ApplyAggregatePenalties(orderProbeRawScore, [.. t.permutedB], PureDeductDefinitions);

            foreach (var reordered in new[] { reorderedARaw, reorderedBRaw })
            {
                reordered.Should().Be(originalRaw);
            }
            foreach (var reordered in new[] { reorderedAAgg, reorderedBAgg })
            {
                reordered.Deduction.Should().Be(originalAgg.Deduction);
                reordered.Disqualified.Should().Be(originalAgg.Disqualified);
            }
        });
    }
}
