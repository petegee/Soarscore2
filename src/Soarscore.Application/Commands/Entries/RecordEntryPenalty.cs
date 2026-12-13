// The Penalty has no CompetitorRef or TaskRound: the Entry is its own subject.
// FlightSequence is required for Flight-scoped penalties.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Commands.Entries;

public sealed record RecordEntryPenalty(
    EntryId EntryRef, string InfractionType, PenaltyScope Scope, int? FlightSequence, string? By) : ICommand<EntryId>;

public sealed class RecordEntryPenaltyHandler(IEventStore eventStore, ICurrentUser currentUser)
    : ICommandHandler<RecordEntryPenalty, EntryId>
{
    public async Task<Result<EntryId>> HandleAsync(RecordEntryPenalty command, CancellationToken cancellationToken)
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

        var penalty = new Penalty
        {
            InfractionType = command.InfractionType,
            Scope = command.Scope,
            FlightSequence = command.FlightSequence,
            By = command.By,
        };

        var decision = entry.RecordPenalty(penalty, competition.AdoptedRules.Definition.Penalties);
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
