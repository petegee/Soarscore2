// kanban/completed/capture-a-score-steel-thread-plan.md WI-8. The first command in
// the repo whose handler appends to a NEW stream (a minted EntryId, keyed
// with ExpectedVersion.NoStream) after reading a DIFFERENT aggregate's
// stream to decide — Competition.OpenEntry (WI-2) owns every rule check, so
// the Competition read is required, not advisory.
//
// The second read, against IEntryQuery, is advisory rather than a
// concurrency arbiter — same class of race RegisterCompetitor.cs documents
// and accepts. The `entry_index` projection is Inline, so this is
// read-your-own-writes consistent; the residual race is two simultaneous
// opens for one pilot, which a single scorer at a single task-round does not
// produce. It is bookkeeping, not a rule (the plan's "What the rules do and
// do not say", silence 2) — a re-flight really is a second Entry for the
// same task-round/competitor, so the failure message below must not imply
// the rules forbid a second one, only that an Original one is already open.
//
// Annulment-aware (kanban/completed/annul-and-penalise-the-second-entry-thread.md
// WI-6): the index deliberately carries "the coordinate and nothing else"
// (EntrySummary.cs's header) — no annulled flag, because a stream load already
// answers that question. So when the index reports an Original-role Entry, the
// handler loads that stream (typically one) and refuses only if it is live —
// i.e. not annulled. The F3F.1.5 provisional shape (annul the first attempt,
// re-open a second) is exactly what this permits. The index stays
// coordinate-only; EntryProjectionTests's assertion that EntryAnnulled leaves
// the summary unchanged stays true.
//
// Reflight-aware (kanban/completed/reflight-groups.md WI-5): OpenEntry
// gains an optional ReflightRole (default Original — every existing caller is
// unchanged), and the guard loads the stream for every entry the index returns
// for the coordinator, whatever their role. Original opens block on any live
// entry; Entitled/Filler opens block only on a live reflight-role entry, so
// the ORIGINAL + one reflight-role pairing is the permitted reflight shape.
//
// Destination-aware (kanban/completed/reflight-aggregate-destination.md
// WI-2): OpenEntry grows the optional CountsForRoundOrdinal/Reason pair (D5 —
// the reflight-groups precedent: additive optional data on the existing
// command). The reflight-role branch of the guard becomes
// destination-aware — a live reflight-role entry blocks only a second open
// for the SAME destination (a different-destination second make-up is the
// comp-135 shape and is allowed) — and a D8 destination-conflict check runs
// when counts-for is set: one extra index query for the competitor in the
// destination round, refusing a LIVE entry of theirs in the destination
// round's matching task-round (a make-up for a round the pilot also flew is
// the unwitnessed shape D3 refuses). Streams are loaded for live/annulled
// truth as before — EntrySummary stays coordinate-only (trap 9), and the
// addressed task-round's TaskRef is read from the Competition aggregate this
// handler already had to load.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Commands.Entries;

// kanban/completed/reflight-aggregate-destination.md WI-2 (D5). The
// CountsForRoundOrdinal/Reason pair is additive and optional — null counts-for
// means the entry's own round, so every existing caller is unchanged. Reason
// is required exactly when CountsForRoundOrdinal is set (D4); the Competition
// decide owns that rule, not this record.
// ICompetitionScopedCommand (authentication-and-authorisation.md WI-5): the
// record's own CompetitionRef satisfies the marker implicitly — no rename, no
// bridge. The capture policy (D10) reads the competition's policy straight
// off this coordinate.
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
