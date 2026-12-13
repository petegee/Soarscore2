// The published class definition aggregate root.

using System.Diagnostics.CodeAnalysis;

namespace Soarscore.Domain.PublishedClassDefinition;

/// <summary>The library state of one <see cref="ClassDefinition"/>: content hash, publish and
/// retire dates, which are not properties of the rulebook itself.</summary>
[SuppressMessage("Naming", "CA1724:Type names should not match namespaces",
    Justification = "The type intentionally shares its name with its folder-structure namespace (LADR-0002 §5); the aggregate is the only externally visible type in the namespace, so the collision the rule guards against cannot arise in our own consuming code.")]
public sealed record PublishedClassDefinition
{
    /// <summary>Marten's document identity, not the business identity (<see cref="ContentHash"/>);
    /// only Infrastructure reads or writes it, avoiding a wrapper type.</summary>
    public Guid Id { get; init; }

    public required string ContentHash { get; init; }

    public required ClassDefinition Definition { get; init; }

    public required DateTimeOffset PublishedAt { get; init; }

    /// <summary>Null while active. A retired definition's history is untouched (LADR-0002 §5).</summary>
    public DateTimeOffset? RetiredAt { get; init; }

    /// <summary>The creation event. Every stream begins with exactly one of these.</summary>
    public static PublishedClassDefinition Create(ClassDefinitionPublished @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return new()
        {
            ContentHash = @event.ContentHash,
            Definition = @event.Definition,
            PublishedAt = @event.At,
        };
    }

    /// <summary>Null current folds to null — the ingestion pipeline never retires an unpublished hash.</summary>
    public PublishedClassDefinition Apply(ClassDefinitionRetired @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return this with { RetiredAt = @event.At };
    }

    /// <summary>
    /// Generic replay entry point — same signature <c>ClassDefinitionProjection.Apply</c>
    /// had, so <c>stream.Events.Aggregate(...)</c>-style callers barely change.
    /// </summary>
    public static PublishedClassDefinition? Apply(PublishedClassDefinition? current, ClassDefinitionEvent @event) =>
        @event switch
        {
            ClassDefinitionPublished published => Create(published),
            ClassDefinitionRetired retired => current?.Apply(retired),
            _ => throw new ArgumentException($"Unknown ClassDefinitionEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };
}
