// Adoption checks, numbered; total and non-throwing, returning every defect. Numbers 4 to 6
// have no method (the types or row expansion rule them out) and are not reused.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Application.Commands.CompetitionClasses;

public static class ClassDefinitionValidation
{
    private const string SecondsUnit = "s";

    /// <summary>The one closed intrinsic flight fact — always resolvable, never declared as a MetricDefinition.</summary>
    private const string FlightSequenceIntrinsic = "flight.sequence";

    public static IReadOnlyList<Defect> Validate(ClassDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var defects = new List<Defect>();

        CheckMetricReferencesResolve(definition, defects);
        CheckRankByMetricResolves(definition, defects);
        CheckParameterReferencesResolve(definition, defects);
        CheckParameterUnitAgreement(definition, defects);
        CheckAdjacentPiecewiseBandsMeet(definition, defects);
        CheckLookupRowsWellFormed(definition, defects);
        CheckDropPolicyGatesDescending(definition, defects);
        CheckFinalRankingNotSinglePhaseWithMultiplePhases(definition, defects);
        CheckFinalRankingRequiredForMultiplePhases(definition, defects);
        CheckReflightMinNewGroupSizeNotWithNoReflight(definition, defects);
        CheckNormalisedTermsRequireNormalisation(definition, defects);
        CheckNormalisationRequiresGroup(definition, defects);
        CheckExclusionGroupsAreDeductOnly(definition, defects);
        CheckPermittedScopesNotEmpty(definition, defects);
        CheckMaxDeductionPositive(definition, defects);
        CheckQualifyingPositionSourceIsEarlierPhase(definition, defects);
        CheckUndefinedRequiresRulingStandsAlone(definition, defects);
        CheckEqualPlacesStandsAlone(definition, defects);
        CheckBestDroppedScoreRequiresDropPolicy(definition, defects);
        CheckWhenNotRecordedKindMatches(definition, defects);
        CheckIsRecordedConfinedToFlightGate(definition, defects);
        CheckWhenNotRecordedNotOnIsRecordedReferencedMetric(definition, defects);
        CheckSingleFlightCoherence(definition, defects);
        CheckLadderFlightsWellFormed(definition, defects);
        CheckUndroppableInfractionsWellFormed(definition, defects);
        CheckDurationMetricUniquePerTask(definition, defects);
        CheckDurationMetricIsSecondsNumber(definition, defects);

        return defects;
    }

