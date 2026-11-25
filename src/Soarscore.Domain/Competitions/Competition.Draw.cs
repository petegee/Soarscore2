// Draw and schedule-resolution helpers for the Competition aggregate.

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Competitions;

public sealed partial record Competition
{
    // The groups of each task-round, flattened in the same order as
    // resolvedTaskRefs (round-major, definition-order minor). A single-task round
    // is its own one task-round; a multi-task round supplies one per task-round
    // through the TaskRounds arm, never Groups.
    private static Result<List<IReadOnlyList<PrescribedGroup>>> FlattenPrescribedGroups(
        IReadOnlyList<PrescribedRound> rounds, ImmutableArray<string> resolvedTaskRefs, int tasksPerRound)
    {
        var groupsByTaskRound = new List<IReadOnlyList<PrescribedGroup>>(resolvedTaskRefs.Length);

        for (var roundIndex = 0; roundIndex < rounds.Count; roundIndex++)
        {
            var round = rounds[roundIndex];

            if (tasksPerRound == 1)
            {
                if (round.TaskRounds is not null)
                {
                    return Result<List<IReadOnlyList<PrescribedGroup>>>.Failure(
                        "prescribeDraw.taskRoundsNotPermitted",
                        string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}: TaskRounds is accepted only for a phase that flies more than one task per round; supply Groups."));
                }

                groupsByTaskRound.Add(round.Groups);
                continue;
            }

            if (round.TaskRounds is null)
            {
                return Result<List<IReadOnlyList<PrescribedGroup>>>.Failure(
                    "prescribeDraw.taskRoundsRequired",
                    string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}: this phase flies {tasksPerRound} tasks per round; supply TaskRounds, one per task-round, instead of Groups."));
            }

            if (round.Groups.Count > 0)
            {
                return Result<List<IReadOnlyList<PrescribedGroup>>>.Failure(
                    "prescribeDraw.taskRoundsNotPermitted",
                    string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}: supply either Groups or TaskRounds, not both."));
            }

            if (round.TaskRounds.Count != tasksPerRound)
            {
                return Result<List<IReadOnlyList<PrescribedGroup>>>.Failure(
                    "prescribeDraw.taskRoundCountMismatch",
                    string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}: this phase flies {tasksPerRound} tasks per round; {round.TaskRounds.Count} task-round(s) were supplied."));
            }

            groupsByTaskRound.AddRange(round.TaskRounds.Select(taskRound => taskRound.Groups));
        }

        return Result<List<IReadOnlyList<PrescribedGroup>>>.Success(groupsByTaskRound);
    }

    // Build the drawn Round/TaskRound/Group rows, assigning group ordinals by
    // position and storing members in the supplied flying order.
    private static ImmutableArray<Round> BuildDrawnRounds(
        int roundCount,
        int tasksPerRound,
        ImmutableArray<string> resolvedTaskRefs,
        List<IReadOnlyList<PrescribedGroup>> groupsByTaskRound) =>
        BuildDrawnRounds(
            roundCount,
            tasksPerRound,
            resolvedTaskRefs,
            [.. groupsByTaskRound.Select(PrescribedGroup.ToGroups)]);

    private static ImmutableArray<Round> BuildDrawnRounds(
        int roundCount,
        int tasksPerRound,
        ImmutableArray<string> resolvedTaskRefs,
        ImmutableArray<ImmutableArray<Group>> groupsByTaskRound) =>
        [.. Enumerable.Range(0, roundCount)
            .Select(roundIndex => new Round
            {
                Ordinal = roundIndex + 1,
                TaskRounds = [.. Enumerable.Range(0, tasksPerRound).Select(taskIndex =>
                {
                    var taskRoundIndex = roundIndex * tasksPerRound + taskIndex;
                    return new TaskRound
                    {
                        Ordinal = taskIndex + 1,
                        State = TaskRoundState.Drawn,
                        TaskRef = resolvedTaskRefs[taskRoundIndex],
                        Groups = groupsByTaskRound[taskRoundIndex],
                    };
                })],
            })];

