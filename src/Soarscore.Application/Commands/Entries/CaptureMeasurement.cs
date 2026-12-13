// The highest-volume write. CapturedAt comes from TimeProvider, never the caller; the value
// is the raw observation, validated and rounded by the Entry.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.Entries;

// IEntryScopedCommand is satisfied implicitly by EntryRef.
public sealed record CaptureMeasurement(
    EntryId EntryRef, int FlightSequence, string Metric, MeasuredValue Value, string? Instrument = null) : ICommand<EntryId>, IEntryScopedCommand;

public sealed class CaptureMeasurementHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<CaptureMeasurement, EntryId>
{
    public async Task<Result<EntryId>> HandleAsync(CaptureMeasurement command, CancellationToken cancellationToken)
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

        var decision = entry.CaptureMeasurement(
            command.FlightSequence, command.Metric, command.Value, clock.GetUtcNow(), resolvedTask.Value.Metrics,
            command.Instrument, competition.DeclaredInstruments?.Instruments ?? []);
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
