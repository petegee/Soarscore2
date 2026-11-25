using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

public static partial class ScoringService
{
    /// <summary>
    /// Score one entry through the raw stage: interpret its flights, select and
    /// score, then apply entry- and task-round-scoped raw penalties, any
    /// discretionary zero, and the task's floor-at-zero.
    /// </summary>
    private static TaskResult ScoreEntry(
        Entry entry,
        ResolvedTask resolvedTask,
        ClassDefinition classDef,
        ImmutableArray<RecordedPenalty> routedTaskRoundZeros,
        ImmutableArray<DeclaredInstrument> declaredInstruments,
        ImmutableHashSet<string>? discretionaryZeros)
    {
        // 2a. Resolve amendments for each flight before interpretation.
        var interpretedFlights = InterpretAllFlights(entry, resolvedTask, declaredInstruments);

        // 2b. Select flights and assemble raw score. Annulment is handled inside
        //     FlightSelector.SelectAndScore.
        var taskResult = FlightSelector.SelectAndScore(
            entry, resolvedTask, interpretedFlights, declaredInstruments);

        // 2c. Apply this entry's raw Flight/Entry-scoped penalties plus any
        //     aggregate-scoped Zero* routed to this task-round. Each half of a
        //     mixed-effect record acts once, in its own stage; the DeductPoints
        //     half still acts at the aggregate stage.
        var entryPenalties = GetEntryPenalties(entry);
        var applied = PenaltyEngine.ApplyRawPenalties(
            taskResult, entryPenalties.AddRange(routedTaskRoundZeros), classDef.Penalties);

        // The raw stage's actioned Disqualify flag rides on the TaskResult so
        // Normalise's with-rebuilds carry it out for the caller to OR-accumulate.
        taskResult = applied.Result with { Disqualified = applied.Disqualified };

        // A discretionary zero acts as a declared Zero* does: at this stage,
        // before normalisation.
        if (discretionaryZeros is not null && entry.DummyLabel is null && discretionaryZeros.Contains(entry.CompetitorRef.ToString()))
        {
            taskResult = PenaltyEngine.ZeroTaskRound(taskResult);
        }

        // 2d. Floor the task-round score where the task states it, after the raw
        //     penalties so a penalty that reached the floor stays embodied in the
        //     recorded zero. F5J 5.5.11.12 f: where the score is negative, a zero
        //     score is recorded. A task without FloorAtZero keeps its negative raws.
        if (resolvedTask.FloorAtZero == true
            && taskResult.State == TaskResultState.Valid
            && taskResult.RawScore <= 0m)
        {
            taskResult = taskResult with { RawScore = 0m };
        }

        return taskResult;
    }

    /// <summary>
    /// Per-entry plausibility warnings from the pre-normalisation task results,
    /// at most one per entry. Diagnostic only — no score field is touched.
    /// </summary>
    private static ImmutableDictionary<string, ImmutableArray<ScoreWarning>> ComputeWarnings(
        ResolvedTask resolvedTask,
        string taskCode,
        ImmutableDictionary<string, TaskResult> taskResults,
        string groupRef)
    {
        var warningsBuilder = ImmutableDictionary.CreateBuilder<string, ImmutableArray<ScoreWarning>>();
        foreach (var (competitorRef, taskResult) in taskResults)
        {
            warningsBuilder[competitorRef] = WindowPlausibility.Check(
                resolvedTask, taskResult, competitorRef, groupRef, taskCode) is { } w
                ? [w]
                : [];
        }

        return warningsBuilder.ToImmutable();
    }

