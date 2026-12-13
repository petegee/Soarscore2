// One append: finds or creates the team's linked protection group and adds missing members.
// Idempotent; skipped withdrawals ride Result.Advisories.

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

        // A no-op appends nothing and spends no version; advisories describe the team's state, so
        // they still ride the success.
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
