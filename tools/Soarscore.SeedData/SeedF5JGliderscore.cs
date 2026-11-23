// FAI F5J, GliderScore restart parity.
//
// The FAI F5J class unchanged except that a flight zeroed for a propeller still
// turning after the motor run (5.5.11.7 g) cannot be dropped, as GliderScore
// keeps it when its motor-restart option is "allowed but cannot discard". FAI
// 5.5.11.1.3 lets a local rule drop such a zero, so this variant departs from the
// FAI text on purpose; 30-f5j keeps the FAI behaviour.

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
