// No cross-aggregate read: with no live phase there is no accepted draw, so no entries exist.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

/// <summary>
/// Sets the live phase's schedule explicitly instead of drawing. Members keep their flying
/// order, ordinals come from position, and TaskRef may be null only in a FixedSequence phase.
/// </summary>
public sealed record PrescribeDraw(CompetitionId CompetitionId, IReadOnlyList<PrescribedRound> Rounds, string By)
    : ICommand<CompetitionId>;

public sealed class PrescribeDrawHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<PrescribeDraw, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(PrescribeDraw command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        // By is a self-declared CD name, and here it must be non-empty: without it a prescribed draw
        // looks like a generated one in the log.
        if (string.IsNullOrWhiteSpace(command.By))
        {
            return Result<CompetitionId>.Failure(
                "prescribeDraw.byRequired", "By is required — a self-declared CD name, not an authorisation claim.");
        }

        var (competition, version) = loaded.Value;
        var decision = competition.PrescribeDraw(command.Rounds, command.By, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        // ExpectedVersion.Exact arbitrates concurrent prescribes: the loser's retry fails cleanly
        // with prescribeDraw.alreadyDrawn.
        var append = await eventStore.AppendAsync(
            command.CompetitionId.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            // A SHOULD-minimum warning rides beside the id; empty on every other path.
            : Result<CompetitionId>.Success(command.CompetitionId, decision.Advisories);
    }
}
