using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// Black-box sociable tests for PenaltyEngine (WI-6).
/// Tests raw-score penalties (ZeroFlight, ZeroRound, ZeroTask), aggregate
/// penalties (DeductPoints, Disqualify), exclusion-group suppression,
/// accrual, and single-pass semantics.
/// </summary>
public class PenaltyEngineTests
{
    // ------------------------------------------------------ ZeroFlight

    [Fact]
    public void ZeroFlight_penalty_zeroes_result()
    {
        var penalties = new[] { new RecordedPenalty("motorRestart", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "motorRestart",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight)] },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.NoResult);
        applied.RawScore.Should().Be(0m);
        applied.Selection.Should().BeNull();
    }

    // ------------------------------------------------------ No raw penalties

    [Fact]
    public void No_raw_penalties_returns_result_unchanged()
    {
        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(
            result, [],
            []).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(500m);
    }

    // ------------------------------------------------------ DeductPoints

    [Fact]
    public void DeductPoints_reduces_aggregate_score()
    {
        var penalties = new[] { new RecordedPenalty("safetyViolation", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "safetyViolation",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)] },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Deduction.Should().Be(300m);
        result.Disqualified.Should().BeFalse();
    }

    // ------------------------------------------------------ Disqualify

    [Fact]
    public void Disqualify_effect_flags_competitor()
    {
        var penalties = new[] { new RecordedPenalty("grossMisconduct", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "grossMisconduct",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.Disqualify)] },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Disqualified.Should().BeTrue();
        result.Deduction.Should().Be(0m);
    }

    // ------------------------------------------------------ PerOccurrence accrual

    [Fact]
    public void PerOccurrence_multiplies_by_occurrence_count()
    {
        var penalties = new[] { new RecordedPenalty("crossing", null, 2) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "crossing",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Deduction.Should().Be(200m); // 2 × 100
    }

    // ------------------------------------------------------ Exclusion group suppression

    [Fact]
    public void Exclusion_group_only_largest_survives()
    {
        // safetyGroup: contact(100) and personContact(300) → only 300 applied
        var penalties = new[]
        {
            new RecordedPenalty("objectContact", null, 1),
            new RecordedPenalty("personContact", null, 1),
        }.ToImmutableArray();

        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "objectContact",
                ExclusionGroups = ["safetyGroup"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
            new PenaltyDefinition
            {
                InfractionType = "personContact",
                ExclusionGroups = ["safetyGroup"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)],
            },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Deduction.Should().Be(300m);
    }

    // ------------------------------------------------------ Single-pass suppression

    [Fact]
    public void Single_pass_suppression_is_order_independent()
    {
        // A in [X], B in [X, Y], C in [Y]. A=500, B=300, C=400.
        // X group: A(500) > B(300) → B suppressed in X
        // Y group: B(suppressed) vs C(400) → C wins.
        // Survivors: A(500) + C(400) = 900
        var penalties = new[]
        {
            new RecordedPenalty("a", null, 1),
            new RecordedPenalty("b", null, 1),
            new RecordedPenalty("c", null, 1),
        }.ToImmutableArray();

        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "a",
                ExclusionGroups = ["X"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 500)],
            },
            new PenaltyDefinition
            {
                InfractionType = "b",
                ExclusionGroups = ["X", "Y"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)],
            },
            new PenaltyDefinition
            {
                InfractionType = "c",
                ExclusionGroups = ["Y"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 400)],
            },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        // A=500 (survives), C=400 (survives, B suppressed in Y), B=300 (suppressed)
        result.Deduction.Should().Be(900m);
    }

    // ------------------------------------------------------ Both effects in one penalty

    [Fact]
    public void Penalty_with_both_raw_and_aggregate_effects_applies_both()
    {
        // F3B.2.2 p: nonConformingWinch → ZeroFlight AND DeductPoints 1000
        var penalties = new[] { new RecordedPenalty("nonConformingWinch", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "nonConformingWinch",
                Effects =
                [
                    new PenaltyEffectSpec(PenaltyEffect.ZeroFlight),
                    new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000),
                ],
            },
        }.ToImmutableArray();

        // Raw stage
        var taskResult = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var raw = PenaltyEngine.ApplyRawPenalties(taskResult, penalties, definitions).Result;
        raw.State.Should().Be(TaskResultState.NoResult);
        raw.RawScore.Should().Be(0m);

        // Aggregate stage
        var agg = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);
        agg.Deduction.Should().Be(1000m);
        agg.Disqualified.Should().BeFalse();
    }

    // ------------------------------------------------------ Untracked penalty

    [Fact]
    public void Penalty_not_in_definitions_is_ignored()
    {
        var penalties = new[] { new RecordedPenalty("unknown", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "known",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)] },
        }.ToImmutableArray();

        var result = PenaltyEngine.ApplyAggregatePenalties(1000m, penalties, definitions);

        result.Deduction.Should().Be(0m);
        result.Disqualified.Should().BeFalse();
    }

    // --------------------- Entry-scoped DeductPoints at the raw stage
    //
    // WI-2 pins the D1 wiring landed by WI-1:
    // kanban/completed/entry-scoped-deduct-points-penalties-inert.md#wi-2.
    // Flight/Entry-scoped DeductPoints effects now act at the task-round stage,
    // with accrual and exclusion-group semantics identical to the aggregate
    // stage (shared Accrue path, D2).
    //
    // Behavioural-refactor guard (WI-2 last bullet): every aggregate-stage test
    // above stays green unmodified through the extraction — nothing here
    // replaces them.

    [Fact]
    public void DeductPoints_at_raw_stage_accrues_per_occurrence_per_record()
    {
        // Mirrors how GetEntryPenalties groups by infraction type: two records
        // of the same type, each OccurrenceCount 2, accruing through ONE
        // definition instance → 100×2 + 100×2 = 400.
        var penalties = new[]
        {
            new RecordedPenalty("lateLanding", null, 2),
            new RecordedPenalty("lateLanding", null, 2),
        }.ToImmutableArray();

        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "lateLanding",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(100m); // 500 − 400
    }

    [Fact]
    public void OncePerAttempt_at_raw_stage_ignores_occurrence_count()
    {
        var penalties = new[] { new RecordedPenalty("x", null, 3) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "x",
                Accrual = PenaltyAccrual.OncePerAttempt,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 50)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(450m); // exactly 50, regardless of count 3
    }

    [Fact]
    public void Exclusion_group_only_largest_survives_at_raw_stage()
    {
        // Same shape as the aggregate test above: safetyGroup holds
        // objectContact(100) and personContact(300); only 300 is subtracted.
        var penalties = new[]
        {
            new RecordedPenalty("objectContact", null, 1),
            new RecordedPenalty("personContact", null, 1),
        }.ToImmutableArray();

        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "objectContact",
                ExclusionGroups = ["safetyGroup"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
            new PenaltyDefinition
            {
                InfractionType = "personContact",
                ExclusionGroups = ["safetyGroup"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(200m); // 500 − 300
    }

    [Fact]
    public void Zeroing_effect_wins_over_deduction_in_one_definition_at_raw_stage()
    {
        // D3: zero-dominance early-out beats any accrued deduction.
        var penalties = new[] { new RecordedPenalty("grossMisconduct", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "grossMisconduct",
                Effects =
                [
                    new PenaltyEffectSpec(PenaltyEffect.ZeroFlight),
                    new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000),
                ],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.NoResult);
        applied.RawScore.Should().Be(0m);
        applied.Selection.Should().BeNull();
    }

    [Fact]
    public void Deduction_pushing_raw_negative_floors_at_zero()
    {
        // D4: a deducted HigherIsBetter raw never goes below zero (FAI General
        // §6 / C.19 analogue) — state stays Valid, Selection untouched.
        var penalties = new[] { new RecordedPenalty("crossing", null, 2) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "crossing",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 300)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(0m); // max(0, 500 − 600)
        applied.Selection.Should().NotBeNull();
    }

    [Fact]
    public void Pure_deduct_penalty_keeps_state_valid_and_selection_intact()
    {
        var penalties = new[] { new RecordedPenalty("lateLanding", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "lateLanding",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
        }.ToImmutableArray();

        var selection = new SelectedFlights([],
            new Dictionary<int, decimal?>());
        var result = new TaskResult(TaskResultState.Valid, selection, RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(400m);
        applied.Selection.Should().NotBeNull();
    }

    [Fact]
    public void NoResult_input_stays_untouched_even_with_matching_penalties()
    {
        // WI-1 guard: penalties have nothing valid left to act on when the
        // input already carries no result.
        var penalties = new[] { new RecordedPenalty("lateLanding", null, 2) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "lateLanding",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
            },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.NoResult,
            Selection: null,
            RawScore: 777m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions).Result;

        applied.State.Should().Be(TaskResultState.NoResult);
        applied.RawScore.Should().Be(777m); // returned unchanged, not floored
        applied.Selection.Should().BeNull();
    }

    // --------------------- Disqualify at the raw stage
    //
    // WI-3 pins the D-B1..D-B3 wiring landed by WI-2:
    // kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-3.
    // Every declared effect now acts at the task-round stage: DeductPoints
    // subtracts (parent D1, already pinned above), Disqualify sets the
    // RawPenaltyApplication flag carried out of the walk (D-B1/D-B2), and the
    // flag survives the Zero*-dominance early-out (D-B3).
    //
    // D-B4 pin (no engine change): every definition below is deliberately
    // non-grouped. A Disqualify-carrying definition can never join an
    // exclusion group — adoption check 16 admits only all-DeductPoints
    // definitions (ClassDefinitionValidation.CheckExclusionGroupsAreDeductOnly,
    // defect class-definition.check-16.exclusion-group-non-deduct-effect) — so
    // ResolveExclusion's suppression can never hide the flag; these tests
    // exercise the un-suppressible shape directly.

    [Fact]
    public void Pure_disqualify_at_raw_stage_flags_without_touching_the_score()
    {
        // D-B2: the flag is flag-only — state stays Valid and RawScore is
        // untouched (aggregate-stage Disqualify changes no arithmetic, so
        // entry-scoped does not either). Non-grouped definition, D-B4 above.
        var penalties = new[] { new RecordedPenalty("grossMisconduct", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "grossMisconduct",
                Effects = [new PenaltyEffectSpec(PenaltyEffect.Disqualify)] },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions);

        applied.Disqualified.Should().BeTrue();
        applied.Result.State.Should().Be(TaskResultState.Valid);
        applied.Result.RawScore.Should().Be(500m);
        applied.Result.Selection.Should().NotBeNull();
    }

    [Fact]
    public void DeductPoints_and_Disqualify_in_one_definition_reduces_and_flags()
    {
        // Parent D1 + D-B1: every declared effect acts at the stage that owns
        // the record — the deduction subtracts pre-normalisation AND the flag
        // is carried out of the same call
        // (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-3).
        // Non-grouped definition, D-B4 above.
        var penalties = new[] { new RecordedPenalty("unsafeLaunch", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "unsafeLaunch",
                Effects =
                [
                    new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 200),
                    new PenaltyEffectSpec(PenaltyEffect.Disqualify),
                ] },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions);

        applied.Disqualified.Should().BeTrue();
        applied.Result.State.Should().Be(TaskResultState.Valid);
        applied.Result.RawScore.Should().Be(300m); // 500 − 200, flag on top
        applied.Result.Selection.Should().NotBeNull();
    }

    [Fact]
    public void Zero_effect_and_Disqualify_in_one_definition_zeroes_and_flags()
    {
        // D-B3: the Disqualify accrual is computed BEFORE the Zero*-dominance
        // scan, so the early-out carries the flag — a ZeroFlight + Disqualify
        // definition yields NoResult AND the flag: both declared effects
        // acted. Non-grouped definition, D-B4 above.
        var penalties = new[] { new RecordedPenalty("grossMisconduct", null, 1) }.ToImmutableArray();
        var definitions = new[]
        {
            new PenaltyDefinition { InfractionType = "grossMisconduct",
                Effects =
                [
                    new PenaltyEffectSpec(PenaltyEffect.ZeroFlight),
                    new PenaltyEffectSpec(PenaltyEffect.Disqualify),
                ] },
        }.ToImmutableArray();

        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([],
                new Dictionary<int, decimal?>()),
            RawScore: 500m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, definitions);

        applied.Disqualified.Should().BeTrue();
        applied.Result.State.Should().Be(TaskResultState.NoResult);
        applied.Result.RawScore.Should().Be(0m);
        applied.Result.Selection.Should().BeNull();
    }

    // ================== Cross-group dominance boundary (CD-1..CD-5) ==========
    // kanban/completed/rem_penalty-cross-group-dominance-under-deducts.md:
    // the conjunctive suppression boundary, pinned per the owner's Option A
    // decision (2026-10-28) — a definition survives only if it is the chosen
    // winner in EVERY exclusion group it belongs to, so a definition dominated
    // in one group is suppressed from all of them and a group whose every
    // member is suppressed deducts 0. Example tests state the boundary's
    // arithmetic exactly; the property tests add generator visibility.

    private static PenaltyDefinition BoundaryDef(
        string infractionType, decimal points, params string[] exclusionGroups) => new()
        {
            InfractionType = infractionType,
            Accrual = PenaltyAccrual.PerOccurrence,
            ExclusionGroups = [.. exclusionGroups],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)],
        };

    private static TaskResult ValidRaw(decimal rawScore) => new(
        TaskResultState.Valid,
        new SelectedFlights([], new Dictionary<int, decimal?>()),
        RawScore: rawScore);

    // CD-1 worked example: groupA = {x, y}; groupB = {x, y, z}; x = y = 100,
    // z = 500. x wins groupA (tie-break, declared first) but loses groupB
    // strictly; y loses both. Conjunctive rule: both suppressed → groupA has
    // no survivor → groupA deducts 0 despite x and y being its largest
    // contributions. Total = 500 (z only), not 700.
    private static readonly ImmutableArray<PenaltyDefinition> StrictlyDominatedDefinitions =
    [
        BoundaryDef("xDominated", 100m, "groupA", "groupB"),
        BoundaryDef("yDominated", 100m, "groupA", "groupB"),
        BoundaryDef("zWinner", 500m, "groupB"),
    ];

    private static readonly ImmutableArray<RecordedPenalty> StrictlyDominatedPenalties =
    [
        new("xDominated", null, 1),
        new("yDominated", null, 1),
        new("zWinner", null, 1),
    ];

    // CD-2 tie geometry: tieGroup = {tieWinner, tieLoser} tie at 300
    // (tieWinner = 100 × 3 = 300; tieLoser = 300 × 1 = 300); the declaration
    // order tie-break gives tieGroup to tieWinner, so tieLoser — overlapGroup's
    // sole and largest member — is suppressed from BOTH groups and overlapGroup
    // deducts 0 despite tieLoser's 300. Total = 300 (tieWinner only), not 600.
    private static readonly ImmutableArray<PenaltyDefinition> TieInducedDefinitions =
    [
        BoundaryDef("tieWinner", 100m, "tieGroup"),
        BoundaryDef("tieLoser", 300m, "tieGroup", "overlapGroup"),
    ];

    private static readonly ImmutableArray<RecordedPenalty> TieInducedPenalties =
    [
        new("tieWinner", null, 3),
        new("tieLoser", null, 1),
    ];

    // Tie-break direction fixture (CD-3(c)/CD-5): tieGroup = {early, late} tie
    // at 300; overlapPair = {late, big}. The declaration-order tie-break gives
    // tieGroup to early; late fails overlapPair too (big = 400 outranks it) →
    // suppressed. Total = 700 (early 300 + big 400). Flipping the tie-break to
    // "later wins" would charge nothing from the tie pair (late fails
    // overlapPair on contribution, early loses tieGroup) → 400 — the
    // assertion pins the direction.
    private static readonly ImmutableArray<PenaltyDefinition> TieBreakDirectionDefinitions =
    [
        BoundaryDef("early", 300m, "tieGroup"),
        BoundaryDef("late", 300m, "tieGroup", "overlapPair"),
        BoundaryDef("big", 400m, "overlapPair"),
    ];

    private static readonly ImmutableArray<RecordedPenalty> TieBreakDirectionPenalties =
    [
        new("early", null, 1),
        new("late", null, 1),
        new("big", null, 1),
    ];

    private static List<ImmutableArray<RecordedPenalty>> Permutations(RecordedPenalty[] items)
    {
        var results = new List<ImmutableArray<RecordedPenalty>>();
        Permute(items, 0, results);
        return results;
    }

    private static void Permute(RecordedPenalty[] items, int index, List<ImmutableArray<RecordedPenalty>> results)
    {
        if (index == items.Length)
        {
            results.Add([.. items]);
            return;
        }
        foreach (var i in Enumerable.Range(index, items.Length - index))
        {
            (items[index], items[i]) = (items[i], items[index]);
            Permute(items, index + 1, results);
            (items[index], items[i]) = (items[i], items[index]);
        }
    }

    [Fact]
    public void Strictly_dominated_definition_is_suppressed_from_all_groups_leaving_its_other_group_at_zero()
    {
        // CD-1 (F3K.4.3 "only the highest applies", conjunctive reading — owner
        // decision Option A, 2026-10-28): x and y lose groupB strictly (z = 500)
        // → both suppressed → groupA deducts 0 despite holding groupA's largest
        // contributions (100 each). Total = 500 (z only).
        PenaltyEngine.ApplyAggregatePenalties(
                1000m, StrictlyDominatedPenalties, StrictlyDominatedDefinitions)
            .Deduction.Should().Be(500m);
    }

    [Fact]
    public void Tie_induced_group_hole_deducts_zero_despite_its_largest_contribution()
    {
        // CD-2: tieLoser wins overlapGroup outright (its sole member, 300) but
        // loses the tieGroup tie (declaration order) → suppressed from both →
        // overlapGroup deducts 0 despite tieLoser being its largest (sole)
        // contribution. Total = 300 (tieWinner's tieGroup win only), not 600.
        PenaltyEngine.ApplyAggregatePenalties(
                1000m, TieInducedPenalties, TieInducedDefinitions)
            .Deduction.Should().Be(300m);
    }

    [Fact]
    public void Conjunctive_rule_member_must_win_every_group_or_is_suppressed_everywhere()
    {
        // CD-3, direction (a): a member that wins one group but loses another is
        // suppressed from BOTH — its one-group win is lost with it (soloGroup
        // deducts 0 despite solo being its sole contribution; F3K.4.3).
        PenaltyEngine.ApplyAggregatePenalties(
                1000m,
                [
                    new RecordedPenalty("solo", null, 1),
                    new RecordedPenalty("outranker", null, 1),
                ],
                [
                    BoundaryDef("solo", 100m, "soloGroup", "pairGroup"),
                    BoundaryDef("outranker", 500m, "pairGroup"),
                ])
            .Deduction.Should().Be(500m); // soloGroup's 100 lost with solo

        // CD-3, direction (b): a member that wins EVERY group it belongs to is
        // charged once — never once per group.
        PenaltyEngine.ApplyAggregatePenalties(
                1000m,
                [new RecordedPenalty("overlapWinner", null, 1)],
                [BoundaryDef("overlapWinner", 300m, "firstGroup", "secondGroup")])
            .Deduction.Should().Be(300m);

        // CD-3, direction (c): ties break by declaration order — the earlier-
        // declared definition wins. early wins tieGroup; late fails overlapPair
        // on contribution (big = 400) → suppressed → total = 700. Flipping the
        // tie-break to "later wins" would leave the tie pair with no survivor
        // at all → 400 — this pins the direction.
        PenaltyEngine.ApplyAggregatePenalties(
                1000m, TieBreakDirectionPenalties, TieBreakDirectionDefinitions)
            .Deduction.Should().Be(700m);
    }

    [Fact]
    public void Raw_and_aggregate_stages_agree_on_the_boundary_cases()
    {
        // CD-4: both stages run the one shared Accrue + ResolveExclusion path,
        // so the raw stage's deduction equals the aggregate stage's — including
        // on the dominance boundary — modulo the ≥0 floor (not reached here).
        foreach (var (penalties, definitions) in new[]
                 {
                     (StrictlyDominatedPenalties, StrictlyDominatedDefinitions),
                     (TieInducedPenalties, TieInducedDefinitions),
                     (TieBreakDirectionPenalties, TieBreakDirectionDefinitions),
                 })
        {
            var expected = PenaltyEngine.ApplyAggregatePenalties(
                2000m, penalties, definitions).Deduction;

            var raw = PenaltyEngine.ApplyRawPenalties(
                ValidRaw(2000m), penalties, definitions).Result;

            raw.State.Should().Be(TaskResultState.Valid);
            raw.RawScore.Should().Be(2000m - expected);
        }
    }

    [Fact]
    public void Boundary_case_deduction_is_invariant_under_recording_order()
    {
        // CD-5: the deduction is independent of the order the penalties were
        // recorded in — winners come from contributions and declaration order,
        // never from the recorded set's order. Sharp on the tie fixtures: a
        // recording-order tie-break would move the tieGroup winner and change
        // the totals.
        foreach (var (penalties, definitions, expected) in new[]
                 {
                     (StrictlyDominatedPenalties, StrictlyDominatedDefinitions, 500m),
                     (TieInducedPenalties, TieInducedDefinitions, 300m),
                     (TieBreakDirectionPenalties, TieBreakDirectionDefinitions, 700m),
                 })
        {
            foreach (var permuted in Permutations([.. penalties]))
            {
                PenaltyEngine.ApplyAggregatePenalties(1000m, permuted, definitions)
                    .Deduction.Should().Be(expected);
                PenaltyEngine.ApplyRawPenalties(ValidRaw(1000m), permuted, definitions)
                    .Result.RawScore.Should().Be(1000m - expected);
            }
        }
    }

    // --------------------- F3F.1.10 cap (MaxDeduction)
    //
    // kanban/completed/rem_f3f-penalty-cap-exceeds-1000.md. F3F.1.10: crossings
    // "penalised by 100 points each"; person contact "1000 points"; "If there was
    // an additional penalty of 100 points because of crossing the safety plane
    // only 1000 points will be deducted." The cap binds PER FLIGHT ATTEMPT
    // (owner decision 2026-10-28 — the story's Option B); the examples record all
    // infractions on one attempt, where the per-attempt and per-round readings
    // coincide, except where a test pins the per-attempt scope explicitly.
    //
    // Red-phase notes (WI-6): the cap tests fail on the pre-cap engine for the
    // missing clamp; the ten-crossings tie test fails for the missing
    // declaration-order tie-break (WI-8 — the per-attempt story's 4c1eb602 lost
    // it); the guards marked below already pass and stay passing.

    private static ImmutableArray<PenaltyDefinition> F3FShapedSafety() =>
    [
        new()
        {
            InfractionType = "safetyPlaneCrossing",
            ExclusionGroups = ["safetyMax"],
            Accrual = PenaltyAccrual.PerOccurrence,
            MaxDeduction = 1000m,                                       // F3F.1.10 "only 1000 points will be deducted"
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
        },
        new()
        {
            InfractionType = "safetyAreaObjectContact",
            ExclusionGroups = ["contact"],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
        },
        new()
        {
            InfractionType = "safetyAreaPersonContact",
            ExclusionGroups = ["contact", "safetyMax"],
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000m)],
        },
    ];

    private static ImmutableArray<RecordedPenalty> Crossings(int count, int? flightSequence) =>
        [.. Enumerable.Range(0, count).Select(_ => new RecordedPenalty("safetyPlaneCrossing", flightSequence, 1))];

    [Fact]
    public void F3F_1_10_11_crossings_plus_person_contact_deduct_1000_not_1100()
    {
        // 11 crossings accrue 1100; the cap clamps the attempt's contribution to
        // 1000; the person contact (1000) ties at the cap and loses to the
        // first-declared crossing (equal-penalties D1) — exactly 1000.
        var penalties = Crossings(11, null).Add(new RecordedPenalty("safetyAreaPersonContact", null, 1));

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(1000m, "F3F.1.10: only 1000 points will be deducted");
    }

    [Fact]
    public void F3F_1_10_11_crossings_alone_are_capped_at_1000()
    {
        var penalties = Crossings(11, null);

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(1000m, "11 × 100 = 1100 exceeds the F3F.1.10 cap (D4/D5)");
    }

    [Fact]
    public void F3F_1_10_cap_binds_per_flight_attempt_not_per_entry()
    {
        // D1-B: each attempt's accrued set caps independently — 11 crossings on
        // each of two attempts deduct 1000 + 1000, not one shared 1000.
        var penalties = Crossings(11, 1).AddRange(Crossings(11, 2));

        var result = PenaltyEngine.ApplyAggregatePenalties(5000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(2000m, "the cap binds per attempt: 2 × 1000");
    }

    [Fact]
    public void F3F_1_10_10_crossings_plus_person_contact_tie_resolved_by_declaration_order()
    {
        // 10 crossings accrue exactly 1000 and tie with the person contact in
        // safetyMax; the first-declared definition (safetyPlaneCrossing) wins
        // (equal-penalties story D1) — 1000, not the 2000 an all-tied-survive
        // engine deducts. Red until WI-8 restores the tie-break.
        var penalties = Crossings(10, null).Add(new RecordedPenalty("safetyAreaPersonContact", null, 1));

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(1000m, "the tie at the cap deducts once, first-declared wins");
    }

    [Fact]
    public void F3F_1_10_2_crossings_object_and_person_contact_deduct_1000()
    {
        // The person contact (1000) wins safetyMax over 2 crossings (200) and
        // contact over the object contact (100) — exactly 1000. Regression
        // guard: passes with and without the cap.
        var penalties = Crossings(2, null)
            .Add(new RecordedPenalty("safetyAreaObjectContact", null, 1))
            .Add(new RecordedPenalty("safetyAreaPersonContact", null, 1));

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, F3FShapedSafety());

        result.Deduction.Should().Be(1000m);
    }

    [Fact]
    public void F3F_1_10_capped_deduction_lands_on_the_raw_score_at_the_task_round_stage()
    {
        var penalties = Crossings(11, null).Add(new RecordedPenalty("safetyAreaPersonContact", null, 1));
        var result = new TaskResult(TaskResultState.Valid,
            new SelectedFlights([], new Dictionary<int, decimal?>()),
            RawScore: 2000m);

        var applied = PenaltyEngine.ApplyRawPenalties(result, penalties, F3FShapedSafety()).Result;

        applied.State.Should().Be(TaskResultState.Valid);
        applied.RawScore.Should().Be(1000m, "2000 − capped 1000");
    }

    [Fact]
    public void MaxDeduction_null_keeps_the_uncapped_accrual()
    {
        // CAP-2 regression guard: no cap → 5 × 100 = 500 exactly as before
        // (passes on the pre-cap engine too).
        var definitions = new[]
        {
            new PenaltyDefinition
            {
                InfractionType = "crossing",
                Accrual = PenaltyAccrual.PerOccurrence,
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
            },
        }.ToImmutableArray();
        ImmutableArray<RecordedPenalty> penalties = [.. Enumerable.Range(0, 5).Select(_ => new RecordedPenalty("crossing", null, 1))];

        var result = PenaltyEngine.ApplyAggregatePenalties(2000m, penalties, definitions);

        result.Deduction.Should().Be(500m);
    }
}
