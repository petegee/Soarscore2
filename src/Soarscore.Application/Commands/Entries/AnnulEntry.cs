// kanban/completed/annul-and-penalise-the-second-entry-thread.md WI-7. The
// Entry-annul command: the plain AmendMeasurement template — EntryLoader for
// the Entry's state, decide, append at ExpectedVersion.Exact — but with one
// load, not two: an annulment is a ruling with no class-definition cost to
// validate against, so no Competition read is needed. At comes from TimeProvider,
// never the caller — the same rule capture and amend hold, and the reason
// MeasurementDigest's latest-by-At ordering can be trusted.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Commands.Entries;

public sealed record AnnulEntry(EntryId EntryRef, string Reason, string By) : ICommand<EntryId>;

public sealed class AnnulEntryHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<AnnulEntry, EntryId>
{
    public async Task<Result<EntryId>> HandleAsync(AnnulEntry command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loadedEntry = await EntryLoader.LoadAsync(eventStore, command.EntryRef, cancellationToken);
        if (loadedEntry.IsFailure)
        {
            return Result<EntryId>.Failure(loadedEntry.Code!, loadedEntry.Message!, loadedEntry.Defects);
        }

        var (_, version) = loadedEntry.Value;

        var decision = Entry.AnnulEntry(command.Reason, command.By, clock.GetUtcNow());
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
