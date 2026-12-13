// A CD ruling where the class rulebook is silent. Reason and Selection are part of the
// ruling, so the decide validates them.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// Which re-flight attempt stands, Replacement or BetterOf. Only where the rulebook is silent
/// (UndefinedRequiresRuling); last logged wins.
/// </summary>
public sealed record RecordReflightRuling(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    CompetitorId CompetitorRef,
    ReflightSelection Selection,
    string Reason,
    string? By) : ICommand<CompetitionId>;

public sealed class RecordReflightRulingHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<RecordReflightRuling, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(RecordReflightRuling command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;

        var decision = competition.RecordReflightRuling(new ReflightRuling
        {
            TaskRound = new TaskRoundCoordinate(command.PhaseOrdinal, command.RoundOrdinal, command.TaskRoundOrdinal),
            CompetitorRef = command.CompetitorRef,
            Selection = command.Selection,
            Reason = command.Reason,
            By = command.By,
            At = clock.GetUtcNow(),
        });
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
