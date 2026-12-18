// Converters live in Domain because every project serialising a ClassDefinition needs them.
// Hand-written, as System.Text.Json rejects [JsonPolymorphic] alongside a converter.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soarscore.Domain.PublishedClassDefinition;

/// <summary>A number, or <c>{"param":"name"}</c>; <paramref name="literalsAsStrings"/> stores literals as JSON strings.</summary>
public sealed class NumberOrParamConverter(bool literalsAsStrings = false) : JsonConverter<NumberOrParam>
{
    public override NumberOrParam Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Number => new NumberOrParam.Literal(reader.GetDecimal()),
            JsonTokenType.String when literalsAsStrings => new NumberOrParam.Literal(decimal.Parse(reader.GetString()!, CultureInfo.InvariantCulture)),
            JsonTokenType.StartObject => new NumberOrParam.Ref(ReadParamObject(ref reader)),
            _ => throw new JsonException($"Expected a number or a parameter reference, found {reader.TokenType}."),
        };

    public override void Write(Utf8JsonWriter writer, NumberOrParam value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        switch (value)
        {
            case NumberOrParam.Literal literal when literalsAsStrings:
                writer.WriteStringValue(literal.Value.ToString(CultureInfo.InvariantCulture));
                break;
            case NumberOrParam.Literal literal:
                writer.WriteNumberValue(literal.Value);
                break;
            case NumberOrParam.Ref reference:
                WriteParamObject(writer, reference.ParameterName);
                break;
        }
    }

    internal static string ReadParamObject(ref Utf8JsonReader reader)
    {
        // The reader is on StartObject.
        if (!reader.Read() || reader.TokenType != JsonTokenType.PropertyName || reader.GetString() != "param")
            throw new JsonException("A parameter reference is an object with exactly one property, \"param\".");
        if (!reader.Read() || reader.TokenType != JsonTokenType.String)
            throw new JsonException("\"param\" takes a parameter name.");
        var name = reader.GetString()!;
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject)
            throw new JsonException("A parameter reference carries no other properties.");
        return name;
    }

    internal static void WriteParamObject(Utf8JsonWriter writer, string name)
    {
        writer.WriteStartObject();
        writer.WriteString("param", name);
        writer.WriteEndObject();
    }
}

/// <summary>A boolean, or <c>{"param":"name"}</c>. PromotionRule.carryPenalties only.</summary>
public sealed class FlagOrParamConverter : JsonConverter<FlagOrParam>
{
    public override FlagOrParam Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.True => new FlagOrParam.Literal(true),
            JsonTokenType.False => new FlagOrParam.Literal(false),
            JsonTokenType.StartObject => new FlagOrParam.Ref(NumberOrParamConverter.ReadParamObject(ref reader)),
            _ => throw new JsonException($"Expected a boolean or a parameter reference, found {reader.TokenType}."),
        };

    public override void Write(Utf8JsonWriter writer, FlagOrParam value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        switch (value)
        {
            case FlagOrParam.Literal literal:
                writer.WriteBooleanValue(literal.Value);
                break;
            case FlagOrParam.Ref reference:
                NumberOrParamConverter.WriteParamObject(writer, reference.ParameterName);
                break;
        }
    }
}
