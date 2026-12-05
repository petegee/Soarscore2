// NZ F5K (NZ Class Q) — RC Hand Launch Electric Glider, standard contest format
// Rule refs: NZMAA Flying Rules, Section 5: Soaring, October 2024 Rev 3.0 —
//            NZ.7.8 (Class Q, hand-launch electric)

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SeedNzQF5K
{
    public static ClassDefinition Definition => SeedF5KNdc.Definition with
    {
        Name = "NZ F5K Hand Launch Electric Glider",
    };
}
