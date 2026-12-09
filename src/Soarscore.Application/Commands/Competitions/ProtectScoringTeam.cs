// kanban/completed/ui_protect-scoring-team.md WI-3. One compound intent, one
// append: the decide finds or creates the team's linked protection group and
// emits the define (if creating) plus one add per missing live member, so a
// refusal changes nothing. Idempotent top-up — a press with nothing missing is
// a success that appends nothing (and therefore does not spend
// ExpectedVersion.Exact). Skipped withdrawals ride Result.Advisories, the
// DrawPhase template.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

public sealed record ProtectScoringTeam(
    CompetitionId CompetitionRef,
    ScoringTeamId TeamRef) : ICommand<ProtectionGroupId>;

public sealed class ProtectScoringTeamHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<ProtectScoringTeam, ProtectionGroupId>
{
    public async Task<Result<ProtectionGroupId>> HandleAsync(
        ProtectScoringTeam command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<ProtectionGroupId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;

        var groupId = ProtectionGroupId.New();
        var decision = competition.ProtectScoringTeam(command.TeamRef, groupId, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<ProtectionGroupId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        // A clean no-op must not append: nothing changed, so nothing to record,
        // and no version to spend. The advisories still ride the success — the
        // advisory set describes the team's state, not this press's delta.
        if (decision.Value.Events.IsEmpty)
        {
            return Result<ProtectionGroupId>.Success(decision.Value.GroupRef, decision.Advisories);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionRef.Value,
            ExpectedVersion.Exact(version),
            currentUser.Actor,
            decision.Value.Events,
            cancellationToken);

        return append.IsFailure
            ? Result<ProtectionGroupId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<ProtectionGroupId>.Success(decision.Value.GroupRef, decision.Advisories);
    }
}
