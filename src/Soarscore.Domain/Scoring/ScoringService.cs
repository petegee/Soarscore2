// ScoringService — kanban/completed/scoring-service-plan.md WI-9, superseded by
// kanban/completed/scoring-steel-thread-plan.md (WI-2..WI-4).
//
// Domain service that orchestrates the scoring pipeline. It reads adopted rules
// and structure from the Competition aggregate and raw data from the Entry
// aggregate, resolves parameters and amendments, routes penalties, and wires
// all pipeline stages together.
//
// Granular methods let callers compute only what they need. ScoreGroup and
// ScoreCompetition run the full pipeline. Static, not instantiable (finding 6
// of the steel-thread plan) — it holds no state, matching every other stage
// in this namespace.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// The scoring domain service. Wires pipeline stages together, resolves
/// parameters and amendments, routes penalties, and orchestrates the
/// competition-wide walk.
/// </summary>
public static class ScoringService
{
    // ---------------------------------------------------- granular methods

    /// <summary>Interpret one flight through flightValidWhen and raw score terms.</summary>
    public static InterpretedFlight InterpretFlight(
        ResolvedTask task,
        int flightSequence,
        IReadOnlyDictionary<string, MeasuredValue> resolvedMetrics,
        IReadOnlyDictionary<string, string>? instruments = null,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        FlightInterpreter.Interpret(task, flightSequence, resolvedMetrics, instruments, declaredInstruments);

    /// <summary>Select flights from an Entry, apply caps, round.</summary>
    public static TaskResult SelectFlights(
        Entry? entry,
        ResolvedTask task,
        ImmutableArray<InterpretedFlight> interpretedFlights,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        FlightSelector.SelectAndScore(entry, task, interpretedFlights, declaredInstruments);

    /// <summary>Normalise a group's task results.</summary>
    public static GroupResult NormaliseGroup(
        string groupRef,
        ImmutableDictionary<string, TaskResult> results,
        ResolvedTask task,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        NormalisationEngine.Normalise(groupRef, results, task, declaredInstruments);

    /// <summary>Aggregate phase scores for one competitor, applying drops.</summary>
    public static PhaseScores Aggregate(
        string competitorRef,
        PhaseDefinition phase,
        ImmutableArray<RoundData> rounds,
        IReadOnlyDictionary<string, TaskRoundScore> allScores) =>
        PhaseAggregator.Aggregate(competitorRef, phase, rounds, allScores);

    /// <summary>
    /// Rank competitors by final scores. Null <paramref name="tieBreaks"/> uses
    /// the class-agnostic display ladder (Score DESC, PreDropScore DESC,
    /// nothing surfaced as pending); <see cref="ScoreCompetition"/> is the
    /// caller that reads a phase's tie-break policy.
    /// </summary>
    public static CompetitionResult Rank(
        ImmutableArray<FinalCompetitorScore> scores,
        FinalRankingKind? finalRanking,
        PromotionRule? promotion,
        TieBreakContext? tieBreaks = null) =>
        RankingEngine.Rank(scores, finalRanking, promotion, tieBreaks ?? TieBreakContext.Display);

    // ---------------------------------------------------- convenience methods

    /// <summary>
    /// Full pipeline for one task-round group: interpret flights, select,
    /// apply raw penalties, normalise.
    /// </summary>
    /// <param name="groupRef">Group identifier (stringified GroupId — finding 3).</param>
    /// <param name="task">The task definition (unresolved — parameters are resolved here).</param>
    /// <param name="classDef">The class definition (for penalty definitions).</param>
    /// <param name="entries">
    /// The entries to score, keyed caller-chosen (reflight-groups.md WI-6b):
    /// the ordinary key is CompetitorRef (stringified), but under reflights the
    /// caller keys BY ENTRY (ReflightSelector.EntryKey) so one competitor's
    /// two live entries both normalise (decision 3). The dictionary key simply
    /// names the result row.
    /// </param>
    /// <param name="parameterBindings">Bound parameter values (from Competition.ParameterBindings).</param>
    /// <param name="taskRoundPenalties">
    /// Aggregate-scoped Zero* penalties routed to this task-round, keyed by
    /// competitor (stringified CompetitorRef) — from
    /// <see cref="GetTaskRoundZeroPenalties"/>. Optional: null/empty is exactly
    /// the pre-WI-1 behaviour. Merged into the entry's own penalties at step 2c
    /// (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-1,
    /// D-A1: an aggregate-scoped Zero* record zeroes the named task-round via
    /// the same raw-stage engine path an entry-scoped one takes, not a third
    /// apply function). The map is keyed by COMPETITOR, so lookup is by the
    /// entry's subject — <c>entry.CompetitorRef</c>, never the dictionary key,
    /// which under reflights is the entry key (ReflightSelector.EntryKey).
    /// </param>
    /// <param name="declaredInstruments">
    /// The competition's declared reading instruments, resolved against at
    /// lookup evaluation. Default (empty) is a competition that declared none.
    /// </param>
    /// <param name="discretionaryZeros">
    /// Competitors (stringified CompetitorRef) a discretionary ZeroRound or
    /// ZeroTask zeroes in this task-round, from <see cref="GetDiscretionaryTaskRoundZeros"/>.
    /// Optional: null/empty is no discretionary zero.
    /// </param>
    public static GroupResult ScoreGroup(
        string groupRef,
        TaskDefinition task,
        ClassDefinition classDef,
        ImmutableDictionary<string, Entry> entries,
        IReadOnlyDictionary<string, MeasuredValue> parameterBindings,
        ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>? taskRoundPenalties = null,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default,
        ImmutableHashSet<string>? discretionaryZeros = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(classDef);
        ArgumentNullException.ThrowIfNull(entries);

        // 1. Resolve task parameters.
        var resolvedTask = ParameterResolver.ResolveTask(task, parameterBindings, classDef.Parameters);

        // 2. For each Entry: interpret flights, select, apply raw penalties.
        var taskResults = ImmutableDictionary.CreateBuilder<string, TaskResult>();

        foreach (var (competitorRef, entry) in entries)
        {
            // 2a. Resolve amendments for each flight → ResolvedMeasurements
            //     (issue #4: amendment resolution lives in the orchestrator).
            var interpretedFlights = InterpretAllFlights(entry, resolvedTask, declaredInstruments);

            // 2b. Select flights and assemble raw score. Annulment is checked
            //     inside FlightSelector.SelectAndScore.
            var taskResult = FlightSelector.SelectAndScore(
                entry, resolvedTask, interpretedFlights, declaredInstruments);

            // 2c. Apply raw penalties scoped to this Entry (Flight/Entry scope),
            //     plus any aggregate-scoped Zero* records routed to this
            //     task-round (WI-1/D-A1 — see the taskRoundPenalties doc). The
            //     Zero* dominance early-out in ApplyRawPenalties returns before
            //     its deduction loop, so a mixed-effect definition's
            //     DeductPoints half is never applied at this stage — the
            //     deduction still acts at the aggregate stage via
            //     GetAggregatePenalties/ApplyAggregatePenalties, which are
            //     unchanged: each half of the record acts once, in its own
            //     stage (D-A4, no double-count by construction).
            //
            //     The returned Disqualified flag (D-B1) rides on the TaskResult
            //     itself (D-B2) — flag-only, no score change — and Normalise's
            //     with-rebuilds preserve it, so the caller sees it in
            //     groupResult.Results and threads it to final assembly
            //     (kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md#wi-2).
            var entryPenalties = GetEntryPenalties(entry);

            // Subject-keyed merge: the map is per competitor, the entries dict
            // may be keyed by entry under reflights (see the param doc).
            var routed = taskRoundPenalties is not null
                && taskRoundPenalties.TryGetValue(entry.CompetitorRef.ToString(), out var zeros)
                    ? zeros
                    : [];

            var applied = PenaltyEngine.ApplyRawPenalties(
                taskResult, entryPenalties.AddRange(routed), classDef.Penalties);

            // D-B1's unpack must carry BOTH halves of the return: the result
            // AND the flag. `applied.Disqualified` is the raw stage's actioned
            // Disqualify (D-B1) — dropping it here would strand an entry-scoped
            // Disqualify record as a no-op again, the exact bug this story
            // closes. Stored on the TaskResult so normalisation's
            // `with`-rebuilds carry it out of ScoreGroup for the walk to
            // OR-accumulate into FinalCompetitorScore (D-B2).
            taskResult = applied.Result with { Disqualified = applied.Disqualified };

            // A discretionary zero acts as a declared Zero* does: at this stage, before normalisation.
            if (discretionaryZeros is not null && discretionaryZeros.Contains(entry.CompetitorRef.ToString()))
            {
                taskResult = PenaltyEngine.ZeroTaskRound(taskResult);
            }

            // 2d. Floor the task-round score where the definition states it
            //     (kanban/completed/minimum-score-floor.md WI-2) — e.g.
            //     F5J 5.5.11.12 f "where the score is negative (below zero), a
            //     zero score will be recorded". AFTER the raw penalties above,
            //     so the rulebook's "any penalty points applied in the round
            //     will remain effective" holds: a penalty that pushed the
            //     score to the floor is embodied in the recorded 0, not
            //     cancelled. Gated on the task's FloorAtZero datum — a task
            //     without it keeps the identity pass-through of
            //     deferred-decisions D4 (its negative raws pass untouched;
            //     comp 121's −2026 oracle), and NormalisationEngine's
            //     normalised-grain clamp is untouched. `<= 0m` with a literal
            //     0m, per the clamp's -0.0 lesson
            //     (kanban/completed/normalisation-lower-clamp.md D3).
            if (resolvedTask.FloorAtZero == true
                && taskResult.State == TaskResultState.Valid
                && taskResult.RawScore <= 0m)
            {
                taskResult = taskResult with { RawScore = 0m };
            }

            taskResults[competitorRef] = taskResult;
        }

        // 2e. Warn-through plausibility flags (kanban/backlog/
        //     turn-around-window-score-validation.md WI-1): per
        //     (competitorRef, taskResult), at most one ScoreWarning from the
        //     pure WindowPlausibility.Check — clean rows carry an empty array.
        //     No score field is touched here (or anywhere below): the diff on
        //     RawScore/PreNormalisationScores for any input is empty by
        //     construction. Computed from the pre-normalisation task results;
        //     Normalise's with-rebuilds preserve Selection, so the values are
        //     identical either side of step 3.
        var warningsBuilder = ImmutableDictionary.CreateBuilder<string, ImmutableArray<ScoreWarning>>();
        foreach (var (competitorRef, taskResult) in taskResults)
        {
            warningsBuilder[competitorRef] = WindowPlausibility.Check(
                resolvedTask, taskResult, competitorRef, groupRef, task.Code) is { } w
                ? [w]
                : [];
        }
        var warnings = warningsBuilder.ToImmutable();

        // 3. Normalise the group.
        var groupResult = NormalisationEngine.Normalise(
            groupRef, taskResults.ToImmutable(), resolvedTask, declaredInstruments);

        return groupResult with { Warnings = warnings };
    }

    /// <summary>
    /// Full competition result: walk every phase/round/task-round/group, score
    /// each group, aggregate per competitor with drops applied, apply aggregate
    /// penalties, and rank.
    /// </summary>
    /// <param name="competition">The competition, with its adopted rules and drawn structure.</param>
    /// <param name="entries">Every Entry in the competition, keyed by EntryId (EntryCollector's job to assemble).</param>
    /// <param name="declaredInstruments">
    /// The competition's declared set (tape-points-landing-seeds.md WI-3),
    /// shared across the walk's groups — a declaration binds a tape to a named
    /// metric competition-wide (owner decision 3). Default (empty) declares
    /// nothing. Callers holding the Competition pass
    /// <c>competition.DeclaredInstruments?.Instruments ?? []</c>.
    /// </param>
    public static Result<CompetitionResult> ScoreCompetition(
        Competition competition,
        IReadOnlyDictionary<EntryId, Entry> entries,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(entries);

        var classDef = competition.AdoptedRules.Definition;

        // competitorRef (string) → running total across every phase they score in.
        // Only phase 0 is ever drawn today (Competition.cs's DrawPhase), so this
        // sum is exactly that phase's aggregate — see the plan's Out of scope
        // note on LastPhaseReplaces/SplitByPromotion.
        var totalsByCompetitor = new Dictionary<string, decimal>();
        var preDropTotals = new Dictionary<string, decimal>();

        // The BestDroppedScore comparator's per-competitor figure
        // (tie-break-policy-in-class-definition.md D4): mirror-accumulated in
        // the phase loop beside the other two totals, as the MAX dropped cell
        // across phases. Multi-phase combination semantics are unreachable
        // today (only phase 0 is drawn) — same stance as the ranking story's
        // mirror-accumulate: do not invent special handling. No penalty
        // adjustment at final assembly: the dropped cell is a round-level
        // figure and aggregate penalties deduct once from the final score.
        var bestDroppedScores = new Dictionary<string, decimal>();

        // Per-competitor cumulative totals through each drawn round, built as
        // the walk visits phases in order: a round's figure is every earlier
        // phase's full aggregate plus this phase's aggregate over the rounds up
        // to that round, with the drop policy applied to that prefix.
        var roundTotalsByCompetitor = new Dictionary<string, List<RoundTotal>>();

        // Entry-scoped Disqualify flags (WI-2, D-B2): competitorRef → set when
        // any of their TaskResults anywhere in the walk came back flagged from
        // the raw-stage engine. OR-accumulated across the whole walk, all
        // phases, all reflight destinations, and ORed into
        // FinalCompetitorScore.Disqualified at final assembly alongside the
        // aggregate-stage flag. Flag-only (D-B2): no score change —
        // aggregate-stage Disqualify does not zero, so entry-scoped does not
        // either; RankingEngine excludes flagged competitors from placings.
        var rawDisqualified = new HashSet<string>();

        foreach (var phase in competition.Phases)
        {
            // Positional index into the class's ordered phase list, not a
            // PhaseDefinition.Ordinal lookup — the same convention
            // Competition.DrawPhase uses to mint Phase.Ordinal in the first place.
            var phaseDefinition = classDef.Phases[phase.Ordinal];
            var undroppableInfractions = UndroppableInfractionsOf(phaseDefinition);

            var roundData = ImmutableArray.CreateBuilder<RoundData>();
            var scoresByCompetitor = new Dictionary<string, List<TaskRoundScore>>();

            // D7 bookkeeping for this phase (reflight-aggregate-destination.md
            // WI-1): the walk's slot universe — every task-round the finding-5
            // filter let through, keyed (round, task ordinal, task code), which
            // is exactly the keying PhaseAggregator matches cells by — and
            // every emitted cell with the task-round that hosted it, so the
            // destination checks below can refuse loudly rather than let an
            // unmatched cell vanish inside PhaseAggregator's Aggregate.
            var walkedSlots = new HashSet<(int RoundOrdinal, int TaskOrdinal, string TaskCode)>();
            var emittedCells = new List<EmittedCell>();

            foreach (var round in phase.Rounds)
            {
                // Round-scoped, not task-round-scoped: ParameterBinding.RoundOrdinal
                // names Round.Ordinal (kanban/completed/per-round-parameter-bindings-plan.md).
                var bindings = FlattenParameterBindings(competition.ParameterBindings, phase.Ordinal, round.Ordinal);

                var taskRoundData = ImmutableArray.CreateBuilder<TaskRoundData>();

                foreach (var taskRound in round.TaskRounds)
                {
                    var taskRoundEntries = entries.Values
                        .Where(e => e.PhaseOrdinal == phase.Ordinal
                                 && e.RoundOrdinal == round.Ordinal
                                 && e.TaskRoundOrdinal == taskRound.Ordinal)
                        .ToList();

                    // Finding 5: no Entry anywhere in this task-round → it has
                    // not been flown yet. Omit it entirely rather than lying
                    // that it is Complete (which would hand a drop-worst policy
                    // a zero to spend on a round nobody has flown).
                    if (taskRoundEntries.Count == 0)
                        continue;

                    // The reflight shape guard (reflight-groups.md WI-6b, replacing the old
                    // score.reflightNotSupported refusal; destination-aware per
                    // reflight-aggregate-destination.md WI-1): each competitor's
                    // LIVE entries must satisfy the destination-aware law — per
                    // (competitor, task-round, destination), one entry of any
                    // role, or exactly one Original plus exactly one
                    // reflight-role entry, with every explicit counts-for naming
                    // an earlier round of the phase. ReflightSelector owns the
                    // shape law; this walks the guard per competitor.
                    foreach (var competitorGroup in taskRoundEntries.GroupBy(e => e.CompetitorRef))
                    {
                        var live = competitorGroup
                            .Where(e => e.Annulment is null)
                            .Select(e => (e.Role, e.CountsForRoundOrdinal))
                            .ToList();

                        if (!ReflightSelector.ShapePermits(round.Ordinal, live))
                        {
                            return Result<CompetitionResult>.Failure(
                                "score.reflightShapeUnsupported",
                                $"Competitor {competitorGroup.Key} holds {live.Count} live entries for "
                                + string.Create(CultureInfo.InvariantCulture, $"phase {phase.Ordinal}/round {round.Ordinal}/task-round {taskRound.Ordinal} ")
                                + $"(roles: {string.Join(", ", live.Select(e => e.Role))}; "
                                + "destinations: "
                                + $"{string.Join(", ", live.Select(e => e.CountsForRoundOrdinal ?? round.Ordinal))}). "
                                + "Expected, per destination: one entry of any role, or an Original "
                                + "paired with one reflight-role entry, with any explicit counts-for "
                                + "naming an earlier round of the phase.");
                        }
                    }

                    var taskDefinition = classDef.Phases
                        .SelectMany(p => p.Tasks)
                        .FirstOrDefault(t => t.Code == taskRound.TaskRef);

                    if (taskDefinition is null)
                    {
                        return Result<CompetitionResult>.Failure(
                            "score.taskNotDeclared",
                            $"Task-round references task '{taskRound.TaskRef}', which is not declared "
                            + "by the adopted class definition.");
                    }

                    walkedSlots.Add((round.Ordinal, taskRound.Ordinal, taskRound.TaskRef));

                    // Route this task-round's share of aggregate-scoped Zero*
                    // penalties into the raw stage (WI-1, D-A1/D-A2). Only
                    // task-rounds the walk actually reaches anchor zeros —
                    // skipped (entries-absent) task-rounds never get here.
                    var coordinate = new TaskRoundCoordinate(phase.Ordinal, round.Ordinal, taskRound.Ordinal);

                    var taskRoundZeroPenalties = GetTaskRoundZeroPenalties(competition.Penalties, classDef, coordinate);
                    var discretionaryZeros = GetDiscretionaryTaskRoundZeros(competition.Penalties, coordinate);
                    if (taskRoundZeroPenalties.IsFailure)
                    {
                        return Result<CompetitionResult>.Failure(
                            taskRoundZeroPenalties.Code!, taskRoundZeroPenalties.Message!, taskRoundZeroPenalties.Defects);
                    }

                    var reflightRule = taskDefinition.Reflight ?? classDef.Reflight;

                    // The CD rulings for this task-round, keyed by competitor
                    // (reflight-scoring-rulings.md WI-3b). GroupBy preserves
                    // within-group order and g.Last() is therefore the most
                    // recently LOGGED ruling — RR3 (last ruling wins) made
                    // code: Rulings folds in log order via ImmutableArray.Add.
                    // A competitor with no ruling is simply absent from the
                    // dictionary, so the collapse below passes a null ruled
                    // selection — byte-identical to the pre-ruling behaviour
                    // (RR1's regression guard).
                    var rulingByCompetitor = competition.Rulings
                        .Where(r => r.TaskRound.PhaseOrdinal == phase.Ordinal
                                 && r.TaskRound.RoundOrdinal == round.Ordinal
                                 && r.TaskRound.TaskRoundOrdinal == taskRound.Ordinal)
                        .GroupBy(r => r.CompetitorRef.ToString())
                        .ToDictionary(g => g.Key, g => g.Last());

                    // Candidates per competitor across every group of this
                    // task-round: one (role, destination, normalised score,
                    // raw-stage Disqualify flag) tuple per LIVE entry
                    // (reflight-aggregate-destination.md WI-1; the bool per
                    // WI-2, D-B2). The destination is the entry's counts-for
                    // round, resolved to the hosting round when null. The flag
                    // travels OUTSIDE ReflightSelector.Select — the collapse
                    // ORs it across a competitor's candidates per destination
                    // and the walk accumulates it per competitor, so a flag
                    // can never be lost by which candidate a rule selects.
                    // Candidate collection is per-entry (a competitor may hold
                    // several live entries in one group — the Original
                    // competing for the 1000 basis beside its reflight role,
                    // and comp-135's make-ups beside both, decision 3); the
                    // collapse to one score per (competitor, destination)
                    // happens after the group loop (invariant R1′).
                    var candidatesByCompetitor = new Dictionary<string, List<(ReflightRole Role, int Destination, decimal Score, bool Disqualified, bool Undroppable)>>();

                    foreach (var groupId in taskRound.Groups.Select(group => group.Id))
                    {
                        // Annulled entries are excluded from group scoring: they
                        // produce NoResult (FlightSelector step 0) and, more
                        // importantly, an annulled attempt alongside its live
                        // replacement is the F3F.1.5 shape — the replacement is
                        // the one that scores.
                        //
                        // Keyed BY ENTRY (finding 7): the old competitor-string
                        // key collides when a competitor holds two live entries
                        // in one group, which is the legal reflight shape.
                        var groupEntries = taskRoundEntries
                            .Where(e => e.GroupRef == groupId && e.Annulment is null)
                            .ToImmutableDictionary(e => ReflightSelector.EntryKey(e), e => e);

                        // A competitor drawn into a group with no Entry
                        // contributes no candidate — absent, not zero.
                        if (groupEntries.IsEmpty)
                            continue;

                        var groupResult = ScoreGroup(
                            groupId.ToString(), taskDefinition, classDef, groupEntries, bindings,
                            taskRoundZeroPenalties.Value, declaredInstruments, discretionaryZeros);

                        foreach (var (entryKey, taskResult) in groupResult.Results)
                        {
                            var entry = groupEntries[entryKey];
                            var competitorRef = entry.CompetitorRef.ToString();

                            // Flag-only Disqualify from the raw stage
                            // (D-B2) — TaskResult.Disqualified survives
                            // Normalise's with-rebuilds (WI-2 verification).
                            if (taskResult.Disqualified)
                                rawDisqualified.Add(competitorRef);

                            if (!candidatesByCompetitor.TryGetValue(competitorRef, out var list))
                            {
                                list = [];
                                candidatesByCompetitor[competitorRef] = list;
                            }

                            list.Add((entry.Role, entry.CountsForRoundOrdinal ?? round.Ordinal,
                                taskResult.RawScore, taskResult.Disqualified,
                                HasUndroppableInfraction(entry, undroppableInfractions)));
                        }
                    }

                    // Collapse to ONE TaskRoundScore per competitor per
                    // destination (invariant R1′ — reflight-aggregate-destination.md
                    // WI-1), so the aggregate's keying at the phase close cannot
                    // see a duplicate. Candidates group by destination; each
                    // destination's candidates collapse per the class's
                    // ReflightRule exactly as the two-role law always did — a
                    // single-candidate destination passes Select unchanged (the
                    // lone-make-up shape). The CD ruling (below) is passed to
                    // every destination but can only ever land on the one
                    // two-candidate destination: the shape law implies at most
                    // one Original per (competitor, task-round), and only an
                    // Original+reflight pair makes two candidates, so the
                    // ruling's destination is never ambiguous.
                    //
                    // TaskCode/TaskOrdinal stay the HOSTING task-round's — the
                    // flight is scored in the group that hosted it — while
                    // RoundOrdinal is the destination, which is what keys the
                    // cell into the destination round's ladder slot
                    // (PhaseAggregator matches by (RoundOrdinal, TaskOrdinal,
                    // TaskCode) and is deliberately unchanged, D8).
                    foreach (var (competitorRef, candidates) in candidatesByCompetitor)
                    {
                        // Absent → null → the selector behaves exactly as with
                        // no ruling at all (GetValueOrDefault on the ruling
                        // itself, not on a Selection enum — ReflightSelection's
                        // default member is Replacement, which would silently
                        // rule for everyone).
                        var ruled = rulingByCompetitor.GetValueOrDefault(competitorRef)?.Selection;

                        foreach (var destinationGroup in candidates.GroupBy(c => c.Destination))
                        {
                            var selected = ReflightSelector.Select(
                                [.. destinationGroup.Select(c => (c.Role, c.Score))], reflightRule, ruled);
                            if (selected.IsFailure)
                            {
                                return Result<CompetitionResult>.Failure(
                                    selected.Code!, selected.Message!, selected.Defects);
                            }

                            // The flag ORs across ALL this destination's
                            // candidates (WI-2, D-B2) — ReflightSelector.Select
                            // is untouched, so the collapse itself carries the
                            // flag outside the selection rule.
                            var destinationDisqualified =
                                destinationGroup.Any(c => c.Disqualified);
                            if (destinationDisqualified)
                                rawDisqualified.Add(competitorRef);

                            if (!scoresByCompetitor.TryGetValue(competitorRef, out var list))
                            {
                                list = [];
                                scoresByCompetitor[competitorRef] = list;
                            }

                            // The marker follows the entry the collapse selected;
                            // a re-flight that replaces the original leaves the
                            // original's penalties behind.
                            var selectedCandidate = destinationGroup.FirstOrDefault(
                                    c => c.Role != ReflightRole.Original && c.Score == selected.Value);
                            if (selectedCandidate == default)
                                selectedCandidate = destinationGroup.First(c => c.Score == selected.Value);

                            list.Add(new TaskRoundScore(
                                taskRound.TaskRef, destinationGroup.Key, taskRound.Ordinal, selected.Value,
                                selectedCandidate.Undroppable));

                            emittedCells.Add(new EmittedCell(
                                competitorRef,
                                destinationGroup.Key,
                                taskRound.TaskRef,
                                round.Ordinal,
                                taskRound.Ordinal));
                        }
                    }

                    // Total over the write-side states, with no `else`: the
                    // old one existed only because nothing could emit
                    // TaskRoundCompleted, so every state that was not
                    // Annulled collapsed to Complete by default
                    // (kanban/completed/task-round-lifecycle.md WI-4).
                    //
                    // Drawn/InProgress still score as Complete, but now as a
                    // deliberate choice rather than an artefact: this is the
                    // provisional leaderboard, and a task-round with entries
                    // present is scored on what has been captured so far.
                    // Entries-absent task-rounds never reach here at all —
                    // the finding-5 filter above skipped them.
                    var state = taskRound.State switch
                    {
                        Competitions.TaskRoundState.Annulled => TaskRoundState.Annulled,
                        Competitions.TaskRoundState.Complete => TaskRoundState.Complete,
                        Competitions.TaskRoundState.Drawn or Competitions.TaskRoundState.InProgress => TaskRoundState.Complete,
                        _ => throw new ArgumentOutOfRangeException(
                            nameof(competition), taskRound.State, "Unknown TaskRoundState."),
                    };

                    taskRoundData.Add(new TaskRoundData(taskRound.Ordinal, taskRound.TaskRef, state));
                }

                if (taskRoundData.Count > 0)
                    roundData.Add(new RoundData(round.Ordinal, taskRoundData.ToImmutable()));
            }

            var rounds = roundData.ToImmutable();

            // D7 (reflight-aggregate-destination.md): score-time validation,
            // after the walk and before aggregation — a make-up's destination
            // must resolve to a walked slot or scoring refuses, never silently
            // drops the cell (an unmatched allScores entry vanishes inside
            // PhaseAggregator's Aggregate today, which is exactly the silence
            // these three checks exist to make unrepresentable).
            var walkedRounds = walkedSlots.Select(s => s.RoundOrdinal).ToHashSet();

            foreach (var cell in emittedCells.Where(c => c.RoundOrdinal != c.HostingRoundOrdinal))
            {
                if (!phase.Rounds.Any(r => r.Ordinal == cell.RoundOrdinal))
                {
                    return Result<CompetitionResult>.Failure(
                        "score.reflightDestinationUnresolved",
                        string.Create(CultureInfo.InvariantCulture, $"Competitor {cell.CompetitorRef} has a score counting for round {cell.RoundOrdinal}, ")
                        + string.Create(CultureInfo.InvariantCulture, $"which does not exist in phase {phase.Ordinal} ")
                        + string.Create(CultureInfo.InvariantCulture, $"(flown in round {cell.HostingRoundOrdinal}/task-round {cell.HostingTaskRoundOrdinal})."));
                }

                if (!walkedRounds.Contains(cell.RoundOrdinal))
                {
                    return Result<CompetitionResult>.Failure(
                        "score.reflightDestinationUnresolved",
                        string.Create(CultureInfo.InvariantCulture, $"Competitor {cell.CompetitorRef} has a score counting for round {cell.RoundOrdinal}, ")
                        + "which was not walked — no entries anywhere in it, so the finding-5 filter dropped "
                        + string.Create(CultureInfo.InvariantCulture, $"it from the walk (flown in round {cell.HostingRoundOrdinal}/task-round ")
                        + string.Create(CultureInfo.InvariantCulture, $"{cell.HostingTaskRoundOrdinal})."));
                }

                if (!walkedSlots.Contains((cell.RoundOrdinal, cell.HostingTaskRoundOrdinal, cell.TaskCode)))
                {
                    return Result<CompetitionResult>.Failure(
                        "score.reflightDestinationTaskMismatch",
                        string.Create(CultureInfo.InvariantCulture, $"Competitor {cell.CompetitorRef}'s make-up flown in round {cell.HostingRoundOrdinal}")
                        + string.Create(CultureInfo.InvariantCulture, $"/task-round {cell.HostingTaskRoundOrdinal} counts for round {cell.RoundOrdinal}, ")
                        + string.Create(CultureInfo.InvariantCulture, $"whose task-round at (ordinal {cell.HostingTaskRoundOrdinal}, '{cell.TaskCode}') does ")
                        + "not match the hosting task-round — single-task rounds always match; a multi-task "
                        + "mismatch is unwitnessed and refused (D3).");
                }
            }

            var firstConflict = emittedCells
                .GroupBy(c => (c.CompetitorRef, c.RoundOrdinal, c.TaskCode))
                .FirstOrDefault(g => g.Count() > 1);
            if (firstConflict is { } conflict)
            {
                return Result<CompetitionResult>.Failure(
                    "score.reflightDestinationConflict",
                    $"Competitor {conflict.Key.CompetitorRef} holds {conflict.Count()} scores for one "
                    + string.Create(CultureInfo.InvariantCulture, $"destination slot (round {conflict.Key.RoundOrdinal}, task '{conflict.Key.TaskCode}') — ")
                    + "contributed by "
                    + string.Create(CultureInfo.InvariantCulture, $"{string.Join(", ", conflict.Select(c => string.Create(CultureInfo.InvariantCulture, $"round {c.HostingRoundOrdinal}/task-round {c.HostingTaskRoundOrdinal}")))}. ")
                    + "Merging scores for one destination across task-rounds is unwitnessed and refused (D3).");
            }

            foreach (var (competitorRef, scores) in scoresByCompetitor)
            {
                var allScores = scores
                    .Select((score, index) => (score, index))
                    .ToDictionary(x => string.Create(CultureInfo.InvariantCulture, $"{x.score.RoundOrdinal}|{x.score.TaskOrdinal}|{x.index}"), x => x.score);

                var phaseScores = Aggregate(competitorRef, phaseDefinition, rounds, allScores);

                // Every phase walked before this one, so a round's running
                // total carries them in full while this phase's own rounds are
                // counted only up to that round.
                var priorPhases = totalsByCompetitor.GetValueOrDefault(competitorRef);

                if (!roundTotalsByCompetitor.TryGetValue(competitorRef, out var roundTotals))
                {
                    roundTotals = [];
                    roundTotalsByCompetitor[competitorRef] = roundTotals;
                }

                foreach (var roundOrdinal in phase.Rounds.Select(r => r.Ordinal).Distinct().Order())
                {
                    var prefix = rounds.Where(r => r.RoundOrdinal <= roundOrdinal).ToImmutableArray();
                    roundTotals.Add(new RoundTotal(
                        phase.Ordinal,
                        roundOrdinal,
                        priorPhases + Aggregate(competitorRef, phaseDefinition, prefix, allScores).Aggregate));
                }

                totalsByCompetitor[competitorRef] =
                    priorPhases + phaseScores.Aggregate;
                preDropTotals[competitorRef] =
                    preDropTotals.GetValueOrDefault(competitorRef) + phaseScores.PreDropAggregate;
                bestDroppedScores[competitorRef] =
                    Math.Max(bestDroppedScores.GetValueOrDefault(competitorRef), phaseScores.BestDroppedAggregate);
            }
        }

        var finalScores = ImmutableArray.CreateBuilder<FinalCompetitorScore>(totalsByCompetitor.Count);
        var roundTotalsBuilder = ImmutableDictionary.CreateBuilder<string, ImmutableArray<RoundTotal>>();

        foreach (var (competitorRef, totalScore) in totalsByCompetitor)
        {
            // Subject-filtered: a Competition/TaskRound-scoped penalty names the
            // competitor it is against (Penalty.CompetitorRef), so each
            // competitor is deducted only their own penalties — never the whole
            // field's. See kanban/completed/annul-and-penalise-the-second-entry-thread.md
            // finding 2: before the subject field existed, every aggregate
            // penalty hit every competitor.
            var aggregatePenalties = GetAggregatePenalties(competition.Penalties, competitorRef);
            var penaltyResult = PenaltyEngine.ApplyAggregatePenalties(totalScore, aggregatePenalties, classDef.Penalties);
            var discretionary = GetDiscretionaryAggregate(competition.Penalties, competitorRef);
            var deduction = penaltyResult.Deduction + discretionary.Deduction;

            // Competition-grain floor (competition-total-floor-and-fai-floor-audit.md;
            // owner decision 2026-09-30: class-level datum, applies corpus-wide
            // including the fly-off — fly-off totals floor uniformly with
            // everything else). FAI F5J 5.5.11.12 n: "In case the total score
            // after deduction of the penalties is negative, a zero (0) score
            // will be recorded". Score and PreDropScore floor TOGETHER, both
            // being the same "total after deduction" at different drop stages
            // (a floored Score beside a negative PreDropScore would corrupt the
            // display-ladder rung 2 countback; GS floors the final score,
            // Rpt_Results_Overall_MOD.vb:2690-2712). Unfloored classes keep
            // today's subtract-once behaviour. `<= 0m` with a literal 0m, per
            // the clamp's −0.0 lesson
            // (kanban/completed/normalisation-lower-clamp.md D3).
            var net = totalScore - deduction;
            var floorAtZero = classDef.FloorTotalAtZero == true;
            var finalScore = floorAtZero && net <= 0m ? 0m : net;
            var preNet = preDropTotals.GetValueOrDefault(competitorRef) - deduction;
            var finalPreDropScore = floorAtZero && preNet <= 0m ? 0m : preNet;

            // Each round's running total carries the same aggregate deduction
            // as the final score, floored alike, so the last drawn round equals
            // the final score exactly.
            roundTotalsBuilder[competitorRef] =
                [.. roundTotalsByCompetitor.GetValueOrDefault(competitorRef, []).Select(total =>
                {
                    var netAtRound = total.Score - deduction;
                    return total with { Score = floorAtZero && netAtRound <= 0m ? 0m : netAtRound };
                })];

            finalScores.Add(new FinalCompetitorScore(
                CompetitorRef: competitorRef,
                Score: finalScore,
                PreDropScore: finalPreDropScore,
                // D4: no penalty adjustment — the max dropped cell is a
                // round-level figure; the prior art subtracts from
                // total-scale keys only.
                BestDroppedScore: bestDroppedScores.GetValueOrDefault(competitorRef),
                // Aggregate-stage Disqualify (above) ORed with the raw-stage
                // entry-scoped flag threaded through the walk (WI-2, D-B2).
                Disqualified: penaltyResult.Disqualified || discretionary.Disqualified || rawDisqualified.Contains(competitorRef)));
        }

        // PromotionRule "appears only on a phase after the first"
        // (PhaseDefinition's doc comment) — the same phases[1] read
        // ScoreCompetition always used, kept for when a second phase exists.
        var promotion = classDef.Phases.Length > 1 ? classDef.Phases[1].Promotion : null;

        // The tie-break policy of the ranking phase — Phases[0]'s, the only
        // reachable ranking today (D9): an empty qualifying-positions map,
        // since no second phase can be drawn to supply prior placings. The
        // per-phase orchestration a multi-phase ranking would need belongs to
        // future multi-phase contest flow.
        //
        // The recorded outcomes for the ranking phase
        // (operational-tie-break-resolution story D4/D9: positional index 0
        // today, the D9 single-phase stance), CompetitorId → its string form
        // (the finding-3 idiom's inverse). No ScoreCompetition signature
        // change — the outcomes are folded state on the competition, like
        // Penalties.
        var resolvedOutcomes = competition.TieBreakOutcomes
            .Where(o => o.PhaseOrdinal == 0)
            .Select(o => new ResolvedTieBreakOutcome(
                o.Directive,
                o.Placings.ToImmutableDictionary(
                    p => p.CompetitorRef.ToString(),
                    p => p.PlaceInGroup)))
            .ToImmutableArray();
        var ranked = Rank(finalScores.ToImmutable(), classDef.FinalRanking, promotion,
            new TieBreakContext(
                classDef.Phases[0].TieBreaks,
                [],
                resolvedOutcomes));

        return Result<CompetitionResult>.Success(
            ranked with { RoundTotals = roundTotalsBuilder.ToImmutable() });
    }

    // ---------------------------------------------------- D7 bookkeeping

    /// <summary>
    /// One TaskRoundScore emitted by the walk, with the task-round that hosted
    /// it — D7's raw material. <see cref="RoundOrdinal"/> is the round the cell
    /// aggregates into (the entry's counts-for round, or the hosting round when
    /// null); a cell whose RoundOrdinal differs from its hosting round is the
    /// destination-keyed make-up cell the checks below resolve.
    /// </summary>
    private sealed record EmittedCell(
        string CompetitorRef,
        int RoundOrdinal,
        string TaskCode,
        int HostingRoundOrdinal,
        int HostingTaskRoundOrdinal);

    // ---------------------------------------------------- parameter bindings

    /// <summary>
    /// Flattens Competition.ParameterBindings to one value per parameter name,
    /// the one place every caller (Competition.DrawPhase, Competition.OpenEntry,
    /// Application.Entries.TaskResolver, Application.Queries.Scoring.ScoreTaskRound,
    /// ScoreCompetition below) does it. Resolution order — Appendix A of
    /// kanban/completed/catalogue-choice-draws-plan.md, discharged by
    /// kanban/completed/per-round-parameter-bindings-plan.md: for the queried
    /// (phaseOrdinal, roundOrdinal), the last binding scoped to exactly that
    /// round wins; failing that, the last unscoped binding; failing that, the
    /// parameter is simply absent from the result (ParameterResolver falls back
    /// to the declared default, or throws). Omitting both arguments — every
    /// caller that cannot yet know a round, i.e. DrawPhase building rounds that
    /// do not exist yet — degrades to "unscoped bindings only", exactly today's
    /// behaviour, since a round-scoped binding never matches a null round.
    /// </summary>
    public static IReadOnlyDictionary<string, MeasuredValue> FlattenParameterBindings(
        ImmutableArray<ParameterBinding> bindings, int? phaseOrdinal = null, int? roundOrdinal = null)
    {
        var result = new Dictionary<string, MeasuredValue>();

        foreach (var group in bindings.GroupBy(b => b.ParameterName))
        {
            var roundScoped = group
                .Where(b => b.RoundOrdinal is not null && b.PhaseOrdinal == phaseOrdinal && b.RoundOrdinal == roundOrdinal)
                .ToImmutableArray();

            var chosen = roundScoped.IsEmpty
                ? group.LastOrDefault(b => b.RoundOrdinal is null)
                : roundScoped[^1];

            if (chosen is not null)
            {
                result[group.Key] = chosen.BoundValue;
            }
        }

        return result;
    }

    // ---------------------------------------------------- amendment resolution

    /// <summary>
    /// Resolve the effective measurements for every Flight in an Entry, in
    /// sequence order, and interpret each through the task's raw score terms.
    /// Delegates to <see cref="FlightMetricResolution.InterpretAllFlights"/>
    /// (kanban/completed/metric-absence-semantics.md WI-1): this is the
    /// single measurement-resolution point, where the task's declared absence
    /// semantics (assumed values, pending flights) are applied before any
    /// interpretation.
    /// </summary>
    private static ImmutableArray<InterpretedFlight> InterpretAllFlights(
        Entry entry,
        ResolvedTask task,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default) =>
        FlightMetricResolution.InterpretAllFlights(entry, task, declaredInstruments);

    // ---------------------------------------------------- penalty routing

    /// <summary>
    /// Extract Flight/Entry-scoped penalties from an Entry, grouped by
    /// infraction type and flight sequence (for Flight scope) — one recorded
    /// Penalty is one occurrence (finding 4). Flight-scoped penalties are
    /// grouped per flight attempt; Entry-scoped penalties (null FlightSequence)
    /// form their own group. This implements per-attempt exclusion-group
    /// semantics (kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md).
    /// </summary>
    private static ImmutableArray<RecordedPenalty> GetEntryPenalties(Entry entry) =>
        [.. entry.Penalties
            .Where(p => p.Scope is PenaltyScope.Flight or PenaltyScope.Entry)
            .GroupBy(p => (Infraction: DeclaredInfraction(p), p.FlightSequence))
            .Select(g => new RecordedPenalty(g.Key.Infraction, g.Key.FlightSequence, g.Count()))];

    private static HashSet<string> UndroppableInfractionsOf(PhaseDefinition phase) =>
        phase.Drops
            .Where(drop => drop.UndroppableInfractions is not null)
            .SelectMany(drop => drop.UndroppableInfractions!.Value)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Whether the entry carries a flight- or entry-scope penalty that the phase's
    /// drop policies list as undroppable.
    /// </summary>
    public static bool IsUndroppable(Entry entry, PhaseDefinition phase)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(phase);
        return HasUndroppableInfraction(entry, UndroppableInfractionsOf(phase));
    }

    // Task-round and competition scope never mark: a re-flight annuls the
    // task-round, so a marker there would outlive the attempt it came from.
    private static bool HasUndroppableInfraction(Entry entry, HashSet<string> infractions) =>
        infractions.Count > 0
        && entry.Penalties.Any(p => p.Scope is PenaltyScope.Flight or PenaltyScope.Entry
            && p.InfractionType is { } code && infractions.Contains(code));

    /// <summary>
    /// The per-competitor map of aggregate-scoped Zero* penalties that anchor to
    /// one task-round (WI-1, D-A2) — the routing input <see cref="ScoreGroup"/>
    /// merges at its raw stage. A record qualifies when:
    /// <list type="bullet">
    /// <item>its recorded scope is TaskRound or Competition (aggregate scope),</item>
    /// <item>the class definition matching its infraction type (first match
    /// wins, mirroring PenaltyEngine.BuildDefinitionLookup) carries at least one
    /// ZeroFlight/ZeroRound/ZeroTask effect — keyed off <c>PenaltyEffect</c>
    /// values generically, never on a class (NFR-1),</item>
    /// <item>its <see cref="Penalty.TaskRound"/> coordinate equals
    /// <paramref name="coordinate"/> component-wise — the task-round the record
    /// names is the one that zeroes (D-A2), and</item>
    /// <item>it names a subject (<c>CompetitorRef</c>, same filter as
    /// GetAggregatePenalties — one competitor's penalty never hits the field).</item>
    /// </list>
    /// A Zero*-carrying record with a NULL coordinate cannot be anchored to any
    /// task-round: refused loudly here (D-A3 read-side safety net for events
    /// already in the log — the write side now rejects them at
    /// <c>Competition.RecordPenalty</c>), never skipped.
    /// One record is one occurrence; occurrences are grouped per competitor and
    /// infraction type, the same shape GetEntryPenalties produces.
    /// GetAggregatePenalties/ApplyAggregatePenalties are unchanged: the
    /// aggregate stage ignores Zero* effects, so no effect acts twice (D-A4).
    /// </summary>
    public static Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>> GetTaskRoundZeroPenalties(
        ImmutableArray<Penalty> competitionPenalties,
        ClassDefinition classDef,
        TaskRoundCoordinate coordinate)
    {
        ArgumentNullException.ThrowIfNull(classDef);

        // First-match-wins, same lookup discipline PenaltyEngine builds for both
        // of its stages.
        var defLookup = new Dictionary<string, PenaltyDefinition>();
        foreach (var def in classDef.Penalties)
        {
            defLookup.TryAdd(def.InfractionType, def);
        }

        static bool CarriesZeroEffect(PenaltyDefinition def) =>
            def.Effects.Any(e => e.Effect is PenaltyEffect.ZeroFlight
                                            or PenaltyEffect.ZeroRound
                                            or PenaltyEffect.ZeroTask);

        // Read-side safety net (D-A3): a Zero*-carrying aggregate record with no
        // coordinate would silently zero nothing if skipped — refuse instead.
        foreach (var p in competitionPenalties.Where(p =>
                     p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition))
        {
            if (p.InfractionType is { } infraction
                && defLookup.TryGetValue(infraction, out var def)
                && CarriesZeroEffect(def)
                && p.TaskRound is null)
            {
                return Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>>.Failure(
                    "score.zeroEffectUnanchored",
                    $"Penalty '{p.InfractionType}' against competitor "
                    + $"{p.CompetitorRef!.Value} (scope {p.Scope}) carries a zeroing effect but names no "
                    + "task-round — a zeroing rule always names the round it zeroes, so the record "
                    + "cannot be anchored and scoring refuses rather than zero nothing.");
            }
        }

        var map = competitionPenalties
            .Where(p => p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition
                && p.InfractionType is { } infraction
                && defLookup.TryGetValue(infraction, out var def) && CarriesZeroEffect(def)
                && p.TaskRound == coordinate
                && p.CompetitorRef is not null)
            .GroupBy(p => p.CompetitorRef!.Value.ToString())
            .ToImmutableDictionary(
                g => g.Key,
                g => g.GroupBy(p => DeclaredInfraction(p))
                    .Select(t => new RecordedPenalty(t.Key, null, t.Count())) // Aggregate-scoped penalties have no FlightSequence
                    .ToImmutableArray());

        return Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>>.Success(map);
    }

    /// <summary>
    /// Extract TaskRound/Competition-scoped penalties from the Competition
    /// aggregate, grouped by infraction type and counted — filtered to the one
    /// <paramref name="competitorRef"/> that is their subject. Since the Penalty
    /// payload gained a <c>CompetitorRef</c>
    /// (kanban/completed/annul-and-penalise-the-second-entry-thread.md), an
    /// aggregate penalty applies to its subject alone, never uniformly to the
    /// whole field.
    /// </summary>
    private static ImmutableArray<RecordedPenalty> GetAggregatePenalties(
        ImmutableArray<Penalty> competitionPenalties, string competitorRef) =>
        [.. competitionPenalties
            .Where(p => p.Discretionary is null
                        && p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition
                        && p.CompetitorRef is { } subject && subject.ToString() == competitorRef)
            .GroupBy(p => DeclaredInfraction(p))
            .Select(g => new RecordedPenalty(g.Key, null, g.Count()))]; // Aggregate-scoped penalties have no FlightSequence

    /// <summary>
    /// The competitors a discretionary ZeroRound or ZeroTask zeroes in one
    /// task-round. Like a declared Zero*, it acts there only, before normalisation.
    /// </summary>
    public static ImmutableHashSet<string> GetDiscretionaryTaskRoundZeros(
        ImmutableArray<Penalty> competitionPenalties,
        TaskRoundCoordinate coordinate) =>
        [.. competitionPenalties
            .Where(p => p.Discretionary is { Effect: PenaltyEffect.ZeroRound or PenaltyEffect.ZeroTask }
                        && p.TaskRound == coordinate)
            .Select(p => p.CompetitorRef)
            .OfType<CompetitorId>()
            .Select(c => c.ToString())];

    /// <summary>
    /// The competitor's discretionary points deduction and disqualification at the
    /// final aggregate: taken from the normalised total after the drop, on every
    /// task (C.19.1; general rule §6). The class floor, where it has one, applies
    /// afterwards. Each record counts once: nothing is grouped or excluded.
    /// </summary>
    private static (decimal Deduction, bool Disqualified) GetDiscretionaryAggregate(
        ImmutableArray<Penalty> competitionPenalties, string competitorRef)
    {
        var effects = competitionPenalties
            .Where(p => p.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition)
            .Where(p => p.CompetitorRef is { } subject && subject.ToString() == competitorRef)
            .Select(p => p.Discretionary)
            .OfType<PenaltyEffectSpec>()
            .ToList();

        var deduction = effects
            .Where(e => e.Effect == PenaltyEffect.DeductPoints)
            .Sum(e => e.Points ?? 0m);
        return (deduction, effects.Exists(e => e.Effect == PenaltyEffect.Disqualify));
    }

    // A declared penalty always names its class infraction. Competition and Entry
    // refuse a declared penalty without one, so only discretionary records lack it.
    private static string DeclaredInfraction(Penalty penalty) =>
        penalty.InfractionType ?? throw new InvalidOperationException("A declared penalty names its infraction type.");
}
