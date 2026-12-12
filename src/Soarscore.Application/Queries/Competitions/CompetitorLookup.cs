// The person's standing for capture policy: which competitor they hold and whether withdrawn.
// Deliberately minimal.

using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>
/// Null when the person holds no competitor there; a person has at most one per competition.
/// </summary>
public sealed record CompetitorLookup(CompetitorId CompetitorRef, DateTimeOffset? WithdrawnAt);