    // The task references for every resolved task-round: definition order for a
    // fixed sequence, the named per-round tasks for a catalogue. Either arm
    // refuses with the codePrefix's own codes, so each command keeps its own
    // failure identity for identical conditions.
    private static Result<ImmutableArray<string>> ResolveTaskSelection(
        PhaseDefinition phaseDefinition, int rounds, int tasksPerRound, ImmutableArray<string> taskRefs, string codePrefix)
    {
        if (phaseDefinition.Rounds.Kind == CompositionKind.FixedSequence)
        {
            if (!taskRefs.IsEmpty)
            {
                return Result<ImmutableArray<string>>.Failure(
                    $"{codePrefix}.taskSelectionNotPermitted",
                    "This phase's rounds follow a fixed sequence; the class leaves no task choice to make.");
            }

            // A FixedSequence phase whose declared tasks do not match its
            // tasksPerRound has no rule for which tasks fly in a round.
            if (phaseDefinition.Tasks.Length != tasksPerRound)
            {
                return Result<ImmutableArray<string>>.Failure(
                    $"{codePrefix}.unsupportedRoundComposition",
                    tasksPerRound == 1
                        ? "This phase declares more than one task for a fixed sequence; the draw has no rule for choosing within it."
                        : string.Create(CultureInfo.InvariantCulture, $"This phase flies {tasksPerRound} task(s) per round but declares {phaseDefinition.Tasks.Length}; the draw has no rule for choosing within it."));
            }

            // Definition order, once per round (round-major, task-minor).
            return Result<ImmutableArray<string>>.Success(
                [.. Enumerable.Range(0, rounds).SelectMany(_ => phaseDefinition.Tasks.Select(t => t.Code))]);
        }

        if (taskRefs.IsEmpty)
        {
            return Result<ImmutableArray<string>>.Failure(
                $"{codePrefix}.taskSelectionRequired",
                "This phase's rounds are chosen from a catalogue; a task must be named for every round.");
        }

        if (taskRefs.Length != rounds)
        {
            return Result<ImmutableArray<string>>.Failure(
                $"{codePrefix}.taskSelectionCountMismatch",
                string.Create(CultureInfo.InvariantCulture, $"{rounds} round(s) were requested but {taskRefs.Length} task(s) were named."));
        }

        var catalogueCodes = phaseDefinition.Tasks.Select(t => t.Code).ToImmutableArray();
        var unknownCode = taskRefs.FirstOrDefault(code => !catalogueCodes.Contains(code));
        if (unknownCode is not null)
        {
            return Result<ImmutableArray<string>>.Failure(
                $"{codePrefix}.taskNotInCatalogue",
                $"'{unknownCode}' is not one of this phase's catalogue task codes ({string.Join(", ", catalogueCodes)}).");
        }

        if (phaseDefinition.Rounds.RequireDistinctTaskPerRound && taskRefs.Distinct().Count() != taskRefs.Length)
        {
            return Result<ImmutableArray<string>>.Failure(
                $"{codePrefix}.taskSelectionNotDistinct",
                $"This phase requires a different task every round; the catalogue offers {catalogueCodes.Length} distinct task(s).");
        }

        return Result<ImmutableArray<string>>.Success(taskRefs);
    }