    /// <summary>
    /// Walk one phase: score every round, validate the reflight destinations,
    /// then aggregate each competitor's phase scores into the running totals.
    /// </summary>
    private static Result<bool> ScorePhase(
        Competition competition,
        ClassDefinition classDef,
        Phase phase,
        IReadOnlyDictionary<EntryId, Entry> entries,
        ImmutableArray<DeclaredInstrument> declaredInstruments,
        RunningTotals running)
    {
        // Positional index into the class's ordered phase list, not a
        // PhaseDefinition.Ordinal lookup — the same convention DrawPhase uses to
        // mint Phase.Ordinal in the first place.
        var phaseDefinition = classDef.Phases[phase.Ordinal];

        var walk = new PhaseWalk
        {
            Competition = competition,
            ClassDef = classDef,
            Phase = phase,
            Entries = entries,
            DeclaredInstruments = declaredInstruments,
            UndroppableInfractions = UndroppableInfractionsOf(phaseDefinition),
        };

        var roundData = ImmutableArray.CreateBuilder<RoundData>();
        foreach (var round in phase.Rounds)
        {
            var roundResult = WalkRound(walk, round, running);
            if (roundResult.IsFailure)
            {
                return Result<bool>.Failure(roundResult.Code!, roundResult.Message!, roundResult.Defects);
            }

            if (roundResult.Value is { } roundInfo)
            {
                roundData.Add(roundInfo);
            }
        }

        var rounds = roundData.ToImmutable();

        // Score-time reflight-destination validation: a make-up's destination must
        // resolve to a walked slot, or scoring refuses rather than silently
        // dropping the cell inside PhaseAggregator's Aggregate.
        var validated = ValidateEmittedCells(phase, walk);
        if (validated.IsFailure)
        {
            return Result<bool>.Failure(validated.Code!, validated.Message!, validated.Defects);
        }

        AggregatePhaseScores(phase, phaseDefinition, rounds, walk, running);
        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Walk one round: score each task-round that has entries, returning the
    /// round's data (null when nothing was flown, so it is omitted entirely).
    /// </summary>
    private static Result<RoundData?> WalkRound(
        PhaseWalk walk, Round round, RunningTotals running)
    {
        // Round-scoped, not task-round-scoped: ParameterBinding.RoundOrdinal
        // names Round.Ordinal.
        var bindings = FlattenParameterBindings(walk.Competition.ParameterBindings, walk.Phase.Ordinal, round.Ordinal);
        var taskRoundData = ImmutableArray.CreateBuilder<TaskRoundData>();

        foreach (var taskRound in round.TaskRounds)
        {
            var taskRoundResult = WalkTaskRound(walk, round, taskRound, bindings, running);
            if (taskRoundResult.IsFailure)
            {
                return Result<RoundData?>.Failure(
                    taskRoundResult.Code!, taskRoundResult.Message!, taskRoundResult.Defects);
            }

            if (taskRoundResult.Value is { } scored)
            {
                taskRoundData.Add(scored);
            }
        }

        // A round with no task-round data was not flown; omit it rather than
        // record an empty round.
        return Result<RoundData?>.Success(
            taskRoundData.Count > 0
                ? new RoundData(round.Ordinal, taskRoundData.ToImmutable())
                : null);
    }

    /// <summary>
    /// Walk one task-round: check the reflight shape, route this task-round's
    /// Zero* penalties, score every group into candidates, collapse the
    /// candidates to one score per (competitor, destination), and return the
    /// task-round's data (null when no entry was flown).
    /// </summary>
    private static Result<TaskRoundData?> WalkTaskRound(
        PhaseWalk walk,
        Round round,
        TaskRound taskRound,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        RunningTotals running)
    {
        var taskRoundEntries = walk.Entries.Values
            .Where(e => e.PhaseOrdinal == walk.Phase.Ordinal
                     && e.RoundOrdinal == round.Ordinal
                     && e.TaskRoundOrdinal == taskRound.Ordinal)
            .ToList();

        // Finding 5: no Entry anywhere in this task-round means it has not been
        // flown yet. Omit it rather than lying that it is Complete, which would
        // hand a drop-worst policy a zero to spend on a round nobody has flown.
        if (taskRoundEntries.Count == 0)
        {
            return Result<TaskRoundData?>.Success(null);
        }

        var shapeFailure = ValidateReflightShape(walk, round, taskRound, taskRoundEntries);
        if (shapeFailure.IsFailure)
        {
            return Result<TaskRoundData?>.Failure(shapeFailure.Code!, shapeFailure.Message!, shapeFailure.Defects);
        }

        var taskDefinition = walk.ClassDef.Phases
            .SelectMany(p => p.Tasks)
            .FirstOrDefault(t => t.Code == taskRound.TaskRef);

        if (taskDefinition is null)
        {
            return Result<TaskRoundData?>.Failure(
                "score.taskNotDeclared",
                $"Task-round references task '{taskRound.TaskRef}', which is not declared "
                + "by the adopted class definition.");
        }

        walk.WalkedSlots.Add((round.Ordinal, taskRound.Ordinal, taskRound.TaskRef));

        // Route this task-round's share of aggregate-scoped Zero* penalties into
        // the raw stage. Only task-rounds the walk reaches anchor zeros — a
        // skipped (entries-absent) task-round never gets here.
        var coordinate = new TaskRoundCoordinate(walk.Phase.Ordinal, round.Ordinal, taskRound.Ordinal);

        var taskRoundZeroPenalties = GetTaskRoundZeroPenalties(walk.Competition.Penalties, walk.ClassDef, coordinate);
        var discretionaryZeros = GetDiscretionaryTaskRoundZeros(walk.Competition.Penalties, coordinate);
        if (taskRoundZeroPenalties.IsFailure)
        {
            return Result<TaskRoundData?>.Failure(
                taskRoundZeroPenalties.Code!, taskRoundZeroPenalties.Message!, taskRoundZeroPenalties.Defects);
        }

        var reflightRule = taskDefinition.Reflight ?? walk.ClassDef.Reflight;

        // One candidate per LIVE entry, collected per competitor across every
        // group; the collapse to one score per (competitor, destination) happens
        // after the group loop.
        var candidatesByCompetitor = new Dictionary<string, List<(ReflightRole Role, int Destination, decimal Score, bool Disqualified, bool Undroppable)>>();

        CollectCandidates(
            walk, round, taskRound, taskRoundEntries, taskDefinition, bindings,
            taskRoundZeroPenalties.Value, discretionaryZeros, candidatesByCompetitor, running);

        var collapsed = CollapseCandidates(walk, round, taskRound, candidatesByCompetitor, reflightRule, running);
        if (collapsed.IsFailure)
        {
            return Result<TaskRoundData?>.Failure(collapsed.Code!, collapsed.Message!, collapsed.Defects);
        }

        return Result<TaskRoundData?>.Success(new TaskRoundData(
            taskRound.Ordinal, taskRound.TaskRef, MapTaskRoundState(taskRound.State)));
    }

    // Score every group of the task-round into one candidate per LIVE entry,
    // collected per competitor across groups; the collapse to one score per
    // (competitor, destination) happens after this loop.
    private static void CollectCandidates(
        PhaseWalk walk,
        Round round,
        TaskRound taskRound,
        List<Entry> taskRoundEntries,
        TaskDefinition taskDefinition,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableDictionary<string, ImmutableArray<RecordedPenalty>> taskRoundZeroPenalties,
        ImmutableHashSet<string>? discretionaryZeros,
        Dictionary<string, List<(ReflightRole Role, int Destination, decimal Score, bool Disqualified, bool Undroppable)>> candidatesByCompetitor,
        RunningTotals running)
    {
        foreach (var groupId in taskRound.Groups.Select(group => group.Id))
        {
            // Annulled entries are excluded from group scoring — an annulled
            // attempt alongside its live replacement is the shape the replacement
            // is meant to score. Keyed BY ENTRY: the competitor-string key
            // collides when a competitor holds two live entries in one group,
            // which is the legal reflight shape.
            var groupEntries = taskRoundEntries
                .Where(e => e.GroupRef == groupId && e.Annulment is null)
                .ToImmutableDictionary(e => ReflightSelector.EntryKey(e), e => e);

            // A competitor drawn into a group with no Entry contributes no
            // candidate — absent, not zero.
            if (groupEntries.IsEmpty)
            {
                continue;
            }

            var groupResult = ScoreGroup(
                groupId.ToString(), taskDefinition, walk.ClassDef, groupEntries, bindings,
                taskRoundZeroPenalties, walk.DeclaredInstruments, discretionaryZeros);

            foreach (var (entryKey, taskResult) in groupResult.Results)
            {
                var entry = groupEntries[entryKey];

                // A dummy flight normalises with its group but scores nothing for its flyer.
                if (entry.DummyLabel is not null)
                {
                    continue;
                }

                var competitorRef = entry.CompetitorRef.ToString();

                // The raw-stage Disqualify flag rides on the TaskResult and is
                // OR-accumulated per competitor across the whole walk.
                if (taskResult.Disqualified)
                {
                    running.RawDisqualified.Add(competitorRef);
                }

                if (!candidatesByCompetitor.TryGetValue(competitorRef, out var list))
                {
                    list = [];
                    candidatesByCompetitor[competitorRef] = list;
                }

                list.Add((entry.Role, entry.CountsForRoundOrdinal ?? round.Ordinal,
                    taskResult.RawScore, taskResult.Disqualified,
                    HasUndroppableInfraction(entry, walk.UndroppableInfractions)));
            }
        }
    }

    // Collapse the per-competitor candidates to ONE TaskRoundScore per (competitor,
    // destination) so the aggregate's keying cannot see a duplicate. Each
    // destination's candidates collapse per the class's ReflightRule exactly as
    // the two-role law always did; a single-candidate destination passes Select
    // unchanged. TaskCode/TaskOrdinal stay the HOSTING task-round's while
    // RoundOrdinal is the destination, which keys the cell into the destination
    // round's ladder slot.
    private static Result<bool> CollapseCandidates(
        PhaseWalk walk,
        Round round,
        TaskRound taskRound,
        Dictionary<string, List<(ReflightRole Role, int Destination, decimal Score, bool Disqualified, bool Undroppable)>> candidatesByCompetitor,
        ReflightRule reflightRule,
        RunningTotals running)
    {
        // The CD rulings for this task-round, keyed by competitor. GroupBy
        // preserves within-group order, so Last() is the most recently logged
        // ruling (last ruling wins); a competitor with no ruling is absent.
        var rulingByCompetitor = walk.Competition.Rulings
            .Where(r => r.TaskRound.PhaseOrdinal == walk.Phase.Ordinal
                     && r.TaskRound.RoundOrdinal == round.Ordinal
                     && r.TaskRound.TaskRoundOrdinal == taskRound.Ordinal)
            .GroupBy(r => r.CompetitorRef.ToString())
            .ToDictionary(g => g.Key, g => g.Last());

        foreach (var (competitorRef, candidates) in candidatesByCompetitor)
        {
            // Absent ruling → null → the selector behaves exactly as with no
            // ruling at all; the null check is on the ruling itself, since
            // ReflightSelection's default member would silently rule for everyone.
            var ruled = rulingByCompetitor.GetValueOrDefault(competitorRef)?.Selection;

            foreach (var destinationGroup in candidates.GroupBy(c => c.Destination))
            {
                var selected = ReflightSelector.Select(
                    [.. destinationGroup.Select(c => (c.Role, c.Score))], reflightRule, ruled);
                if (selected.IsFailure)
                {
                    return Result<bool>.Failure(selected.Code!, selected.Message!, selected.Defects);
                }

                // The flag ORs across ALL this destination's candidates — the
                // collapse carries it outside the selection rule, which is
                // untouched.
                if (destinationGroup.Any(c => c.Disqualified))
                {
                    running.RawDisqualified.Add(competitorRef);
                }

                if (!walk.ScoresByCompetitor.TryGetValue(competitorRef, out var list))
                {
                    list = [];
                    walk.ScoresByCompetitor[competitorRef] = list;
                }

                // The marker follows the entry the collapse selected; a re-flight
                // that replaces the original leaves the original's penalties
                // behind.
                var selectedCandidate = destinationGroup.FirstOrDefault(
                        c => c.Role != ReflightRole.Original && c.Score == selected.Value);
                if (selectedCandidate == default)
                {
                    selectedCandidate = destinationGroup.First(c => c.Score == selected.Value);
                }

                list.Add(new TaskRoundScore(
                    taskRound.TaskRef, destinationGroup.Key, taskRound.Ordinal, selected.Value,
                    selectedCandidate.Undroppable));

                walk.EmittedCells.Add(new EmittedCell(
                    competitorRef,
                    destinationGroup.Key,
                    taskRound.TaskRef,
                    round.Ordinal,
                    taskRound.Ordinal));
            }
        }

        return Result<bool>.Success(true);
    }

    // Each competitor's LIVE entries must satisfy the destination-aware law:
    // per (competitor, task-round, destination), one entry of any role, or
    // exactly one Original plus exactly one reflight-role entry, with every
    // explicit counts-for naming an earlier round of the phase.
    private static Result<bool> ValidateReflightShape(
        PhaseWalk walk, Round round, TaskRound taskRound, List<Entry> taskRoundEntries)
    {
        foreach (var competitorGroup in taskRoundEntries.Where(e => e.DummyLabel is null).GroupBy(e => e.CompetitorRef))
        {
            var live = competitorGroup
                .Where(e => e.Annulment is null)
                .Select(e => (e.Role, e.CountsForRoundOrdinal))
                .ToList();

            if (!ReflightSelector.ShapePermits(round.Ordinal, live))
            {
                return Result<bool>.Failure(
                    "score.reflightShapeUnsupported",
                    $"Competitor {competitorGroup.Key} holds {live.Count} live entries for "
                    + string.Create(CultureInfo.InvariantCulture, $"phase {walk.Phase.Ordinal}/round {round.Ordinal}/task-round {taskRound.Ordinal} ")
                    + $"(roles: {string.Join(", ", live.Select(e => e.Role))}; "
                    + "destinations: "
                    + $"{string.Join(", ", live.Select(e => e.CountsForRoundOrdinal ?? round.Ordinal))}). "
                    + "Expected, per destination: one entry of any role, or an Original "
                    + "paired with one reflight-role entry, with any explicit counts-for "
                    + "naming an earlier round of the phase.");
            }
        }

        return Result<bool>.Success(true);
    }

    // After the walk, a make-up's destination must resolve to a walked slot or
    // scoring refuses — an unmatched allScores entry vanishes inside
    // PhaseAggregator's Aggregate today, which is exactly the silence these
    // checks make unrepresentable.
    private static Result<bool> ValidateEmittedCells(Phase phase, PhaseWalk walk)
    {
        var walkedRounds = walk.WalkedSlots.Select(s => s.RoundOrdinal).ToHashSet();

        foreach (var cell in walk.EmittedCells.Where(c => c.RoundOrdinal != c.HostingRoundOrdinal))
        {
            if (!phase.Rounds.Any(r => r.Ordinal == cell.RoundOrdinal))
            {
                return Result<bool>.Failure(
                    "score.reflightDestinationUnresolved",
                    string.Create(CultureInfo.InvariantCulture, $"Competitor {cell.CompetitorRef} has a score counting for round {cell.RoundOrdinal}, ")
                    + string.Create(CultureInfo.InvariantCulture, $"which does not exist in phase {phase.Ordinal} ")
                    + string.Create(CultureInfo.InvariantCulture, $"(flown in round {cell.HostingRoundOrdinal}/task-round {cell.HostingTaskRoundOrdinal})."));
            }

            if (!walkedRounds.Contains(cell.RoundOrdinal))
            {
                return Result<bool>.Failure(
                    "score.reflightDestinationUnresolved",
                    string.Create(CultureInfo.InvariantCulture, $"Competitor {cell.CompetitorRef} has a score counting for round {cell.RoundOrdinal}, ")
                    + "which was not walked — no entries anywhere in it, so the finding-5 filter dropped "
                    + string.Create(CultureInfo.InvariantCulture, $"it from the walk (flown in round {cell.HostingRoundOrdinal}/task-round ")
                    + string.Create(CultureInfo.InvariantCulture, $"{cell.HostingTaskRoundOrdinal})."));
            }

            if (!walk.WalkedSlots.Contains((cell.RoundOrdinal, cell.HostingTaskRoundOrdinal, cell.TaskCode)))
            {
                return Result<bool>.Failure(
                    "score.reflightDestinationTaskMismatch",
                    string.Create(CultureInfo.InvariantCulture, $"Competitor {cell.CompetitorRef}'s make-up flown in round {cell.HostingRoundOrdinal}")
                    + string.Create(CultureInfo.InvariantCulture, $"/task-round {cell.HostingTaskRoundOrdinal} counts for round {cell.RoundOrdinal}, ")
                    + string.Create(CultureInfo.InvariantCulture, $"whose task-round at (ordinal {cell.HostingTaskRoundOrdinal}, '{cell.TaskCode}') does ")
                    + "not match the hosting task-round — single-task rounds always match; a multi-task "
                    + "mismatch is unwitnessed and refused (D3).");
            }
        }

        var firstConflict = walk.EmittedCells
            .GroupBy(c => (c.CompetitorRef, c.RoundOrdinal, c.TaskCode))
            .FirstOrDefault(g => g.Count() > 1);
        if (firstConflict is { } conflict)
        {
            return Result<bool>.Failure(
                "score.reflightDestinationConflict",
                $"Competitor {conflict.Key.CompetitorRef} holds {conflict.Count()} scores for one "
                + string.Create(CultureInfo.InvariantCulture, $"destination slot (round {conflict.Key.RoundOrdinal}, task '{conflict.Key.TaskCode}') — ")
                + "contributed by "
                + string.Create(CultureInfo.InvariantCulture, $"{string.Join(", ", conflict.Select(c => string.Create(CultureInfo.InvariantCulture, $"round {c.HostingRoundOrdinal}/task-round {c.HostingTaskRoundOrdinal}")))}. ")
                + "Merging scores for one destination across task-rounds is unwitnessed and refused (D3).");
        }

        return Result<bool>.Success(true);
    }

    // Aggregate one phase's per-competitor scores into the running totals:
    // totals, pre-drop totals, best dropped cell, and the per-round running
    // totals (each carrying every earlier phase in full plus this phase's rounds
    // up to that round).
    private static void AggregatePhaseScores(
        Phase phase,
        PhaseDefinition phaseDefinition,
        ImmutableArray<RoundData> rounds,
        PhaseWalk walk,
        RunningTotals running)
    {
        foreach (var (competitorRef, scores) in walk.ScoresByCompetitor)
        {
            var allScores = scores
                .Select((score, index) => (score, index))
                .ToDictionary(x => string.Create(CultureInfo.InvariantCulture, $"{x.score.RoundOrdinal}|{x.score.TaskOrdinal}|{x.index}"), x => x.score);

            var aggregated = Aggregate(competitorRef, phaseDefinition, rounds, allScores);

            // Every phase walked before this one, so a round's running total
            // carries them in full while this phase's own rounds are counted only
            // up to that round.
            var priorPhases = running.TotalsByCompetitor.GetValueOrDefault(competitorRef);

            if (!running.RoundTotalsByCompetitor.TryGetValue(competitorRef, out var roundTotals))
            {
                roundTotals = [];
                running.RoundTotalsByCompetitor[competitorRef] = roundTotals;
            }

            foreach (var roundOrdinal in phase.Rounds.Select(r => r.Ordinal).Distinct().Order())
            {
                var prefix = rounds.Where(r => r.RoundOrdinal <= roundOrdinal).ToImmutableArray();
                roundTotals.Add(new RoundTotal(
                    phase.Ordinal,
                    roundOrdinal,
                    priorPhases + Aggregate(competitorRef, phaseDefinition, prefix, allScores).Aggregate));
            }

            running.TotalsByCompetitor[competitorRef] = priorPhases + aggregated.Aggregate;
            running.PreDropTotals[competitorRef] =
                running.PreDropTotals.GetValueOrDefault(competitorRef) + aggregated.PreDropAggregate;
            running.BestDroppedScores[competitorRef] =
                Math.Max(running.BestDroppedScores.GetValueOrDefault(competitorRef), aggregated.BestDroppedAggregate);
        }
    }

    // Assemble the final result: apply each competitor's aggregate penalties and
    // the competition-grain floor, then rank.
    private static Result<CompetitionResult> BuildResult(
        Competition competition, ClassDefinition classDef, RunningTotals running)
    {
        var finalScores = ImmutableArray.CreateBuilder<FinalCompetitorScore>(running.TotalsByCompetitor.Count);
        var roundTotalsBuilder = ImmutableDictionary.CreateBuilder<string, ImmutableArray<RoundTotal>>();

        foreach (var (competitorRef, totalScore) in running.TotalsByCompetitor)
        {
            // Subject-filtered: an aggregate penalty names the competitor it is
            // against, so each competitor is deducted only their own penalties,
            // never the whole field's.
            var aggregatePenalties = GetAggregatePenalties(competition.Penalties, competitorRef);
            var penaltyResult = PenaltyEngine.ApplyAggregatePenalties(totalScore, aggregatePenalties, classDef.Penalties);
            var discretionary = GetDiscretionaryAggregate(competition.Penalties, competitorRef);
            var deduction = penaltyResult.Deduction + discretionary.Deduction;

            // Competition-grain floor (FAI F5J 5.5.11.12 n: where the total score
            // after deduction of the penalties is negative, a zero is recorded).
            // Score and PreDropScore floor together, both being the same total at
            // different drop stages; unfloored classes keep the subtract-once
            // behaviour. `<= 0m` with a literal 0m preserves the clamp's -0.0
            // lesson.
            var net = totalScore - deduction;
            var floorAtZero = classDef.FloorTotalAtZero == true;
            var finalScore = floorAtZero && net <= 0m ? 0m : net;
            var preNet = running.PreDropTotals.GetValueOrDefault(competitorRef) - deduction;
            var finalPreDropScore = floorAtZero && preNet <= 0m ? 0m : preNet;

            // Each round's running total carries the same aggregate deduction as
            // the final score, floored alike, so the last drawn round equals the
            // final score exactly.
            roundTotalsBuilder[competitorRef] =
                [.. running.RoundTotalsByCompetitor.GetValueOrDefault(competitorRef, []).Select(total =>
                {
                    var netAtRound = total.Score - deduction;
                    return total with { Score = floorAtZero && netAtRound <= 0m ? 0m : netAtRound };
                })];

            finalScores.Add(new FinalCompetitorScore(
                CompetitorRef: competitorRef,
                Score: finalScore,
                PreDropScore: finalPreDropScore,
                // No penalty adjustment: the max dropped cell is a round-level
                // figure; the prior art subtracts from total-scale keys only.
                BestDroppedScore: running.BestDroppedScores.GetValueOrDefault(competitorRef),
                // Aggregate-stage Disqualify ORed with the raw-stage entry-scoped
                // flag threaded through the walk.
                Disqualified: penaltyResult.Disqualified
                    || discretionary.Disqualified
                    || running.RawDisqualified.Contains(competitorRef)));
        }

        // PromotionRule appears only on a phase after the first — the same
        // Phases[1] read ScoreCompetition always used, kept for when a second
        // phase exists.
        var promotion = classDef.Phases.Length > 1 ? classDef.Phases[1].Promotion : null;

        // The tie-break policy of the ranking phase — Phases[0]'s, the only
        // reachable ranking today. An empty qualifying-positions map, since no
        // second phase can be drawn to supply prior placings.
        var resolvedOutcomes = competition.TieBreakOutcomes
            .Where(o => o.PhaseOrdinal == 0)
            .Select(o => new ResolvedTieBreakOutcome(
                o.Directive,
                o.Placings.ToImmutableDictionary(
                    p => p.CompetitorRef.ToString(),
                    p => p.PlaceInGroup)))
            .ToImmutableArray();
        var ranked = Rank(finalScores.ToImmutable(), classDef.FinalRanking, promotion,
            new TieBreakContext(classDef.Phases[0].TieBreaks, [], resolvedOutcomes));

        return Result<CompetitionResult>.Success(
            ranked with { RoundTotals = roundTotalsBuilder.ToImmutable() });
    }

    // Total over the write-side states, with no `else` fallback: every state is
    // mapped explicitly, and Drawn/InProgress score as Complete for the
    // provisional leaderboard. Entries-absent task-rounds never reach here.
    private static TaskRoundState MapTaskRoundState(Competitions.TaskRoundState state) =>
        state switch
        {
            Competitions.TaskRoundState.Annulled => TaskRoundState.Annulled,
            Competitions.TaskRoundState.Complete => TaskRoundState.Complete,
            Competitions.TaskRoundState.Drawn or Competitions.TaskRoundState.InProgress => TaskRoundState.Complete,
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown TaskRoundState."),
        };
}