    /// <summary>Check 1 — every metric a ScoreTerm or Predicate names resolves to a MetricDefinition on that task.</summary>
    private static void CheckMetricReferencesResolve(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            var declared = task.Metrics.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
            declared.Add(FlightSequenceIntrinsic);

            foreach (var (termPath, term) in AllTermsOf(taskPath, task))
            {
                foreach (var (refPath, metricRef) in OwnMetricRef(termPath, term))
                {
                    if (!declared.Contains(metricRef))
                    {
                        defects.Add(new Defect("class-definition.check-1.unresolved-metric-ref", refPath,
                            $"Metric '{metricRef}' is not declared on task '{task.Code}'."));
                    }
                }
            }

            foreach (var (predPath, predicate) in AllPredicates(taskPath, task))
            {
                if (predicate is IsRecorded recorded)
                {
                    if (!declared.Contains(recorded.MetricRef))
                    {
                        defects.Add(new Defect("class-definition.check-1.unresolved-metric-ref", $"{predPath}.metricRef",
                            $"Metric '{recorded.MetricRef}' is not declared on task '{task.Code}'."));
                    }

                    continue;
                }

                if (predicate is not Comparison comparison)
                {
                    continue;
                }

                if (!declared.Contains(comparison.LeftMetricRef))
                {
                    defects.Add(new Defect("class-definition.check-1.unresolved-metric-ref", $"{predPath}.leftMetricRef",
                        $"Metric '{comparison.LeftMetricRef}' is not declared on task '{task.Code}'."));
                }

                if (comparison.RightMetricRef is { } rightMetricRef && !declared.Contains(rightMetricRef))
                {
                    defects.Add(new Defect("class-definition.check-1.unresolved-metric-ref", $"{predPath}.rightMetricRef",
                        $"Metric '{rightMetricRef}' is not declared on task '{task.Code}'."));
                }
            }
        }
    }

    /// <summary>Check 2 — BestNFlights.rankByMetric resolves to a metric declared on that task (diagram §3).</summary>
    private static void CheckRankByMetricResolves(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            if (task.Flights is BestNFlights { RankByMetric: { } metric } && task.Metrics.All(m => m.Name != metric))
            {
                defects.Add(new Defect("class-definition.check-2.unresolved-rank-by-metric", $"{taskPath}.flights.rankByMetric",
                    $"rankByMetric '{metric}' is not declared on task '{task.Code}'."));
            }
        }
    }

    /// <summary>
    /// Check 3: every ParameterRef resolves to a declared Parameter. One way only: an unreferenced
    /// Parameter is legal (F3F.1.5).
    /// </summary>
    private static void CheckParameterReferencesResolve(ClassDefinition definition, List<Defect> defects)
    {
        var declared = definition.Parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);

        CheckNumberRef(definition.Reflight.MinNewGroupSize, "$.reflight.minNewGroupSize", declared, defects);

        foreach (var (p, phase) in definition.Phases.Index())
        {
            var phasePath = string.Create(CultureInfo.InvariantCulture, $"$.phases[{p}]");

            // ValidityRule.MinTasks is a plain int, so there is no ParameterRef to resolve.
            CheckNumberRef(phase.Validity.MinRounds, $"{phasePath}.validity.minRounds", declared, defects);

            if (phase.Promotion is { } promotion)
            {
                CheckNumberRef(promotion.TopN, $"{phasePath}.promotion.topN", declared, defects);
                CheckNumberRef(promotion.MinGroupSize, $"{phasePath}.promotion.minGroupSize", declared, defects);
                CheckNumberRef(promotion.MaxGroupSize, $"{phasePath}.promotion.maxGroupSize", declared, defects);
                CheckFlagRef(promotion.CarryPenalties, $"{phasePath}.promotion.carryPenalties", declared, defects);
            }

            foreach (var (t, task) in phase.Tasks.Index())
            {
                var taskPath = string.Create(CultureInfo.InvariantCulture, $"{phasePath}.tasks[{t}]");

                CheckNumberRef(task.Timing.WorkingTime, $"{taskPath}.timing.workingTime", declared, defects);
                CheckNumberRef(task.Timing.MaxLaunches, $"{taskPath}.timing.maxLaunches", declared, defects);

                if (task.Group is { } group)
                {
                    CheckNumberRef(group.MinPerGroup, $"{taskPath}.group.minPerGroup", declared, defects);
                    // GroupConstraint.MinEnforcement is a closed enum with no ParameterRef to resolve.
                }

                if (task.Reflight is { } reflight)
                {
                    CheckNumberRef(reflight.MinNewGroupSize, $"{taskPath}.reflight.minNewGroupSize", declared, defects);
                }

                foreach (var (termPath, term) in AllTermsOf(taskPath, task))
                {
                    switch (term)
                    {
                        case RateTerm rate:
                            CheckNumberRef(rate.Cap, $"{termPath}.cap", declared, defects);
                            break;
                        case PiecewiseTerm piecewise:
                            CheckNumberRef(piecewise.Origin, $"{termPath}.origin", declared, defects);
                            foreach (var (b, band) in piecewise.Bands.Index())
                            {
                                CheckNumberRef(band.From, string.Create(CultureInfo.InvariantCulture, $"{termPath}.bands[{b}].from"), declared, defects);
                                CheckNumberRef(band.To, string.Create(CultureInfo.InvariantCulture, $"{termPath}.bands[{b}].to"), declared, defects);
                            }

                            break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Check 7: where a ParameterRef slot has a unit (working time in seconds, or the metric's unit
    /// for rate cap, piecewise origin and band bounds), the Parameter states the same one.
    /// </summary>
    private static void CheckParameterUnitAgreement(ClassDefinition definition, List<Defect> defects)
    {
        var declared = definition.Parameters.ToDictionary(p => p.Name, StringComparer.Ordinal);

        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            var metricsByName = task.Metrics.ToDictionary(m => m.Name, StringComparer.Ordinal);

            CheckUnit(task.Timing.WorkingTime, SecondsUnit, $"{taskPath}.timing.workingTime", declared, defects);

            foreach (var (termPath, term) in AllTermsOf(taskPath, task))
            {
                switch (term)
                {
                    case RateTerm rate when metricsByName.TryGetValue(rate.MetricRef, out var metric) && metric.Unit is not null:
                        CheckUnit(rate.Cap, metric.Unit, $"{termPath}.cap", declared, defects);
                        break;

                    case PiecewiseTerm piecewise when metricsByName.TryGetValue(piecewise.MetricRef, out var metric) && metric.Unit is not null:
                        CheckUnit(piecewise.Origin, metric.Unit, $"{termPath}.origin", declared, defects);
                        foreach (var (b, band) in piecewise.Bands.Index())
                        {
                            CheckUnit(band.From, metric.Unit, string.Create(CultureInfo.InvariantCulture, $"{termPath}.bands[{b}].from"), declared, defects);
                            CheckUnit(band.To, metric.Unit, string.Create(CultureInfo.InvariantCulture, $"{termPath}.bands[{b}].to"), declared, defects);
                        }

                        break;
                }
            }
        }
    }

    /// <summary>
    /// Check 8: where adjacent piecewise bands bound with ParameterRefs, <c>to</c> and the next
    /// <c>from</c> must name the same Parameter. Literal bounds are not checked.
    /// </summary>
    private static void CheckAdjacentPiecewiseBandsMeet(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            foreach (var (termPath, term) in AllTermsOf(taskPath, task))
            {
                if (term is not PiecewiseTerm piecewise)
                {
                    continue;
                }

                var bands = piecewise.Bands;
                foreach (var (i, band) in bands.Index().Skip(1))
                {
                    if (bands[i - 1].To is NumberOrParam.Ref prevTo
                        && band.From is NumberOrParam.Ref currFrom
                        && !string.Equals(prevTo.ParameterName, currFrom.ParameterName, StringComparison.Ordinal))
                    {
                        defects.Add(new Defect("class-definition.check-8.piecewise-bands-do-not-meet", string.Create(CultureInfo.InvariantCulture, $"{termPath}.bands[{i}].from"),
                            string.Create(CultureInfo.InvariantCulture, $"Band {i}'s from-parameter '{currFrom.ParameterName}' does not match band {i - 1}'s to-parameter '{prevTo.ParameterName}'.")));
                    }
                }
            }
        }
    }

    /// <summary>Check 9 — lookup rows ascend, at most one row is unbounded, and an unbounded row is last (diagram §3).</summary>
    private static void CheckLookupRowsWellFormed(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            foreach (var (termPath, term) in AllTermsOf(taskPath, task))
            {
                if (term is not LookupTerm lookup)
                {
                    continue;
                }

                var rows = lookup.Rows;
                foreach (var (i, row) in rows.Index())
                {
                    if (row.UpTo is null && i != rows.Length - 1)
                    {
                        defects.Add(new Defect("class-definition.check-9.unbounded-row-not-last", string.Create(CultureInfo.InvariantCulture, $"{termPath}.rows[{i}]"),
                            "An unbounded lookup row (upTo omitted) must be the last row."));
                    }

                    if (i > 0 && rows[i - 1].UpTo is { } prevUpTo && row.UpTo is { } thisUpTo && thisUpTo <= prevUpTo)
                    {
                        defects.Add(new Defect("class-definition.check-9.rows-not-ascending", string.Create(CultureInfo.InvariantCulture, $"{termPath}.rows[{i}]"),
                            "Lookup rows must ascend strictly."));
                    }
                }
            }
        }
    }

    /// <summary>Check 10 — a phase's ordered DropPolicy list has strictly descending gates (diagram §2).</summary>
    private static void CheckDropPolicyGatesDescending(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (p, phase) in definition.Phases.Index())
        {
            var drops = phase.Drops;
            foreach (var (i, curr) in drops.Index().Skip(1))
            {
                var prev = drops[i - 1];
                var path = string.Create(CultureInfo.InvariantCulture, $"$.phases[{p}].drops[{i}]");

                if (prev.ApplyWhenRoundsCompletedAtLeast is { } prevRounds
                    && curr.ApplyWhenRoundsCompletedAtLeast is { } currRounds
                    && currRounds >= prevRounds)
                {
                    defects.Add(new Defect("class-definition.check-10.drops-not-descending", path,
                        "Drop policy gates must be strictly descending (whenRoundsCompletedAtLeast)."));
                }

                if (prev.ApplyWhenResultsAtLeast is { } prevResults
                    && curr.ApplyWhenResultsAtLeast is { } currResults
                    && currResults >= prevResults)
                {
                    defects.Add(new Defect("class-definition.check-10.drops-not-descending", path,
                        "Drop policy gates must be strictly descending (whenResultsAtLeast)."));
                }
            }
        }
    }

    /// <summary>Check 11 — finalRanking written as SinglePhase on a class with more than one phase is rejected (diagram §2).</summary>
    private static void CheckFinalRankingNotSinglePhaseWithMultiplePhases(ClassDefinition definition, List<Defect> defects)
    {
        if (definition.FinalRanking == FinalRankingKind.SinglePhase && definition.Phases.Length > 1)
        {
            defects.Add(new Defect("class-definition.check-11.single-phase-final-ranking-with-multiple-phases", "$.finalRanking",
                "finalRanking must not be SinglePhase on a class with more than one phase."));
        }
    }

    /// <summary>Check 12 — a class with more than one phase and no finalRanking is rejected (diagram §2).</summary>
    private static void CheckFinalRankingRequiredForMultiplePhases(ClassDefinition definition, List<Defect> defects)
    {
        if (definition.Phases.Length > 1 && definition.FinalRanking is null)
        {
            defects.Add(new Defect("class-definition.check-12.missing-final-ranking", "$.finalRanking",
                "finalRanking is required on a class with more than one phase."));
        }
    }

    /// <summary>
    /// Check 13: minNewGroupSize with both selections NotPermitted is rejected, for the class
    /// default and every task override.
    /// </summary>
    private static void CheckReflightMinNewGroupSizeNotWithNoReflight(ClassDefinition definition, List<Defect> defects)
    {
        CheckOne(definition.Reflight, "$.reflight");

        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            if (task.Reflight is { } reflight)
            {
                CheckOne(reflight, $"{taskPath}.reflight");
            }
        }

        void CheckOne(ReflightRule rule, string path)
        {
            if (rule.MinNewGroupSize is not null
                && rule.EntitledScores == ReflightSelection.NotPermitted
                && rule.OthersScore == ReflightSelection.NotPermitted)
            {
                defects.Add(new Defect("class-definition.check-13.minnewgroupsize-with-no-reflight", $"{path}.minNewGroupSize",
                    "minNewGroupSize must not be set when both entitledScores and othersScore are NotPermitted."));
            }
        }
    }

    /// <summary>Check 14 — a task with a normalised term list and no Normalisation is rejected (diagram §3).</summary>
    private static void CheckNormalisedTermsRequireNormalisation(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            if (task.ScoreNormalised.Length > 0 && task.Normalise is null)
            {
                defects.Add(new Defect("class-definition.check-14.normalised-terms-without-normalisation", $"{taskPath}.scoreNormalised",
                    $"Task '{task.Code}' has normalised score terms but no normalise stage."));
            }
        }
    }

    /// <summary>Check 15 — a task with a Normalisation and no GroupConstraint is rejected (diagram §3).</summary>
    private static void CheckNormalisationRequiresGroup(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            if (task.Normalise is not null && task.Group is null)
            {
                defects.Add(new Defect("class-definition.check-15.normalisation-without-group", $"{taskPath}.normalise",
                    $"Task '{task.Code}' normalises but declares no group constraint."));
            }
        }
    }

    /// <summary>
    /// Check 16: each exclusion group contains only DeductPoints effects.
    /// </summary>
    private static void CheckExclusionGroupsAreDeductOnly(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (i, penalty) in definition.Penalties.Index())
        {
            if (penalty.Effects.All(e => e.Effect == PenaltyEffect.DeductPoints))
            {
                continue;
            }

            foreach (var (g, exclusionGroup) in penalty.ExclusionGroups.Index())
            {
                defects.Add(new Defect("class-definition.check-16.exclusion-group-non-deduct-effect",
                    string.Create(CultureInfo.InvariantCulture, $"$.penalties[{i}].exclusionGroups[{g}]"),
                    $"Exclusion group '{exclusionGroup}' includes penalty '{penalty.InfractionType}', which has a non-DeductPoints effect."));
            }
        }
    }

    /// <summary>
    /// Check 20: a present permittedScopes must not be empty, or the infraction could never be
    /// recorded. Null means unrestricted.
    /// </summary>
    private static void CheckPermittedScopesNotEmpty(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (i, penalty) in definition.Penalties.Index())
        {
            if (penalty.PermittedScopes is { Length: 0 })
            {
                defects.Add(new Defect("class-definition.check-20.permitted-scopes-empty",
                    string.Create(CultureInfo.InvariantCulture, $"$.penalties[{i}].permittedScopes"),
                    $"Penalty '{penalty.InfractionType}' permits no scope, so it could never be recorded."));
            }
        }
    }

    /// <summary>
    /// Check 26: a populated maxDeduction must be strictly positive, else it is a dead cap
    /// clamping every deduction. Null means no cap.
    /// </summary>
    private static void CheckMaxDeductionPositive(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (i, penalty) in definition.Penalties.Index())
        {
            if (penalty.MaxDeduction is { } maxDeduction && maxDeduction <= 0)
            {
                defects.Add(new Defect("class-definition.check-26.max-deduction-not-positive",
                    string.Create(CultureInfo.InvariantCulture, $"$.penalties[{i}].maxDeduction"),
                    string.Create(CultureInfo.InvariantCulture, $"Penalty '{penalty.InfractionType}' caps its deduction at {maxDeduction}, which is not positive — the cap would suppress every deduction of the definition.")));
            }
        }
    }

    /// <summary>
    /// Check 17: a QualifyingPosition rung must name an earlier phase of this definition by its
    /// <see cref="PhaseDefinition.Ordinal"/> (F3J.11.4: the figure is a previous phase's placing).
    /// </summary>
    private static void CheckQualifyingPositionSourceIsEarlierPhase(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (p, phase) in definition.Phases.Index())
        {
            foreach (var (i, tieBreak) in phase.TieBreaks.Index())
            {
                if (tieBreak is QualifyingPosition { SourcePhaseOrdinal: var source }
                    && (!definition.Phases.Any(ph => ph.Ordinal == source) || source >= phase.Ordinal))
                {
                    defects.Add(new Defect("class-definition.check-17.qualifying-position-source-not-earlier",
                        string.Create(CultureInfo.InvariantCulture, $"$.phases[{p}].tieBreaks[{i}]"),
                        string.Create(CultureInfo.InvariantCulture, $"SourcePhaseOrdinal {source} must name an existing phase with a strictly lower ordinal than the phase declaring the rung.")));
                }
            }
        }
    }

    /// <summary>
    /// Check 18: UndefinedRequiresRuling must stand alone, since "the rulebook is silent"
    /// contradicts stated rungs.
    /// </summary>
    private static void CheckUndefinedRequiresRulingStandsAlone(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (p, phase) in definition.Phases.Index())
        {
            var tieBreaks = phase.TieBreaks;
            if (tieBreaks.Length > 1 && tieBreaks.Any(t => t is UndefinedRequiresRuling))
            {
                defects.Add(new Defect("class-definition.check-18.undefined-requires-ruling-mixed-with-stated",
                    string.Create(CultureInfo.InvariantCulture, $"$.phases[{p}].tieBreaks"),
                    "A tie-break ladder containing undefinedRequiresRuling must contain only it."));
            }
        }
    }

    /// <summary>
    /// Check 21: EqualPlaces must stand alone, since "ties are never broken" contradicts any
    /// rung that could separate.
    /// </summary>
    private static void CheckEqualPlacesStandsAlone(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (p, phase) in definition.Phases.Index())
        {
            var tieBreaks = phase.TieBreaks;
            if (tieBreaks.Length > 1 && tieBreaks.Any(t => t is EqualPlaces))
            {
                defects.Add(new Defect("class-definition.check-21.equal-places-mixed-with-stated",
                    string.Create(CultureInfo.InvariantCulture, $"$.phases[{p}].tieBreaks"),
                    "A tie-break ladder containing equalPlaces must contain only it."));
            }
        }
    }

    /// <summary>
    /// Check 19: BestDroppedScore needs a DropPolicy, else no dropped cell ever exists.
    /// </summary>
    private static void CheckBestDroppedScoreRequiresDropPolicy(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (p, phase) in definition.Phases.Index())
        {
            if (phase.Drops.Length > 0)
            {
                continue;
            }

            foreach (var (i, tieBreak) in phase.TieBreaks.Index())
            {
                if (tieBreak is BestDroppedScore)
                {
                    defects.Add(new Defect("class-definition.check-19.best-dropped-score-without-drop-policy",
                        string.Create(CultureInfo.InvariantCulture, $"$.phases[{p}].tieBreaks[{i}]"),
                        "bestDroppedScore requires the phase to declare at least one drop policy."));
                }
            }
        }
    }

    /// <summary>
    /// Check 22: a whenNotRecorded value must have the metric's own MeasuredKind. This is the
    /// only restriction; an unread assumption is harmless.
    /// </summary>
    private static void CheckWhenNotRecordedKindMatches(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            foreach (var (m, metric) in task.Metrics.Index())
            {
                if (metric.WhenNotRecorded is { } assumed && assumed.Kind != metric.Kind)
                {
                    defects.Add(new Defect("class-definition.check-22.when-not-recorded-kind-mismatch",
                        string.Create(CultureInfo.InvariantCulture, $"{taskPath}.metrics[{m}].whenNotRecorded"),
                        $"Metric '{metric.Name}' on task '{task.Code}' declares a whenNotRecorded assumption of kind '{assumed.Kind}', but the metric's kind is '{metric.Kind}'."));
                }
            }
        }
    }

    /// <summary>
    /// Check 23: IsRecorded is legal only inside flightValidWhen, the one site that evaluates to
    /// zero-or-interpret; elsewhere an absent metric could throw.
    /// </summary>
    private static void CheckIsRecordedConfinedToFlightGate(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            foreach (var (predPath, predicate) in AllPredicates(taskPath, task))
            {
                if (predicate is not IsRecorded
                    || predPath.StartsWith($"{taskPath}.flightValidWhen", StringComparison.Ordinal))
                {
                    continue;
                }

                defects.Add(new Defect("class-definition.check-23.is-recorded-outside-flight-gate", predPath,
                    $"A recordedness predicate (IsRecorded) is legal only inside the flightValidWhen gate of task '{task.Code}', not at '{predPath}'."));
            }
        }
    }

    /// <summary>
    /// Check 24: a metric used by IsRecorded must not declare whenNotRecorded, since absence
    /// cannot both resolve to a value and fail the flight.
    /// </summary>
    private static void CheckWhenNotRecordedNotOnIsRecordedReferencedMetric(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            var isRecordedReferenced = FlightMetricResolution.IsRecordedReferencedMetrics(task);

            foreach (var (m, metric) in task.Metrics.Index())
            {
                if (metric.WhenNotRecorded is not null && isRecordedReferenced.Contains(metric.Name))
                {
                    defects.Add(new Defect("class-definition.check-24.assumption-on-is-recorded-metric",
                        string.Create(CultureInfo.InvariantCulture, $"{taskPath}.metrics[{m}].whenNotRecorded"),
                        $"Metric '{metric.Name}' on task '{task.Code}' is referenced by an IsRecorded predicate and declares a whenNotRecorded assumption: its absence cannot both resolve to a value and fail the flight (5.5.11.7 e — 'the AMRT does not record any Start Height data' — a recordedness rule, not a value rule)."));
                }
            }
        }
    }

    /// <summary>
    /// Check 25: SingleFlight needs MaxLaunches 1 or a ParameterRef (bound per competition);
    /// LastFlight must not have a literal MaxLaunches of 1.
    /// </summary>
    private static void CheckSingleFlightCoherence(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            if (task.Flights is SingleFlight)
            {
                switch (task.Timing.MaxLaunches)
                {
                    case null:
                        defects.Add(new Defect("class-definition.check-25.single-flight-without-max-launches",
                            $"{taskPath}.timing.maxLaunches",
                            $"Task '{task.Code}' scores a single flight but states no launch limit: a single-attempt task must cap MaxLaunches at 1."));
                        break;
                    case NumberOrParam.Literal literal when literal.Value != 1:
                        defects.Add(new Defect("class-definition.check-25.single-flight-max-launches-not-one",
                            $"{taskPath}.timing.maxLaunches",
                            string.Create(CultureInfo.InvariantCulture, $"Task '{task.Code}' scores a single flight but allows {literal.Value} launches: a single-attempt task must cap MaxLaunches at 1.")));
                        break;
                }
            }
            else if (task.Flights is LastFlight
                && task.Timing.MaxLaunches is NumberOrParam.Literal literal
                && literal.Value == 1)
            {
                defects.Add(new Defect("class-definition.check-25.last-flight-with-max-launches-one",
                    $"{taskPath}.flights",
                    $"Task '{task.Code}' allows one launch but selects the last flight: where one flight can ever exist, write the single-flight selection."));
            }
        }
    }

    /// <summary>
    /// Check 27: LadderFlights needs positive StartTarget, Step and Count, and a metric-based
    /// score term for the targets to clamp.
    /// </summary>
    private static void CheckLadderFlightsWellFormed(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            if (task.Flights is not LadderFlights ladder)
                continue;

            var path = $"{taskPath}.flights";
            if (ladder.StartTarget <= 0)
            {
                defects.Add(new Defect("class-definition.check-27.ladder-start-target-not-positive",
                    $"{path}.startTarget",
                    string.Create(CultureInfo.InvariantCulture, $"Task '{task.Code}' starts its ladder at {ladder.StartTarget}, which is not positive.")));
            }

            if (ladder.Step <= 0)
            {
                defects.Add(new Defect("class-definition.check-27.ladder-step-not-positive",
                    $"{path}.step",
                    string.Create(CultureInfo.InvariantCulture, $"Task '{task.Code}' raises its ladder by {ladder.Step}, which is not positive.")));
            }

            if (ladder.Count <= 0)
            {
                defects.Add(new Defect("class-definition.check-27.ladder-count-not-positive",
                    $"{path}.count",
                    string.Create(CultureInfo.InvariantCulture, $"Task '{task.Code}' selects {ladder.Count} ladder flights, which is not positive.")));
            }

            if (!task.Score.Any(term => ScoreTermRefs.GetTermMetricRef(term) is not null))
            {
                defects.Add(new Defect("class-definition.check-27.ladder-without-metric-score-term",
                    $"{taskPath}.score",
                    $"Task '{task.Code}' selects a ladder but has no metric-based score term for the targets to clamp."));
            }
        }
    }

    /// <summary>
    /// Check 28: each of a DropPolicy's UndroppableInfractions must name a declared penalty whose
    /// effect is a zero-flight.
    /// </summary>
    private static void CheckUndroppableInfractionsWellFormed(ClassDefinition definition, List<Defect> defects)
    {
        if (!HasUndroppableInfractions(definition))
            return;

        foreach (var (p, phase) in definition.Phases.Index())
        {
            foreach (var (d, drop) in phase.Drops.Index())
            {
                if (drop.UndroppableInfractions is not { } listed)
                    continue;

                foreach (var (i, infraction) in listed.Index())
                {
                    var path = string.Create(CultureInfo.InvariantCulture,
                        $"$.phases[{p}].drops[{d}].undroppableInfractions[{i}]");
                    var penalty = definition.Penalties.FirstOrDefault(
                        x => string.Equals(x.InfractionType, infraction, StringComparison.Ordinal));

                    if (penalty is null)
                    {
                        defects.Add(new Defect("class-definition.check-28.undroppable-infraction-undeclared", path,
                            $"Infraction '{infraction}' is not declared in the class's penalties."));
                    }
                    else if (!penalty.Effects.Any(e => e.Effect == PenaltyEffect.ZeroFlight))
                    {
                        defects.Add(new Defect("class-definition.check-28.undroppable-infraction-not-zero-flight", path,
                            $"Infraction '{infraction}' has no ZeroFlight effect, so its result is not a zeroed flight."));
                    }
                }
            }
        }
    }

    /// <summary>
    /// Check 29 — a task marks at most one metric as its duration. Code:
    /// `class-definition.check-29.duration-not-unique`.
    /// </summary>
    private static void CheckDurationMetricUniquePerTask(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            var marked = task.Metrics.Count(m => m.Duration == true);
            if (marked > 1)
            {
                defects.Add(new Defect("class-definition.check-29.duration-not-unique", taskPath,
                    string.Create(CultureInfo.InvariantCulture, $"Task '{task.Code}' marks {marked} metrics as its duration; at most one is allowed.")));
            }
        }
    }

    /// <summary>
    /// Check 30 — a duration metric is a Number metric in seconds. Code:
    /// `class-definition.check-30.duration-not-seconds-number`.
    /// </summary>
    private static void CheckDurationMetricIsSecondsNumber(ClassDefinition definition, List<Defect> defects)
    {
        foreach (var (taskPath, _, task) in AllTasks(definition))
        {
            foreach (var (m, metric) in task.Metrics.Index())
            {
                if (metric.Duration == true
                    && (metric.Kind != MeasuredKind.Number || !string.Equals(metric.Unit, "s", StringComparison.Ordinal)))
                {
                    defects.Add(new Defect("class-definition.check-30.duration-not-seconds-number",
                        string.Create(CultureInfo.InvariantCulture, $"{taskPath}.metrics[{m}].duration"),
                        $"Metric '{metric.Name}' on task '{task.Code}' is marked as the duration but is not a Number metric in seconds."));
                }
            }
        }
    }

    private static bool HasUndroppableInfractions(ClassDefinition definition) =>
        definition.Phases.Any(phase => phase.Drops.Any(drop => drop.UndroppableInfractions is not null));

    // -------------------------------------------------------------- helpers

    private static void CheckNumberRef(NumberOrParam? value, string path, HashSet<string> declared, List<Defect> defects)
    {
        if (value is NumberOrParam.Ref r && !declared.Contains(r.ParameterName))
        {
            defects.Add(new Defect("class-definition.check-3.unresolved-parameter-ref", path,
                $"Parameter '{r.ParameterName}' is not declared."));
        }
    }

    private static void CheckFlagRef(FlagOrParam? value, string path, HashSet<string> declared, List<Defect> defects)
    {
        if (value is FlagOrParam.Ref r && !declared.Contains(r.ParameterName))
        {
            defects.Add(new Defect("class-definition.check-3.unresolved-parameter-ref", path,
                $"Parameter '{r.ParameterName}' is not declared."));
        }
    }

    private static void CheckUnit(NumberOrParam? value, string expectedUnit, string path, Dictionary<string, Parameter> declared, List<Defect> defects)
    {
        if (value is NumberOrParam.Ref r && declared.TryGetValue(r.ParameterName, out var parameter) && parameter.Unit != expectedUnit)
        {
            defects.Add(new Defect("class-definition.check-7.parameter-unit-mismatch", path,
                $"Parameter '{r.ParameterName}' has unit '{parameter.Unit ?? "(none)"}', but this slot requires '{expectedUnit}'."));
        }
    }

    private static IEnumerable<(string Path, PhaseDefinition Phase, TaskDefinition Task)> AllTasks(ClassDefinition definition)
    {
        return definition.Phases.Index().SelectMany(
            indexedPhase => indexedPhase.Item.Tasks.Index().Select(
                indexedTask => (
                    string.Create(CultureInfo.InvariantCulture, $"$.phases[{indexedPhase.Index}].tasks[{indexedTask.Index}]"),
                    indexedPhase.Item,
                    indexedTask.Item)));
    }

    private static IEnumerable<(string Path, ScoreTerm Term)> AllTermsOf(string taskPath, TaskDefinition task) =>
        WalkTerms($"{taskPath}.score", task.Score).Concat(WalkTerms($"{taskPath}.scoreNormalised", task.ScoreNormalised));

    private static IEnumerable<(string Path, ScoreTerm Term)> WalkTerms(string basePath, ImmutableArray<ScoreTerm> terms)
    {
        return terms.Index().SelectMany(
            indexed => WalkTerm(string.Create(CultureInfo.InvariantCulture, $"{basePath}[{indexed.Index}]"), indexed.Item));
    }

    private static IEnumerable<(string Path, ScoreTerm Term)> WalkTerm(string path, ScoreTerm term)
    {
        yield return (path, term);

        if (term is ConditionalTerm conditional)
        {
            foreach (var item in WalkTerm($"{path}.then", conditional.Then))
            {
                yield return item;
            }

            if (conditional.Else is not null)
            {
                foreach (var item in WalkTerm($"{path}.else", conditional.Else))
                {
                    yield return item;
                }
            }
        }
    }

    private static IEnumerable<(string Path, string MetricRef)> OwnMetricRef(string path, ScoreTerm term)
    {
        switch (term)
        {
            case RateTerm rate:
                yield return ($"{path}.metricRef", rate.MetricRef);
                break;
            case LookupTerm lookup:
                yield return ($"{path}.metricRef", lookup.MetricRef);
                break;
            case PiecewiseTerm piecewise:
                yield return ($"{path}.metricRef", piecewise.MetricRef);
                break;
        }
    }

    private static IEnumerable<(string Path, Predicate Predicate)> AllPredicates(string taskPath, TaskDefinition task)
    {
        if (task.ValidWhen is not null)
        {
            foreach (var item in WalkPredicate($"{taskPath}.validWhen", task.ValidWhen))
            {
                yield return item;
            }
        }

        if (task.FlightValidWhen is not null)
        {
            foreach (var item in WalkPredicate($"{taskPath}.flightValidWhen", task.FlightValidWhen))
            {
                yield return item;
            }
        }

        foreach (var (termPath, term) in AllTermsOf(taskPath, task))
        {
            if (term is ConditionalTerm conditional)
            {
                foreach (var item in WalkPredicate($"{termPath}.when", conditional.When))
                {
                    yield return item;
                }
            }
        }
    }

    private static IEnumerable<(string Path, Predicate Predicate)> WalkPredicate(string path, Predicate predicate)
    {
        yield return (path, predicate);

        if (predicate is AllOf allOf)
        {
            foreach (var (i, child) in allOf.Children.Index())
            {
                foreach (var item in WalkPredicate(string.Create(CultureInfo.InvariantCulture, $"{path}.children[{i}]"), child))
                {
                    yield return item;
                }
            }
        }
    }
}
