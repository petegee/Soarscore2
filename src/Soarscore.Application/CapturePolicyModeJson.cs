using System.Text.Json;
using System.Text.Json.Serialization;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application;

/// <summary>
/// Reads <see cref="CapturePolicyMode"/> mode-agnostically and fail-closed: a
/// mode token the model does not recognise — an unknown name, or anything
/// that is not a mode string at all — reads as the organisers-only default,
/// so an unknown mode can neither make a competition stream unreadable nor
/// read as an open capture mode. Registered ahead of the shared enum
/// converter, which would reject such a token outright; every mode name the
/// model knows reads and writes exactly as that converter would.
/// </summary>
public sealed class CapturePolicyModeConverter : JsonConverter<CapturePolicyMode>
{
    public override CapturePolicyMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
        && Enum.TryParse(reader.GetString(), ignoreCase: true, out CapturePolicyMode mode)
            ? mode
            : CapturePolicyMode.OrganisersOnly;

    public override void Write(Utf8JsonWriter writer, CapturePolicyMode value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString());
    }
}
