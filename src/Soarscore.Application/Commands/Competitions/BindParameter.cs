// By is validated here: it is a self-declared CD name, an audit breadcrumb rather than an
// authorisation claim, so it need only be non-empty.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.Competitions;

public sealed record BindParameter(
    CompetitionId CompetitionRef,
    string ParameterName,
    MeasuredValue Value,
    string By,
    int? PhaseOrdinal = null,
    int? RoundOrdinal = null) : ICommand<CompetitionId>;

public sealed class BindParameterHandler(IEventStore eventStore, IEntryQuery entryQuery, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<BindParameter, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(BindParameter command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        if (string.IsNullOrWhiteSpace(command.By))
        {
            return Result<CompetitionId>.Failure(
                "competition.parameter.byRequired", "By is required — a self-declared CD name, not an authorisation claim.");
        }

        var (competition, version) = loaded.Value;

        // Competition cannot know whether the round has flown, so resolve it here; only a
        // round-scoped bind can be round-frozen.
        var roundHasEntries = false;
        if (command.PhaseOrdinal is { } phaseOrdinal && command.RoundOrdinal is { } roundOrdinal)
        {
            var entries = await entryQuery.FindAsync(
                command.CompetitionRef, phaseOrdinal, roundOrdinal, null, null, null, cancellationToken: cancellationToken);
            roundHasEntries = entries.Count > 0;
        }

        var decision = competition.BindParameter(
            command.ParameterName, command.Value, command.By, clock.GetUtcNow(),
            command.PhaseOrdinal, command.RoundOrdinal, roundHasEntries);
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
