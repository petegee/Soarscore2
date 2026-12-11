// Sequence is the launch label, in any order, gaps legal. Omitted means max + 1, as
// length + 1 could collide with a gap. No LaunchAt: no rule wants one.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Commands.Entries;

// IEntryScopedCommand: capture policy finds the competition through the entry index.
public sealed record OpenFlight(EntryId EntryRef, int? Sequence = null) : ICommand<EntryId>, IEntryScopedCommand;

public sealed class OpenFlightHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<OpenFlight, EntryId>
{
    public async Task<Result<EntryId>> HandleAsync(OpenFlight command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loadedEntry = await EntryLoader.LoadAsync(eventStore, command.EntryRef, cancellationToken);
        if (loadedEntry.IsFailure)
        {
            return Result<EntryId>.Failure(loadedEntry.Code!, loadedEntry.Message!, loadedEntry.Defects);
        }

        var (entry, version) = loadedEntry.Value;

        var loadedCompetition = await CompetitionLoader.LoadAsync(eventStore, entry.CompetitionRef, cancellationToken);
        if (loadedCompetition.IsFailure)
        {
            return Result<EntryId>.Failure(loadedCompetition.Code!, loadedCompetition.Message!, loadedCompetition.Defects);
        }

        var (competition, _) = loadedCompetition.Value;

        var resolvedTask = TaskResolver.Resolve(competition, entry.PhaseOrdinal, entry.RoundOrdinal, entry.TaskRoundOrdinal);
        if (resolvedTask.IsFailure)
        {
            return Result<EntryId>.Failure(resolvedTask.Code!, resolvedTask.Message!, resolvedTask.Defects);
        }

        var sequence = command.Sequence ??
            (entry.Flights.Length == 0 ? 1 : entry.Flights.Max(f => f.Sequence) + 1);
        var decision = entry.OpenFlight(sequence, resolvedTask.Value.Timing.MaxLaunches, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<EntryId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.EntryRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<EntryId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<EntryId>.Success(command.EntryRef);
    }
}
