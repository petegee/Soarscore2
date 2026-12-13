// Clears whatever team the competitor holds. It takes a withdrawn member out of the team's
// classification and frees a competitor to join another team.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

public sealed record ClearScoringTeamMembership(CompetitionId CompetitionRef, CompetitorId CompetitorRef)
    : ICommand<CompetitionId>;

public sealed class ClearScoringTeamMembershipHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<ClearScoringTeamMembership, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(ClearScoringTeamMembership command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;
        var decision = competition.ClearScoringTeamMembership(command.CompetitorRef, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<CompetitionId>.Success(command.CompetitionRef);
    }
}
