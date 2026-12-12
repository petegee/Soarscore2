// Reason is validated by the decide, being a record of an entitlement ruling. Returns the new
// GroupId so entries can be opened against it.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// Appends a reflight group. <see cref="Members"/> are chosen by the CD;
/// <see cref="Reason"/> records the entitlement (collision, hindrance, timing; F5J 5.5.11.6 b).
/// </summary>
public sealed record AppendReflightGroup(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    IReadOnlyList<CompetitorId> Members,
    string Reason) : ICommand<GroupId>;

public sealed class AppendReflightGroupHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<AppendReflightGroup, GroupId>
{
    public async Task<Result<GroupId>> HandleAsync(
        AppendReflightGroup command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<GroupId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;
        var decision = competition.AppendReflightGroup(
            command.PhaseOrdinal,
            command.RoundOrdinal,
            command.TaskRoundOrdinal,
            [.. command.Members],
            command.Reason,
            clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<GroupId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        if (append.IsFailure)
        {
            return Result<GroupId>.Failure(append.Code!, append.Message!, append.Defects);
        }

        return Result<GroupId>.Success(decision.Value.Group.Id);
    }
}
