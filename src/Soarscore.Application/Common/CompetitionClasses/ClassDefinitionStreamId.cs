// Deterministic Guid from the first 16 bytes of the content hash, used only as the stream
// key. The business identity everywhere is still the full hash.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Common.CompetitionClasses;

public static class ClassDefinitionStreamId
{
    public static Guid From(string contentHash)
    {
        var bytes = Convert.FromHexString(contentHash);
        if (bytes.Length < 16)
            throw new ArgumentException($"Content hash is too short to derive a stream id from: '{contentHash}'.", nameof(contentHash));

        return new Guid(bytes[..16]);
    }

    public static Guid From(ClassDefinitionPublished @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return From(@event.ContentHash);
    }
}
