// kanban/completed/ss_capture-policy-modes.md WI-1. One row per registered
// competitor — rows of the `competitions` read model in the LADR-0004 §D2
// sense (the PersonIdentityRowDocument precedent: a join row the read model
// grows for a lookup no single stream answers, not a new read model), and the
// policy-only index FindCompetitorForPersonAsync reads.
//
// Why rows here rather than field data on CompetitionSummary: Decision 8
// leaves CompetitionSummary (and the roster) unchanged — widening every list
// row with person ids was rejected on perf/PII grounds
// (CompetitorEventStoreTests' replay test pins the summary as carrying no
// field data). These rows carry exactly the two fields the D10 policy reads
// (PersonRef for the person→competitor map, WithdrawnAt for the
// withdrawn-denied rule) and are never served to list views.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>
/// The stored form of one competitor registration: keyed by
/// <see cref="CompetitorId"/> (minted fresh per registration in
/// RegisterCompetitorHandler, so globally unique), carrying the competition
///// and person it links plus the withdrawal marker the policy denies on.
/// </summary>
public sealed record CompetitionCompetitorRow(
    CompetitorId Id,
    CompetitionId CompetitionRef,
    PersonId PersonRef,
    DateTimeOffset? WithdrawnAt);
