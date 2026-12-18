// Shared JSON conventions for event contracts: `$kind` discriminators, decimals as JSON strings (not numbers, to survive
// double round-trips and jsonb/SQLite numeric handling), and out-of-order metadata properties because jsonb reorders keys.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application;

public static class SoarscoreEventJson
{
    public static readonly JsonSerializerOptions Options = Build();

    private static JsonSerializerOptions Build()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            AllowOutOfOrderMetadataProperties = true,
        };
        options.Converters.Add(new CapturePolicyModeConverter());
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new DecimalAsStringConverter());
        options.Converters.Add(new NumberOrParamConverter(literalsAsStrings: true));
        options.Converters.Add(new FlagOrParamConverter());
        return options;
    }
}

/// <summary>LADR-0001 §4.6: a `decimal` in an event payload is always a JSON string.</summary>
public sealed class DecimalAsStringConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
            ? decimal.Parse(reader.GetString()!, CultureInfo.InvariantCulture)
            : reader.GetDecimal();

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
    }
}
