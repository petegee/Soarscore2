// kanban/completed/phase-drawn-steel-thread-plan.md WI-3. The plain
// RenamePerson/WithdrawCompetitor read->fold->decide->append template — no
// cross-aggregate read, the class definition is already sitting in
// AdoptedRules, copied in at CreateCompetition.

using System.Collections.Immutable;
using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// <see cref="TaskRefs"/> is <c>IReadOnlyList&lt;string&gt;?</c>, not
/// <c>ImmutableArray&lt;string&gt;</c> — the first command in the repo to
/// carry a collection. An omitted <c>ImmutableArray&lt;T&gt;</c> property
/// deserialises to <see langword="default"/> — an uninitialised struct that throws on
/// enumeration rather than reading as empty — so the nullable list keeps the
/// omitted case a plain <see langword="null"/>; converted at the handler boundary.
/// Optional and defaulted so every existing caller of /draw-phase (the
/// FixedSequence classes) keeps working untouched.
/// <see cref="TargetGroupSize"/> is the organiser/CD's requested group size:
/// X groups of Y is expressed as Y (the count follows from the field via the
/// usual fewest-groups shaping); it overrides the class minimum as the draw's
/// shaping size but never lowers the bar silently — below a SHALL minimum the
/// draw refuses, below a SHOULD minimum it draws with a recorded warning. For
/// individually-scored classes (no GroupConstraint, e.g. NZ N/P) it is the
/// only way to split: the groups manage flying order only.
/// <see cref="TargetGroupSizes"/> is the per-task-round form of the same knob
/// (per-task-group-sizes WI-1): one entry per resolved task-round,
/// round-major (<c>roundIndex * tasksPerRound + taskIndex</c>), mirroring the
/// engine's own <c>minPerGroupByTaskRound</c> vector. A <see langword="null"/> entry falls
/// back to that task-round's class minimum; an omitted list is today's
/// behaviour. Like <see cref="TaskRefs"/> it is an
/// <c>IReadOnlyList&lt;int?&gt;?</c> (not <c>ImmutableArray&lt;int?&gt;</c>) so
/// the omitted case stays a plain <see langword="null"/>, converted at the handler
/// boundary. Supplying both this and <see cref="TargetGroupSize"/> refuses
/// the whole draw (<c>drawPhase.targetGroupSizesAndSizeBothSupplied</c>).
/// </summary>
public sealed record DrawPhase(CompetitionId CompetitionId, int Rounds, IReadOnlyList<string>? TaskRefs = null, int? TargetGroupSize = null, IReadOnlyList<int?>? TargetGroupSizes = null, DummySetting Dummies = DummySetting.Off) : ICommand<CompetitionId>;

public sealed class DrawPhaseHandler(IEventStore eventStore, IClock clock, ICurrentUser currentUser) : ICommandHandler<DrawPhase, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(DrawPhase command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;
        var taskRefs = command.TaskRefs?.ToImmutableArray() ?? [];
        var targetGroupSizes = command.TargetGroupSizes?.ToImmutableArray();
        var decision = competition.DrawPhase(command.Rounds, taskRefs, clock.UtcNow, command.TargetGroupSize, targetGroupSizes, new DummyDraw(command.Dummies, new Dictionary<CompetitorId, int>()));
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        // ExpectedVersion.Exact is the arbiter if two organisers draw
        // concurrently — the loser's retry re-reads Phases non-empty and
        // fails cleanly with drawPhase.alreadyDrawn, never a corrupted
        // schedule. No retry loop — no other handler in this codebase has one.
        var append = await eventStore.AppendAsync(
            command.CompetitionId.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            // A SHOULD-minimum warn-through (should-level-minima story WI-2)
            // rides synchronously beside the id — empty on every other path.
            : Result<CompetitionId>.Success(command.CompetitionId, decision.Advisories);
    }
}
