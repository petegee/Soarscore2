// Per-competition capture policy: who may enter which scores for one competition. Competition-level configuration,
// never class data; the ordered evaluation belongs to the Application layer.

using Soarscore.Domain.People;

namespace Soarscore.Domain.Competitions;

public enum CapturePolicyMode { OrganisersOnly, CompetitorsOnly, OwnEntryOnly, AllowList }

/// <summary>
/// The competition's capture policy, a value object replaced whole by each <see cref="CapturePolicyConfigured"/>.
/// <see cref="Capturers"/> is the allow-list the AllowList mode reads; other modes leave it empty.
/// </summary>
public sealed record CapturePolicy(CapturePolicyMode Mode, IReadOnlyList<PersonId> Capturers);
