// The seed definitions, in file-name order.
//
// Seven FAI classes, one GliderScore-parity F5J variant, the NZ national soaring
// classes, one NZ club-practice F3K class (GliderScore's task table) and one
// MFNZ free-flight power class. The NZ national classes are a different rulebook
// and need things the FAI corpus does not. Aggregate is a different DISCIPLINE, a
// non-soaring class, expressed without a single soaring concept.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

/// <summary>One class definition and the file-name stem it is emitted under.</summary>
/// <param name="FileName">The definition's file-name stem.</param>
internal sealed record SeedClass(string FileName, ClassDefinition Definition);

internal static class Corpus
{
    /// <summary>
    /// The pinned class count; the tape catalogue is counted separately. A new
    /// class bumps this literal in the same commit that adds its SeedClass.
    /// </summary>
    public const int ExpectedCount = 23;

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
        new("79-nz-c-premier-duration", SeedNzCPremier.Definition),
        new("80-nz-m-ales200", SeedNzMAles200.Definition),
        new("81-nz-m-ndc", SeedNzMNdc.Definition),
        new("83-nz-n-ales123", SeedNzNAles123.Definition),
        new("85-nz-p-radian", SeedNzPRadian.Definition),
        new("85b-nz-f3k-ndc", SeedNzF3KNdc.Definition),
        new("85c-nz-f5j-ndc", SeedF5JNdc.Definition),
        new("85d-nz-f5k-ndc", SeedF5KNdc.Definition),
        new("85e-nz-f3k-gliderscore", SeedNzF3KGliderscore.Definition),
        new("85f-nz-q-f5k", SeedNzQf5K.Definition),
        new("86-nz-x5j", SeedX5J.Definition),
        new("87-nz-h-thermal-2m", SeedNzHThermal2M.Definition),
        new("88-nz-r-eres2m", SeedNzREres2M.Definition),
        new("89-nz-r-ndc", SeedNzRNdc.Definition),
        new("90-aggregate", SeedAggregate.Definition),
    ];
}
