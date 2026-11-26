using System.Collections.Immutable;

namespace Soarscore.Domain;

public static class UnorderedPairs
{
    /// <summary>Every two-element combination of <paramref name="items"/> by position, each pair once, in input order.</summary>
    public static IEnumerable<(T First, T Second)> PairsOf<T>(this IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return items.SelectMany(
            (_, index) => items.Skip(index + 1),
            (first, second) => (first, second));
    }

    public static IEnumerable<(T First, T Second)> PairsOf<T>(this ImmutableArray<T> items) =>
        ((IReadOnlyList<T>)items).PairsOf();
}
