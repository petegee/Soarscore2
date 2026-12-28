// One row per competitor, so a person maps to a competitor without widening list rows with
// person data. A response carries its own record, never this row.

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
