// The `competitions` read model — kanban/completed/create-competition-steel-thread-plan.md
// WI-1, LADR-0001 §3/§4.3. One of the four read models the ADR permits; it
// exists solely so a list view can show every competition (name, location,
// dates, class) without folding a stream per row. Mirrors People/PeopleProjection.cs.
//
// A State column was deliberately excluded at first — every row's state was
// identically "created", since only CompetitionCreated was producible, and a
// column with no variance justifies nothing. task-round-lifecycle.md WI-8
// added it once PhaseDrawn and Finalised gave it two more values to hold.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>
/// The projected row for one competition. A read-side denormalisation of
/// <see cref="Competition"/> — nothing here is authoritative; GetCompetition
/// (WI-3) resolves by folding the stream, never from this document.
/// <see cref="ClassName"/> and <see cref="ClassContentHash"/> are denormalised
/// from <see cref="AdoptedRules"/> at creation, so a list view never needs to
/// fold every stream just to show what class each competition runs.
/// </summary>
public sealed record CompetitionSummary(
    CompetitionId Id,
    string Name,
    string Location,
    DateOnly StartDate,
    DateOnly EndDate,
    string ClassName,
    string ClassContentHash,
    /// <summary>
    /// "created" | "drawn" | "accepted" | "finalised" — a list-view label, not
    /// a lifecycle enum: the authoritative state is the folded stream, and a
    /// task-round reopening after finalisation does not walk this back. A
    /// plain string for the same reason Draw.Status is one — no doc source
    /// states the set. ("accepted" added by kanban/in-progress/
    /// draw-acceptance-redraw.md D8: DrawAccepted moves the summary forward,
    /// DrawRejected walks it back to "created".)
    /// </summary>
    string State,
    /// <summary>
    /// The competition's configured capture policy (D10,
    /// authentication-and-authorisation.md WI-5) — positional-parameter
    /// append, deliberately without a default: a read-model row names every
    /// column it carries. Null until CapturePolicyConfigured arrives;
    /// FindCapturePolicyAsync's consumers evaluate null as OrganisersOnly
    /// (D10's safe default).
    /// </summary>
    CapturePolicy? CapturePolicy,
    /// <summary>
    /// The creating organiser's person id, or null for competitions created
    /// before the field existed (or by the system seeder). Filter-only: the
    /// UI's "Competitions I've organised" filter reads this, no extra calls.
    /// </summary>
    PersonId? OrganiserRef);
