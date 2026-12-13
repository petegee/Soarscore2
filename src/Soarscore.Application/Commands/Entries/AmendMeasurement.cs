// At comes from TimeProvider, never the caller, so latest-by-At ordering can be trusted.
// Reason and By are recorded, enforced on no role.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.Entries;

// IEntryScopedCommand is satisfied implicitly by EntryRef.
public sealed record AmendMeasurement(
    EntryId EntryRef,
    int FlightSequence,
    string Metric,
    MeasuredValue NewValue,
    string Reason,
    string By,
    string? Instrument = null,
    bool ChangeInstrument = false) : ICommand<EntryId>, IEntryScopedCommand;

public sealed class AmendMeasurementHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<AmendMeasurement, EntryId>
{
    public async Task<Result<EntryId>> HandleAsync(AmendMeasurement command, CancellationToken cancellationToken)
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

        // An omitted instrument keeps the current one; a named one, including null, replaces it.
        // The decide takes the effective value, where null means none.
        var measurement = entry.Flights
            .FirstOrDefault(f => f.Sequence == command.FlightSequence)?.Measurements
            .FirstOrDefault(m => m.Metric == command.Metric);
        var effectiveInstrument = command.ChangeInstrument ? command.Instrument : measurement?.EffectiveInstrument;

        var decision = entry.AmendMeasurement(
            command.FlightSequence, command.Metric, command.NewValue, command.Reason, command.By, clock.GetUtcNow(),
            resolvedTask.Value.Metrics, effectiveInstrument, competition.DeclaredInstruments?.Instruments ?? []);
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
