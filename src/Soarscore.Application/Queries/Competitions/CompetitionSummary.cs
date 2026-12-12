// The `competitions` read model: list views without folding a stream per row.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>
/// Non-authoritative row for one competition; class name and hash are copied from the adopted
/// rules so list views need no fold.
/// </summary>
public sealed record CompetitionSummary(
    CompetitionId Id,
    string Name,
    string Location,
    DateOnly StartDate,
    DateOnly EndDate,
    string ClassName,
    string ClassContentHash,
    // "created", "drawn", "accepted" or "finalised": a list label, not authoritative; reopening a
    // task-round after finalisation does not walk it back.
    string State,
    // Null until configured; consumers treat null as OrganisersOnly. No default, so every row
    // names every column.
    CapturePolicy? CapturePolicy,
    // The creating organiser, or null if none (system seeding). Used only for filtering.
    PersonId? OrganiserRef);
