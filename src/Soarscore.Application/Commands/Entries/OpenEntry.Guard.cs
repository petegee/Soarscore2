using System.Globalization;
using Soarscore.Application.Common.Entries;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Commands.Entries;

public sealed partial class OpenEntryHandler
{
    // Original: any live entry blocks. Entitled/Filler: only a live reflight entry for the same
    // destination round blocks. Annulled entries never block.
    private async Task<Result<bool>> CheckExistingEntriesAsync(
        OpenEntry command, IReadOnlyList<EntrySummary> existing, CancellationToken cancellationToken)
    {
        foreach (var existingEntry in existing)
        {
            var loadedEntry = await EntryLoader.LoadAsync(eventStore, existingEntry.Id, cancellationToken);
            if (loadedEntry.IsFailure)
            {
                return Result<bool>.Failure(loadedEntry.Code!, loadedEntry.Message!, loadedEntry.Defects);
            }

            if (loadedEntry.Value.Entry.Annulment is not null)
            {
                continue;
            }

            // A pilot's dummy flight never blocks their own entry.
            if (command.DummyLabel is null && loadedEntry.Value.Entry.DummyLabel is not null)
            {
                continue;
            }

            if (command.Role == ReflightRole.Original)
            {
                return Result<bool>.Failure(
                    "openEntry.alreadyOpen",
                    "An entry is already open for this competitor in this task-round.");
            }

            if (existingEntry.Role is ReflightRole.Entitled or ReflightRole.Filler)
            {
                var existingDestination = loadedEntry.Value.Entry.CountsForRoundOrdinal ?? command.RoundOrdinal;
                var requestedDestination = command.CountsForRoundOrdinal ?? command.RoundOrdinal;
                if (existingDestination == requestedDestination)
                {
                    return Result<bool>.Failure(
                        "openEntry.reflightAlreadyOpen",
                        string.Create(CultureInfo.InvariantCulture, $"This competitor already has a live reflight-role entry counting for round {existingDestination} in this task-round; ")
                        + "a competitor who was not allocated the new attempt is not entitled to another working time.");
                }
            }
        }

        return Result<bool>.Success(true);
    }

    // One dummy slot is flown once: a live entry in the group with the same
    // label refuses a second. Annulled entries never block.
    private async Task<Result<bool>> CheckDummyFlownOnceAsync(OpenEntry command, CancellationToken cancellationToken)
    {
        var inGroup = await entryQuery.FindAsync(
            command.CompetitionRef,
            command.PhaseOrdinal,
            command.RoundOrdinal,
            command.TaskRoundOrdinal,
            command.GroupRef,
            competitorRef: null, cancellationToken: cancellationToken);

        foreach (var summary in inGroup)
        {
            var loaded = await EntryLoader.LoadAsync(eventStore, summary.Id, cancellationToken);
            if (loaded.IsFailure)
            {
                return Result<bool>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
            }

            if (loaded.Value.Entry is { Annulment: null } entry && entry.DummyLabel == command.DummyLabel)
            {
                return Result<bool>.Failure("openEntry.dummyAlreadyFlown", "This dummy slot has already been flown.");
            }
        }

        return Result<bool>.Success(true);
    }

    // With a counts-for round, a live entry in that round's task-round of the same TaskRef blocks:
    // no make-up for a round the pilot also flew.
    private async Task<Result<bool>> CheckDestinationConflictAsync(
        OpenEntry command, Competition competition, int destinationRound, CancellationToken cancellationToken)
    {
        var phase = competition.Phases.FirstOrDefault(p => p.Ordinal == command.PhaseOrdinal);
        var addressedTaskRound = phase?.Rounds
            .FirstOrDefault(r => r.Ordinal == command.RoundOrdinal)?.TaskRounds
            .FirstOrDefault(tr => tr.Ordinal == command.TaskRoundOrdinal);
        var destinationTaskRound = phase?.Rounds
            .FirstOrDefault(r => r.Ordinal == destinationRound)?.TaskRounds
            .FirstOrDefault(tr => tr.TaskRef == addressedTaskRound?.TaskRef);

        if (destinationTaskRound is null)
        {
            return Result<bool>.Success(true);
        }

        var destinationEntries = await entryQuery.FindAsync(
            command.CompetitionRef,
            command.PhaseOrdinal,
            destinationRound,
            destinationTaskRound.Ordinal,
            groupRef: null,
            command.CompetitorRef, cancellationToken: cancellationToken);

        foreach (var destinationEntry in destinationEntries)
        {
            var loadedDestinationEntry = await EntryLoader.LoadAsync(eventStore, destinationEntry.Id, cancellationToken);
            if (loadedDestinationEntry.IsFailure)
            {
                return Result<bool>.Failure(
                    loadedDestinationEntry.Code!, loadedDestinationEntry.Message!, loadedDestinationEntry.Defects);
            }

            if (loadedDestinationEntry.Value.Entry is { Annulment: null, DummyLabel: null })
            {
                return Result<bool>.Failure(
                    "openEntry.reflightDestinationTaken",
                    string.Create(CultureInfo.InvariantCulture, $"This competitor already has a live entry in round {destinationRound}'s task-round for this task — ")
                    + "a make-up cannot count for a round the competitor also flew.");
            }
        }

        return Result<bool>.Success(true);
    }
}
