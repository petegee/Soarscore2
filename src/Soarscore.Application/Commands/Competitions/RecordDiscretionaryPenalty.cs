// The discretionary penalty command: an infraction the adopted class does not
// declare, sized by the Contest Director (C.19.1). The decide function on
// Competition validates the effect, amount, reason and task-round; the handler
// only constructs the call. No TimeProvider — Penalty carries no At.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.Competitions;

public sealed record RecordDiscretionaryPenalty(
    CompetitionId CompetitionRef,
    CompetitorId CompetitorRef,
    TaskRoundCoordinate? TaskRound,
    PenaltyEffectSpec Effect,
    string Reason,
    string? By) : ICommand<CompetitionId>;

public sealed class RecordDiscretionaryPenaltyHandler(IEventStore eventStore, ICurrentUser currentUser)
    : ICommandHandler<RecordDiscretionaryPenalty, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(RecordDiscretionaryPenalty command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;

        var decision = competition.RecordDiscretionaryPenalty(
            command.CompetitorRef, command.TaskRound, command.Effect, command.Reason, command.By);
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<CompetitionId>.Success(command.CompetitionRef);
    }
}
