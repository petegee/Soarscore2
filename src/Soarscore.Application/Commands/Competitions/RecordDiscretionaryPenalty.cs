// The discretionary penalty command: an infraction the adopted class does not
// declare, sized by the Contest Director (C.19.1). The decide function on
// Competition validates the effect, amount, reason and task-round; the handler
// only constructs the call. No IClock — Penalty carries no At.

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
    public Task<Result<CompetitionId>> HandleAsync(RecordDiscretionaryPenalty command, CancellationToken cancellationToken)
    {
        _ = (eventStore, currentUser, command, cancellationToken);
        // Contract stub: the red tests fail on this until the green step replaces the body;
        // the suppression goes with it.
#pragma warning disable MA0025
        throw new NotImplementedException();
#pragma warning restore MA0025
    }
}
