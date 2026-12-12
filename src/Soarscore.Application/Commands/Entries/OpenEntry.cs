// The IEntryQuery guard is advisory, not a concurrency arbiter, and ignores annulled
// entries. A re-flight (or F3F.1.5 provisional re-open) is a legitimate second Entry.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Commands.Entries;

// CountsForRoundOrdinal and Reason are optional; null means the entry's own round. The
// Competition decide owns the rule that Reason is required with it.
public sealed record OpenEntry(
    CompetitionId CompetitionRef, int PhaseOrdinal, int RoundOrdinal,
    int TaskRoundOrdinal, GroupId GroupRef, CompetitorId CompetitorRef,
    ReflightRole Role = ReflightRole.Original,
    int? CountsForRoundOrdinal = null, string? Reason = null, string? DummyLabel = null) : ICommand<EntryId>, ICompetitionScopedCommand;

public sealed partial class OpenEntryHandler(IEventStore eventStore, IEntryQuery entryQuery, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<OpenEntry, EntryId>
{
    public async Task<Result<EntryId>> HandleAsync(OpenEntry command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<EntryId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, _) = loaded.Value;

        var existing = await entryQuery.FindAsync(
            command.CompetitionRef,
            command.PhaseOrdinal,
            command.RoundOrdinal,
            command.TaskRoundOrdinal,
            // A dummy flight sits beside the flyer's own entry in another group.
            groupRef: command.DummyLabel is null ? null : command.GroupRef,
            command.CompetitorRef, cancellationToken: cancellationToken);

        var existingCheck = await CheckExistingEntriesAsync(command, existing, cancellationToken);
        if (existingCheck.IsFailure)
        {
            return Result<EntryId>.Failure(existingCheck.Code!, existingCheck.Message!, existingCheck.Defects);
        }

        if (command.DummyLabel is not null)
        {
            var flownOnce = await CheckDummyFlownOnceAsync(command, cancellationToken);
            if (flownOnce.IsFailure)
            {
                return Result<EntryId>.Failure(flownOnce.Code!, flownOnce.Message!, flownOnce.Defects);
            }
        }

        // The D8 destination-conflict check, only when the command carries a
        // counts-for round.
        if (command.CountsForRoundOrdinal is { } destinationRound)
        {
            var destinationCheck = await CheckDestinationConflictAsync(command, competition, destinationRound, cancellationToken);
            if (destinationCheck.IsFailure)
            {
                return Result<EntryId>.Failure(destinationCheck.Code!, destinationCheck.Message!, destinationCheck.Defects);
            }
        }

        var id = EntryId.New();
        var decision = competition.OpenEntry(
            id,
            command.PhaseOrdinal,
            command.RoundOrdinal,
            command.TaskRoundOrdinal,
            command.GroupRef,
            command.CompetitorRef,
            command.Role,
            clock.GetUtcNow(),
            new OpenEntryOptions(command.CountsForRoundOrdinal, command.Reason, command.DummyLabel));
        if (decision.IsFailure)
        {
            return Result<EntryId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<EntryId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<EntryId>.Success(id);
    }
}
