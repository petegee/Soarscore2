// The Competition holds the adopted rules, so its decide function validates the
// whole penalty; the handler only builds the payload.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

public sealed record RecordCompetitionPenalty(
    CompetitionId CompetitionRef,
    string InfractionType,
    PenaltyScope Scope,
    CompetitorId CompetitorRef,
    TaskRoundCoordinate? TaskRound,
    string? By,
    int? FlightSequence = null) : ICommand<CompetitionId>;

public sealed class RecordCompetitionPenaltyHandler(IEventStore eventStore, ICurrentUser currentUser)
    : ICommandHandler<RecordCompetitionPenalty, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(RecordCompetitionPenalty command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;

        var penalty = new Penalty
        {
            InfractionType = command.InfractionType,
            Scope = command.Scope,
            CompetitorRef = command.CompetitorRef,
            TaskRound = command.TaskRound,
            FlightSequence = command.FlightSequence,
            By = command.By,
        };

        var decision = competition.RecordPenalty(penalty);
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
