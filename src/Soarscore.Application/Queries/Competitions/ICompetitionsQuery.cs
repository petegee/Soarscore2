// Query port for the `competitions` read model, only for cross-stream listing; lookup by id
// folds the stream.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.Competitions;

public interface ICompetitionsQuery
{
    Task<IReadOnlyList<CompetitionSummary>> SearchAsync(DateOnly? onOrAfter, string? classContentHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// The configured capture policy; null when unset or the competition is missing, which the
    /// policy reads as OrganisersOnly.
    /// </summary>
    Task<CapturePolicy?> FindCapturePolicyAsync(CompetitionId competitionRef, CancellationToken cancellationToken = default);

    /// <summary>
    /// Which competitor a person holds here and whether withdrawn; null when none, which the
    /// policy denies. Read model only.
    /// </summary>
    Task<CompetitorLookup?> FindCompetitorForPersonAsync(CompetitionId competitionRef, PersonId personId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Every competitor registration a person holds, withdrawn ones included, in no promised order.
    /// </summary>
    Task<IReadOnlyList<CompetitionCompetitorRow>> FindCompetitorRowsForPersonAsync(PersonId personId, CancellationToken cancellationToken = default);
}
