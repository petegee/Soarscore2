// One row per competitor, so the capture policy can map a person to a competitor without
// widening list rows with person data. Never served to list views.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>
/// A stored competitor registration: competition, person and the withdrawal marker.
/// </summary>
public sealed record CompetitionCompetitorRow(
    CompetitorId Id,
    CompetitionId CompetitionRef,
    PersonId PersonRef,
    DateTimeOffset? WithdrawnAt);
