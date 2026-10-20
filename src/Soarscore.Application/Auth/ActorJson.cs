// The actor header convention — kanban/completed/event-actor-attribution.md
// §"The actor header contract", WI-2. One canonical compact JSON string per
// actor under the header key `soarscore.actor`. The value is opaque to the
// store and never queried (LADR-0001 §4.5 applied to metadata).
//
// Deliberately NOT SoarscoreEventJson.Options: that carries domain converters
// (decimals-as-strings, polymorphic $kind, AllowOutOfOrderMetadataProperties)
// which must not touch this value. The dedicated options below are the whole
// contract: camelCase keys, null fields omitted.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Soarscore.Domain.People;

namespace Soarscore.Application.Auth;

public static class ActorJson
{
    public const string HeaderKey = "soarscore.actor";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// The canonical wire form: one compact JSON object, keys <c>kind</c>
    /// (lowercase), <c>personId</c> (a Guid "D" string), <c>provider</c>,
    /// <c>subject</c>, with null fields omitted.
    /// </summary>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "The kind field is a lowercase wire contract stored in existing rows (WI-2 actor-header convention); uppercasing would change stored data. Invariant, ASCII enum names only — no round-trip hazard, and no security decision rests on the casing.")]
    public static string Serialize(Actor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var wire = new WireActor(
            actor.Kind.ToString().ToLowerInvariant(),
            actor.PersonId?.Value.ToString("D"),
            actor.Provider,
            actor.Subject);

        return JsonSerializer.Serialize(wire, Options);
    }

    /// <summary>
    /// Reads the wire form back. Null, empty, non-JSON or structurally wrong
    /// values read as null — the store may hand back pre-existing rows with no
    /// header, and nothing is guessed.
    /// </summary>
    public static Actor? TryParse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        WireActor? wire;
        try
        {
            wire = JsonSerializer.Deserialize<WireActor>(value, Options);
        }
        catch (JsonException)
        {
            return null;
        }

        // Enum.TryParse accepts numeric strings; reject an out-of-range kind so
        // garbage does not become an invented ActorKind.
        if (wire?.Kind is null
            || !Enum.TryParse<ActorKind>(wire.Kind, ignoreCase: true, out var kind)
            || !Enum.IsDefined(kind))
        {
            return null;
        }

        PersonId? personId = null;
        if (wire.PersonId is not null)
        {
            if (!Guid.TryParse(wire.PersonId, out var guid))
            {
                return null;
            }

            personId = new PersonId(guid);
        }

        return new Actor(kind, personId, wire.Provider, wire.Subject);
    }

    // The wire shape. Kept separate from Actor because PersonId is a Domain
    // value object whose default JSON shape (a nested { value }) is not the
    // contract, and because kind is a lowercase string rather than an enum
    // handled by JsonStringEnumConverter's casing.
    private sealed record WireActor(string? Kind, string? PersonId, string? Provider, string? Subject);
}
