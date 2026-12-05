// NZ Class R — E-RES 2M (Provisional), National Decentralised Competition format
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0
//            (NZ.7.9(j), on the flight and landing scoring of NZ.7.9)
//
// Four rounds scored as the sum of the raw scores, with no groups, no
// normalising and no dropped round. That is a different scoring pipeline from
// Class R, so it is a definition of its own.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzRNdc
{
    // NZ.7.9(j)(iii) flights and scoring are Class R's, with raw scores recorded.
    private static TaskDefinition TaskD => SeedNzREres2M.TaskD with
    {
        Name = "Thermal Duration (NDC)",
        Group = null,
        Normalise = null,
    };

    public static ClassDefinition Definition => new()
    {
        Name = "NZ E-RES 2M (Class R, NDC format)",
        FaiDesignation = "",                                                   // a national class; no FAI designation
        Version = "NZMAA Section 5 Soaring, October 2024 Rev 3.0",

        Parameters =
        [
            SeedNzREres2M.MinNewGroup,
            // NZ.7.9(j)(ii) the CD determines the duration of the open rounds;
            // it is contest flow and no score depends on it.
            Params.Number("roundDuration", "s", boundAt: ParameterBindingPoint.BeforeFlying,
                label: "Round duration",
                description: "Duration of each open round in seconds (NZ.7.9(j)(ii); CD determines). Contest flow only; not scored."),
        ],

        Reflight = SeedNzREres2M.Reflight,
        Penalties = SeedNzREres2M.Penalties,

        // NZ states no floor on a competition score; a total never goes negative.
        FloorTotalAtZero = true,

        Phases =
        [
            new()
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Rounds = new()
                {
                    Kind = CompositionKind.FixedSequence,
                    TasksPerRound = 1,
                    MaxRounds = 4,                                              // NZ.7.9(j)(ii) four rounds
                },
                Validity = new() { MinRounds = 4 },                             // NZ.7.9(j)(ii) an NDC contest is four rounds
                TieBreaks = [new EqualPlaces()],                               // NZ states no tie-break: ties stand as equal places
                Tasks = [TaskD],
            },
        ],
    };
}