    // Resolve every task-round's minimum group size and enforcement up front (not
    // lazily inside the builder): the draw is atomic, so an unbound parameter or
    // an out-of-range size on round 5 fails the whole draw rather than emitting a
    // partial schedule.
    private Result<ResolvedSchedule> ResolveTaskRoundMinimums(
        int tasksPerRound,
        PhaseDefinition phaseDefinition,
        ImmutableArray<string> resolvedTaskRefs,
        ImmutableArray<CompetitorId> field,
        int? targetGroupSize,
        ImmutableArray<int?>? targetGroupSizes,
        string codePrefix)
    {
        var minPerGroupByTaskRound = ImmutableArray.CreateBuilder<int>(resolvedTaskRefs.Length);
        var enforcementByTaskRound = ImmutableArray.CreateBuilder<MinEnforcement>(resolvedTaskRefs.Length);
        var hasGroupByTaskRound = ImmutableArray.CreateBuilder<bool>(resolvedTaskRefs.Length);
        var scheduleWarnings = ImmutableArray.CreateBuilder<Advisory>();

        for (var k = 0; k < resolvedTaskRefs.Length; k++)
        {
            var roundIndex = k / tasksPerRound;
            var taskCode = resolvedTaskRefs[k];
            var task = phaseDefinition.Tasks.First(t => t.Code == taskCode);
            var label = tasksPerRound == 1
                ? string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1} ('{task.Code}')")
                : string.Create(CultureInfo.InvariantCulture, $"Round {roundIndex + 1}, task-round {k % tasksPerRound + 1} ('{task.Code}')");

            // A per-task-round entry below 2 refuses naming this task-round; a
            // null entry falls back to the class minimum.
            if (targetGroupSizes?[k] is < 2)
            {
                return Result<ResolvedSchedule>.Failure(
                    $"{codePrefix}.targetGroupSizesEntryInvalid",
                    string.Create(CultureInfo.InvariantCulture, $"{label}: the requested group size ({targetGroupSizes.Value[k]}) must be at least 2."));
            }

            // Effective shaping size for this task-round: the array entry when
            // the array is supplied (null = class minimum), else the scalar
            // apply-to-all shorthand.
            var wantedForTaskRound = targetGroupSizes is { } sizes ? sizes[k] : targetGroupSize;

            var resolved = ResolveTaskRoundMinimum(
                label, phaseDefinition, taskCode, wantedForTaskRound, field.Length,
                AdoptedRules.Definition,
                codePrefix, scheduleWarnings, out var minPerGroup, out var enforcement);
            if (resolved.IsFailure)
            {
                return Result<ResolvedSchedule>.Failure(resolved.Code!, resolved.Message!);
            }

            minPerGroupByTaskRound.Add(minPerGroup);
            enforcementByTaskRound.Add(enforcement);
            hasGroupByTaskRound.Add(task.Group is not null);
        }

