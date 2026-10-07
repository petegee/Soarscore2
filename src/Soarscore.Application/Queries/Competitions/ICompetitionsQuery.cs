// The `competitions` read model's query port — kanban/completed/create-competition-steel-thread-plan.md
// WI-1, LADR-0001 §4.2. Defined here, implemented in Soarscore.Infrastructure
// against Marten; IDocumentSession never appears above that project. Mirrors
// People/IPeopleQuery.cs and CompetitionClasses/IClassLibraryQuery.cs.
//
// Deliberately no get-by-id method: high-level-architecture.md is explicit
// that querying by ID folds the stream. GetCompetition (WI-3) goes through
// IEventStore, not this interface — this exists solely for the cross-stream
// listing/filtering a single stream cannot answer.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.Competitions;

public interface ICompetitionsQuery
{
    Task<IReadOnlyList<CompetitionSummary>> SearchAsync(DateOnly? onOrAfter, string? classContentHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// The competition's configured capture policy (D10,
    /// authentication-and-authorisation.md WI-5) — the capture-policy policy's
    /// one read. Null when none has been configured (or the competition itself
    /// is missing): the policy evaluates null as OrganisersOnly, the safe
    /// default, and the handler's authoritative *.notFound is still reachable
    /// through the organiser half.
    /// </summary>
    Task<CapturePolicy?> FindCapturePolicyAsync(CompetitionId competitionRef, CancellationToken cancellationToken = default);

    /// <summary>
    /// The caller's standing in this competition (kanban/backlog/
    /// ss_capture-policy-modes.md WI-1, D10): which competitor a person holds
    /// plus whether that competitor has withdrawn. Null when the person holds
    /// no competitor here — the policy denies that case outright (a
    /// no-competitor caller may not open entries for anyone, Decision 5).
    /// Read-model-only, like FindCapturePolicyAsync: the policy never folds a
    /// stream for this.
    /// </summary>
    Task<CompetitorLookup?> FindCompetitorForPersonAsync(CompetitionId competitionRef, PersonId personId, CancellationToken cancellationToken = default);
}
