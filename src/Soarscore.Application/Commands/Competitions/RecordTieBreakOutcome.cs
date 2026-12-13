// Does not check that the group is pending (it may land any time, NFR-4); an outcome matching
// no halted group is inert.

using System.Collections.Immutable;
using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// The CD's ordering for a tie group whose ladder halted. Validated for shape and rules, not
/// pending-ness; re-recording supersedes, last logged wins.
/// </summary>
public sealed record RecordTieBreakOutcome(
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    TieBreakDirective Directive,
    ImmutableArray<TieBreakOutcomePlacing> Placings,
    string Reason,
    string? By = null) : ICommand<CompetitionId>;

public sealed class RecordTieBreakOutcomeHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<RecordTieBreakOutcome, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(RecordTieBreakOutcome command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (competition, version) = loaded.Value;

        var decision = competition.RecordTieBreakOutcome(new TieBreakOutcome
        {
            PhaseOrdinal = command.PhaseOrdinal,
            Directive = command.Directive,
            Placings = command.Placings,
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
