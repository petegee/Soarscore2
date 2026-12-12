// F5J, GliderScore restart parity: a 5.5.11.7 g propeller zero cannot be dropped.
// A deliberate departure: FAI 5.5.11.1.3 lets a local rule drop such a zero.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedF5JGliderscore
{
    public static ClassDefinition Definition
    {
        get
        {
            var fai = SeedF5J.Definition;
            return fai with
            {
                Version = "FAI F5 Electric 2026 ed.2 (GliderScore restart parity)",
                Phases =
                [
                    .. fai.Phases.Select(phase => phase with
                    {
                        Drops =
                        [
                            .. phase.Drops.Select(drop => drop with
                            {
                                UndroppableInfractions = ["propellerTurningAfterRun"],
                            }),
                        ],
                    }),
                ],
            };
        }
    }
}
