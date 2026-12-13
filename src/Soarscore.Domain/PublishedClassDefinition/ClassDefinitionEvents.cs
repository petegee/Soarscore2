// Identity is a content hash, so there is no edit: changed content is a new stream. A stream
// is only published, then possibly retired; competitions keep their adopted copy.

using System.Text.Json.Serialization;

namespace Soarscore.Domain.PublishedClassDefinition;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(ClassDefinitionPublished), "classDefinitionPublished")]
[JsonDerivedType(typeof(ClassDefinitionRetired), "classDefinitionRetired")]
public abstract record ClassDefinitionEvent : IDomainEvent
{
    private protected ClassDefinitionEvent() { }
}

/// <summary><see cref="ContentHash"/> is the business identity (SHA-256 of the canonical form),
/// carried because the stream key is only a Guid derived from it.</summary>
public sealed record ClassDefinitionPublished(
    string ContentHash,
    ClassDefinition Definition,
    DateTimeOffset At) : ClassDefinitionEvent;

/// <summary>Removes a definition from the active library. History is untouched (LADR-0002 §5).</summary>
public sealed record ClassDefinitionRetired(
    string Reason,
    DateTimeOffset At) : ClassDefinitionEvent;
