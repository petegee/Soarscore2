// The handler mints the id; the decide checks names. No draw gate: the draw never sees
// scoring teams.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

public sealed record DefineScoringTeam(CompetitionId CompetitionRef, string Name) : ICommand<ScoringTeamId>;

public sealed class DefineScoringTeamHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<DefineScoringTeam, ScoringTeamId>
{
    public async Task<Result<ScoringTeamId>> HandleAsync(DefineScoringTeam command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<ScoringTeamId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;

        var id = ScoringTeamId.New();
        var decision = competition.DefineScoringTeam(id, command.Name, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<ScoringTeamId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<ScoringTeamId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<ScoringTeamId>.Success(id);
    }
}
