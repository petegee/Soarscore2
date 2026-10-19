// kanban/completed/ss_capture-policy-modes.md WI-1. What the capture-policy
// policy (D10) needs to know about one person's standing in one competition:
// which competitor they hold (the OwnEntryOnly entry-binding key) and whether
// that competitor has withdrawn (withdrawn is denied at the policy, Decision
// 2). Deliberately minimal — not the Competitor record: the policy never
// needs the competitor number or registration time, and returning the whole
// aggregate member would widen the policy's read surface for nothing.

using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>
/// One person's standing in one competition: null when the person holds no
/// competitor there (Decision 3: at most one competitor per person per
/// competition, so the mapping is 0..1).
/// </summary>
public sealed record CompetitorLookup(CompetitorId CompetitorRef, DateTimeOffset? WithdrawnAt);
