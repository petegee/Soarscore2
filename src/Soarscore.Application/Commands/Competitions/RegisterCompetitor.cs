// One cross-aggregate read confirms the person exists, with this handler's own failure code
// since the check is its concern.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Commands.Competitions;

public sealed record RegisterCompetitor(CompetitionId CompetitionId, PersonId PersonId) : ICommand<CompetitorId>;

public sealed class RegisterCompetitorHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<RegisterCompetitor, CompetitorId>
{
    public async Task<Result<CompetitorId>> HandleAsync(RegisterCompetitor command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitorId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;

        // Not a concurrency arbiter: Person has no delete, so a confirmed person cannot go stale.
        var personLoaded = await PersonLoader.LoadAsync(eventStore, command.PersonId, cancellationToken);
        if (personLoaded.IsFailure)
        {
            return Result<CompetitorId>.Failure(
                "registerCompetitor.personNotFound", $"No person found with id {command.PersonId}.");
        }

        var id = CompetitorId.New();
        var decision = competition.RegisterCompetitor(id, command.PersonId, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<CompetitorId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionId.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitorId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<CompetitorId>.Success(id);
    }
}
