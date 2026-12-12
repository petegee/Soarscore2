// Acceptance only moves the live draw's status, so there is no cross-aggregate read.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

public sealed record AcceptDraw(CompetitionId CompetitionId) : ICommand<CompetitionId>;

public sealed class AcceptDrawHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<AcceptDraw, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(AcceptDraw command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;
        var decision = competition.AcceptDraw(clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        // ExpectedVersion.Exact arbitrates an accept racing a reject: the loser's retry re-reads and
        // fails cleanly.
        var append = await eventStore.AppendAsync(
            command.CompetitionId.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<CompetitionId>.Success(command.CompetitionId);
    }
}
