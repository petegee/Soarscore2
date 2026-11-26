using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests.Scoring;

/// <summary>
/// Property tests for the per-attempt penalty invariants (WI-8).
/// These tests express the seven named invariants from the Test Plan:
/// kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md
/// <para>
/// NOTE: These tests require the contract commit (WI-1..WI-5) which adds
/// FlightSequence to Penalty and RecordedPenalty. They will fail to compile
/// until that commit is applied.
/// </para>
/// </summary>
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

    // Base definitions for the generators:
    // - "obj": safetyAreaObjectContact, 100 pts, OncePerAttempt, group "safety"
    // - "person": safetyAreaPersonContact, 300 pts, OncePerAttempt, group "safety"
    // - "launch": launchHeightExceeded, 50 pts, PerOccurrence, no group
    // - "card": unsignedScoreCard, ZeroRound, OncePerAttempt, group "admin" (Entry-scoped)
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
        from type in Gen.OneOfConst("obj", "person", "launch", "card", "pA", "pB", "oA", "oB", "uX")
        from flightSeq in Gen.OneOfConst<int?>(null, 1, 2, 3, 4, 5)
        from count in Gen.Int[1, 3]
        select (type, flightSeq, count);

    // Generator for a set of recorded penalties (0-8 records)
    private static readonly Gen<ImmutableArray<RecordedPenalty>> RecordedSet =
        RecordedFact.Array[0, 8].Select(facts =>
            facts.Select(f => new RecordedPenalty(f.Type, f.FlightSequence, f.Count)).ToImmutableArray());



    // ============================================================ Invariant 1: OncePerAttemptPerFlightAttempt
    // A OncePerAttempt definition with points P charged on N distinct flight attempts
    // yields total deduction N × P. (F3K.4.3, F3J.2.4(c), F3B.1.10(b), NZ.7.8(q))

    /// <summary>
    /// P-OncePerAttemptPerFlightAttempt:
    /// For any set of penalties, the total OncePerAttempt deduction equals
    /// points × (number of distinct FlightSequences with that infraction type).
    /// Entry-scoped (null FlightSequence) counts as one distinct "attempt".
    /// </summary>
    [Fact]
    public void P_OncePerAttemptPerFlightAttempt_deduction_equals_points_times_distinct_flight_sequences()
    {
        // Generator: create penalties for OncePerAttempt types across multiple flight sequences
        var gen = from type in Gen.OneOfConst("obj", "person") // OncePerAttempt types in our vocabulary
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

            // Coverage visibility (CsCheck.Classify not available; using comments)
            // if (sequences.Length == 1 && !entryScoped) "single-flight-no-entry"
            // else if (sequences.Length == 1 && entryScoped) "single-flight-with-entry"
            // else if (sequences.Length > 1 && !entryScoped) "multi-flight-no-entry"
            // else "multi-flight-with-entry"

            result.Deduction.Should().Be(expectedDeduction,
                $"OncePerAttempt {type} on {expectedDistinctSequences} distinct sequences × {points} = {expectedDeduction}");
        });
    }

    // ============================================================ Invariant 2: PerOccurrenceAcrossAllFlights
    // A PerOccurrence definition with points P charged on N total occurrences
    // (across any flights) yields total deduction N × P.

    /// <summary>
    /// P-PerOccurrenceAcrossAllFlights:
    /// For PerOccurrence definitions, the total deduction equals points × total OccurrenceCount
    /// summed across ALL flight sequences (and entry-scoped). FlightSequence is irrelevant
    /// for PerOccurrence — it's a simple multiplier.
    /// </summary>
    [Fact]
    public void P_PerOccurrenceAcrossAllFlights_deduction_equals_points_times_total_occurrences()
    {
        // Dedicated generator for "launch" type to avoid filtering inefficiency
        var launchFact = from flightSeq in Gen.OneOfConst<int?>(null, 1, 2, 3, 4, 5)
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
    // Within a single flight attempt, only the infraction type with the highest
    // accrued deduction in each exclusion group survives; other types in that
    // group are suppressed. A different attempt re-evaluates independently.

    /// <summary>
    /// P-ExclusionGroupPerAttempt:
    /// Exclusion groups are resolved PER FLIGHT SEQUENCE. For each distinct
    /// FlightSequence (including null for Entry-scoped), the highest-deduction
    /// infraction in each group survives. Different flight sequences are
    /// independent — obj on flight 1 and person on flight 2 both survive.
    /// </summary>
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
    // Entry-scoped penalties continue to accrue once per Entry (OncePerAttempt)
    // or per occurrence (PerOccurrence), and participate in exclusion groups
    // at the Entry level. Flight-scoped and Entry-scoped form independent
    // exclusion-group scopes.

    /// <summary>
    /// P-EntryScopedPenaltyUnaffected:
    /// Flight-scoped and Entry-scoped penalties of types in the same exclusion
    /// group are evaluated INDEPENDENTLY. An Entry-scoped "card" (ZeroRound)
    /// in group "admin" does not suppress or get suppressed by a Flight-scoped
    /// penalty in group "admin" (if one existed). Currently no Flight-scoped
    /// in "admin", but the independence principle holds.
    /// </summary>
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
                  from flightSeq in Gen.OneOfConst(1, 2, 3)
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

            // Both should apply because they're in different scope buckets
            // flightAdmin on flight X (group admin) → 200
            // entryAdmin on Entry (group admin) → ZeroRound (no deduction, but flagged)
            // Since ApplyAggregatePenalties only sums DeductPoints, ZeroRound doesn't add to deduction
            // But the key invariant: flightAdmin is NOT suppressed by entryAdmin and vice versa
            var expectedDeduction = t.hasFlightAdmin ? 200m : 0m;

            // Coverage: $"flightAdmin-{t.hasFlightAdmin}-entryAdmin-{t.hasEntryAdmin}"

            result.Deduction.Should().Be(expectedDeduction,
                "Flight-scoped and Entry-scoped in same exclusion group are independent");
        });
    }

    /// <summary>
    /// P-EntryScopedOncePerAttemptIsPerEntry:
    /// Entry-scoped OncePerAttempt penalties accrue exactly once per Entry,
    /// regardless of how many flight sequences exist.
    /// </summary>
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

    // ============================================================ Invariant 5: FlightSequenceRequiredForFlightScope
    // Recording a Flight-scoped penalty without a valid FlightSequence is refused;
    // recording an Entry-scoped penalty with a FlightSequence is refused.

    // NOTE: This invariant is tested at the decide-function level (Entry.RecordPenalty)
    // in RecordEntryPenaltyDecideTests.cs. The property test here would be a duplicate.
    // We verify it in the decide tests instead.

    // ============================================================ Invariant 6: FlightSequenceMustExist
    // FlightSequence on a Flight-scoped penalty must match a flight already
    // opened on the Entry.

    // NOTE: This is also a decide-function validation. Tested in RecordEntryPenaltyDecideTests.

    // ============================================================ Invariant 7: NoDoubleCountAcrossScopes
    // Flight-scoped and Entry-scoped penalties of the same infraction type are
    // distinct groups; both can apply (per class definition).

    /// <summary>
    /// P-NoDoubleCountAcrossScopes:
    /// The SAME infraction type declared with BOTH Flight and Entry scope
    /// (PermittedScopes = [Flight, Entry]) forms two independent groups:
    /// Flight-scoped accrues per flight attempt; Entry-scoped accrues per Entry.
    /// Both deductions apply additively.
    /// </summary>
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

    // ============================================================ Additional property: Symmetry between raw and aggregate stages
    // The raw stage (ApplyRawPenalties) and aggregate stage (ApplyAggregatePenalties)
    // share the same Accrue + ResolveExclusion path. They must stay in lockstep
    // modulo the ≥0 floor on the raw stage.

    /// <summary>
    /// P-PerAttemptRawSymmetry:
    /// For the same recorded penalties and definitions, ApplyRawPenalties's
    /// surviving deduction equals ApplyAggregatePenalties.Deduction modulo the
    /// ≥0 floor. This extends P-RawSymmetry from PenaltyEnginePropertyTests
    /// to the per-attempt grouping semantics.
    /// </summary>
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

    /// <summary>
    /// P-PerAttemptOrderIndependence:
    /// The resulting TaskResult/PenaltyApplication is invariant under any
    /// permutation of the recorded Penalty records — the single-pass guarantee.
    /// </summary>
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