        return Result<ResolvedSchedule>.Success(new ResolvedSchedule(
            phaseDefinition,
            tasksPerRound,
            resolvedTaskRefs,
            field,
            minPerGroupByTaskRound.MoveToImmutable(),
            enforcementByTaskRound.MoveToImmutable(),
            hasGroupByTaskRound.MoveToImmutable(),
            scheduleWarnings.ToImmutable()));
    }

    // One task-round's minimum group size and enforcement, plus any shaping
    // warning. A class with no GroupConstraint (NZ N/P) scores individually —
    // one whole-field group by default, reshaped by an organiser's requested
    // size into operational flight groups recorded as an informational warning.
    private Result<bool> ResolveTaskRoundMinimum(
        string label,
        PhaseDefinition phaseDefinition,
        string taskCode,
        int? wantedForTaskRound,
        int fieldLength,
        ClassDefinition classDef,
        string codePrefix,
        ImmutableArray<Advisory>.Builder warnings,
        out int minPerGroup,
        out MinEnforcement enforcement)
    {
        var task = phaseDefinition.Tasks.First(t => t.Code == taskCode);

        // No round context: a round-scoped binding can only name a round that
        // already exists, and the rounds this draw is about to create do not
        // exist yet — only unscoped bindings can apply.
        var bindings = ScoringService.FlattenParameterBindings(ParameterBindings);

        var hasGroup = task.Group is not null;

        if (!hasGroup && wantedForTaskRound is { } wantedOperational)
        {
            if (wantedOperational > fieldLength)
            {
                warnings.Add(new Advisory(
                    $"{codePrefix}.targetGroupSizeTooLarge",
                    string.Create(CultureInfo.InvariantCulture, $"{label}: the requested group size ({wantedOperational}) exceeds the eligible field ({fieldLength}); drawn as a single group.")));
                minPerGroup = fieldLength;
                enforcement = MinEnforcement.Shall;
                return Result<bool>.Success(true);
            }

            warnings.Add(new Advisory(
                $"{codePrefix}.operationalGroups",
                string.Create(CultureInfo.InvariantCulture, $"{label}: drawn in groups of {wantedOperational} at the organiser's request; this class scores individually, so the groups manage flying order only.")));
            minPerGroup = wantedOperational;
            enforcement = MinEnforcement.Shall;
            return Result<bool>.Success(true);
        }

        var resolvedMin = fieldLength;
        var resolvedEnforcement = MinEnforcement.Shall;

        if (task.Group is not null)
        {
            ResolvedGroupConstraint resolvedGroup;
            try
            {
                resolvedGroup = ParameterResolver.ResolveGroup(task.Group, bindings, classDef.Parameters);
            }
            catch (UnresolvedParameterException ex)
            {
                minPerGroup = 0;
                enforcement = default;
                return Result<bool>.Failure($"{codePrefix}.parameterUnbound", $"{label}: {ex.Message}");
            }

            resolvedMin = (int)resolvedGroup.MinPerGroup;
            resolvedEnforcement = resolvedGroup.MinEnforcement;

            var shaping = ResolveShapingSize(
                label, wantedForTaskRound, resolvedMin, fieldLength, resolvedEnforcement, codePrefix, warnings);
            if (shaping.IsFailure)
            {
                minPerGroup = 0;
                enforcement = default;
                return Result<bool>.Failure(shaping.Code!, shaping.Message!);
            }

            resolvedMin = shaping.Value;
        }

        minPerGroup = resolvedMin;
        enforcement = resolvedEnforcement;
        return Result<bool>.Success(true);
    }

    // Apply the organiser's requested group size to a task-round's class minimum.
    // A requested size may raise the bar freely, but lowering it below the class
    // minimum follows the minimum's own hardness — SHALL refuses, SHOULD draws
    // with a recorded warning — and a requested size above the field follows the
    // same rule. Returns the effective minimum group size.
    private static Result<int> ResolveShapingSize(
        string label,
        int? wanted,
        int minPerGroup,
        int fieldLength,
        MinEnforcement enforcement,
        string codePrefix,
        ImmutableArray<Advisory>.Builder warnings)
    {
        if (wanted is { } wantedSize)
        {
            if (wantedSize < minPerGroup)
            {
                if (enforcement == MinEnforcement.Should)
                {
                    warnings.Add(new Advisory(
                        $"{codePrefix}.groupBelowClassMinimum",
                        string.Create(CultureInfo.InvariantCulture, $"{label}: the requested group size ({wantedSize}) is smaller than the class's SHOULD-level minimum group size ({minPerGroup}); drawn with a recorded warning.")));
                    return Result<int>.Success(wantedSize);
                }

                return Result<int>.Failure(
                    $"{codePrefix}.groupBelowClassMinimum",
                    string.Create(CultureInfo.InvariantCulture, $"{label}: the requested group size ({wantedSize}) is smaller than the class's minimum group size ({minPerGroup})."));
            }

            if (wantedSize > fieldLength)
            {
                if (enforcement == MinEnforcement.Should)
                {
                    warnings.Add(new Advisory(
                        $"{codePrefix}.fieldTooSmall",
                        string.Create(CultureInfo.InvariantCulture, $"{label}: the eligible field ({fieldLength}) is smaller than the requested group size ({wantedSize}); scheduled with a recorded warning.")));
                }
                else
                {
                    return Result<int>.Failure(
                        $"{codePrefix}.fieldTooSmall",
                        string.Create(CultureInfo.InvariantCulture, $"{label}: the eligible field ({fieldLength}) is smaller than the requested group size ({wantedSize})."));
                }
            }
            else
            {
                return Result<int>.Success(wantedSize);
            }

            return Result<int>.Success(minPerGroup);
        }

        // A SHOULD-level round minimum above the field warns through; a shall
        // minimum refuses.
        if (minPerGroup > fieldLength)
        {
            if (enforcement == MinEnforcement.Should)
            {
                warnings.Add(new Advisory(
                    $"{codePrefix}.fieldTooSmall",
                    string.Create(CultureInfo.InvariantCulture, $"{label}: the eligible field ({fieldLength}) is smaller than the class's SHOULD-level minimum group size ({minPerGroup}); scheduled with a recorded warning.")));
            }
            else
            {
                return Result<int>.Failure(
                    $"{codePrefix}.fieldTooSmall",
                    string.Create(CultureInfo.InvariantCulture, $"{label}: the eligible field ({fieldLength}) is smaller than the class's minimum group size ({minPerGroup})."));
            }
        }

        return Result<int>.Success(minPerGroup);
    }
}
