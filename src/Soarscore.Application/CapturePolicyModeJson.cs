using System.Text.Json;
using System.Text.Json.Serialization;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application;

/// <summary>
/// Reads <see cref="CapturePolicyMode"/> fail-closed: an unrecognised or non-string token reads as the organisers-only
/// default, so it cannot make a stream unreadable or open capture. Known names read and write as the shared enum converter would.
/// </summary>
public sealed class CapturePolicyModeConverter : JsonConverter<CapturePolicyMode>
{
    public override CapturePolicyMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && IsKnownName(reader.GetString(), out var mode)
            ? mode
            : CapturePolicyMode.OrganisersOnly;

    private static bool IsKnownName(string? name, out CapturePolicyMode mode) =>
        Enum.TryParse(name, ignoreCase: true, out mode) && Enum.IsDefined(mode);

    public override void Write(Utf8JsonWriter writer, CapturePolicyMode value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString());
    }
}
