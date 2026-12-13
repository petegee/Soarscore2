// Scenario state shared by context injection so AssigningSpots reuses the draw-acceptance
// Givens. Only AcceptingTheDrawSteps writes it; Competitors is live, not a copy.

using Soarscore.Domain.Competitions;

namespace Soarscore.Acceptance.Tests.Support;

public sealed class DrawAcceptanceState
{
    public CompetitionId CompetitionId { get; set; } = default!;

    public IReadOnlyList<CompetitorId> Competitors { get; set; } = [];
}
