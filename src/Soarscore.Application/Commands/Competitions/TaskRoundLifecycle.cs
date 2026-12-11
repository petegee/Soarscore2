// The task-round lifecycle commands. Reason is a record of a ruling, so the decide validates
// it, not the handler.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// The CD asserting this task-round's scores are in and settled. Never inferred (NFR-4);
/// <see cref="ReopenTaskRound"/> reverses it.
/// </summary>
public sealed record CompleteTaskRound(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal) : ICommand<CompetitionId>;

public sealed record AnnulTaskRound(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    string Reason) : ICommand<CompetitionId>;

/// <summary>Returns a closed task-round to Drawn, so a late score is accepted rather than refused.</summary>
public sealed record ReopenTaskRound(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    string Reason) : ICommand<CompetitionId>;

public sealed class CompleteTaskRoundHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<CompleteTaskRound, CompetitionId>
{
    public Task<Result<CompetitionId>> HandleAsync(CompleteTaskRound command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return TaskRoundLifecycle.AppendAsync(
            eventStore, currentUser.Actor, command.CompetitionRef,
            competition => competition.CompleteTaskRound(
                command.PhaseOrdinal, command.RoundOrdinal, command.TaskRoundOrdinal, clock.GetUtcNow()),
            cancellationToken);
    }
}

public sealed class AnnulTaskRoundHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<AnnulTaskRound, CompetitionId>
{
    public Task<Result<CompetitionId>> HandleAsync(AnnulTaskRound command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return TaskRoundLifecycle.AppendAsync(
            eventStore, currentUser.Actor, command.CompetitionRef,
            competition => competition.AnnulTaskRound(
                command.PhaseOrdinal, command.RoundOrdinal, command.TaskRoundOrdinal, command.Reason, clock.GetUtcNow()),
            cancellationToken);
    }
}

public sealed class ReopenTaskRoundHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<ReopenTaskRound, CompetitionId>
{
    public Task<Result<CompetitionId>> HandleAsync(ReopenTaskRound command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return TaskRoundLifecycle.AppendAsync(
            eventStore, currentUser.Actor, command.CompetitionRef,
            competition => competition.ReopenTaskRound(
                command.PhaseOrdinal, command.RoundOrdinal, command.TaskRoundOrdinal, command.Reason, clock.GetUtcNow()),
            cancellationToken);
    }
}

/// <summary>
/// Shared load, decide, append; generic so each decide keeps its own result type.
/// </summary>
internal static class TaskRoundLifecycle
{
    public static async Task<Result<CompetitionId>> AppendAsync<TEvent>(
        IEventStore eventStore,
        Actor actor,
        CompetitionId competitionRef,
        Func<Competition, Result<TEvent>> decide,
        CancellationToken cancellationToken)
        where TEvent : CompetitionEvent
    {
        var loaded = await CompetitionLoader.LoadAsync(eventStore, competitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;
        var decision = decide(competition);
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            competitionRef.Value, ExpectedVersion.Exact(version), actor, [decision.Value], cancellationToken);

        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<CompetitionId>.Success(competitionRef);
    }
}
