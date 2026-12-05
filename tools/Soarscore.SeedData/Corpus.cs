// The seed definitions, in file-name order.
//
// Seven FAI classes, one GliderScore-parity F5J variant, twelve NZ national
// soaring ones, one NZ club-practice F3K class (GliderScore's task table) and
// one MFNZ free-flight power class. The NZ national classes are a different
// rulebook: they need things the FAI corpus does not, and one of them — Class M
// adding its landing bonus after normalisation — would otherwise mis-score a
// class that adopted and ran cleanly. Aggregate is here because it is a
// different DISCIPLINE, a non-soaring class, and the model expresses it without
// a single soaring concept.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

/// <summary>One class definition and the file-name stem it is emitted under.</summary>
/// <param name="FileName">The definition's file-name stem.</param>
internal sealed record SeedClass(string FileName, ClassDefinition Definition);

internal static class Corpus
{
    /// <summary>
    /// The pinned class count (tape-points-landing-seeds.md WI-2: the tape
    /// catalogue is counted separately and the class corpus shows no delta from
    /// that story). A new class bumps this literal in the same commit that adds
    /// its SeedClass — the count moves only by an explicit corpus change.
    /// </summary>
    public const int ExpectedCount = 22;

    public static ImmutableArray<SeedClass> All =>
    [
        new("10-f3k", SeedF3K.Definition),
        new("20-f3b", SeedF3B.Definition),
        new("30-f5j", SeedF5J.Definition),
        new("31-f5j-gliderscore", SeedF5JGliderscore.Definition),
        new("40-f5k", SeedF5K.Definition),
        new("50-f3j", SeedF3J.Definition),
        new("60-f5l", SeedF5L.Definition),
        new("70-f3f", SeedF3F.Definition),
        new("80-nz-m-ales200", SeedNzMAles200.Definition),
        new("81-nz-m-ndc", SeedNzMNdc.Definition),
        new("83-nz-n-ales123", SeedNzNAles123.Definition),
        new("85-nz-p-radian", SeedNzPRadian.Definition),
        new("85b-nz-f3k-ndc", SeedNzF3KNdc.Definition),
        new("85c-nz-f5j-ndc", SeedF5JNdc.Definition),
        new("85d-nz-f5k-ndc", SeedF5KNdc.Definition),
        new("85e-nz-f3k-gliderscore", SeedNzF3KGliderscore.Definition),
        new("85f-nz-q-f5k", SeedNzQF5K.Definition),
        new("86-nz-x5j", SeedX5J.Definition),
        new("87-nz-h-thermal-2m", SeedNzHThermal2M.Definition),
        new("88-nz-r-eres2m", SeedNzREres2M.Definition),
        new("89-nz-r-ndc", SeedNzRNdc.Definition),
        new("90-aggregate", SeedAggregate.Definition),
    ];
}
