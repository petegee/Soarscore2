// One compact JSON string per actor under header `soarscore.actor`, never queried. It has its
// own options because the event converters must not touch it.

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
    /// Wire form: compact JSON with <c>kind</c> (lowercase), <c>personId</c>, <c>provider</c> and
    /// <c>subject</c>, nulls omitted.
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
    /// Null, empty or malformed values read as null: rows may carry no header, and nothing is guessed.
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

    // Separate from Actor: PersonId's default JSON is a nested object, and kind must be a
    // lowercase string.
    private sealed record WireActor(string? Kind, string? PersonId, string? Provider, string? Subject);
}
