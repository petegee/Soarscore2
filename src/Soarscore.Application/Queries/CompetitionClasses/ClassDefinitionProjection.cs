// The `class_library` read model: lists published classes across streams.

using Soarscore.Application.Common.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Queries.CompetitionClasses;

/// <summary>
/// Read-side row for a published definition, not authoritative and without the definition.
/// </summary>
/// <param name="Id">Document key: the stream Guid derived from <see cref="ContentHash"/>, the business identity.</param>
public sealed record ClassDefinitionSummary(
    Guid Id,
    string ContentHash,
    string Name,
    string? FaiDesignation,
    string Version,
    DateTimeOffset PublishedAt,
    DateTimeOffset? RetiredAt);

public static class ClassDefinitionProjection
{
    /// <summary>
    /// Folds one event, creating from Published; total over the union, Retired included.
    /// </summary>
    public static ClassDefinitionSummary Apply(ClassDefinitionSummary? current, ClassDefinitionEvent @event) =>
        @event switch
        {
            ClassDefinitionPublished e => new ClassDefinitionSummary(
                ClassDefinitionStreamId.From(e.ContentHash), e.ContentHash, e.Definition.Name, e.Definition.FaiDesignation, e.Definition.Version, e.At, RetiredAt: null),
            ClassDefinitionRetired e => Require(current, e) with { RetiredAt = e.At },
            _ => throw new ArgumentException($"Unknown ClassDefinitionEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };

    private static ClassDefinitionSummary Require(ClassDefinitionSummary? current, ClassDefinitionEvent @event) =>
        current ?? throw new ArgumentException($"{@event.GetType().Name} projected with no current summary — a change event can never be first in the stream.", nameof(@event));
}
