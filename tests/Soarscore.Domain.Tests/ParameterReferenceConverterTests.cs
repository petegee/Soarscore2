using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A parameter slot reads and writes as a bare value or as <c>{"param":"name"}</c>, and
/// refuses any other object shape.</summary>
public class ParameterReferenceConverterTests
{
    private static JsonSerializerOptions Options(bool literalsAsStrings = false) => new()
    {
        Converters = { new NumberOrParamConverter(literalsAsStrings), new FlagOrParamConverter() },
    };

    [Theory]
    [InlineData(false, "12.5")]
    [InlineData(true, "\"12.5\"")]
    public void A_number_literal_round_trips_in_the_configured_form(bool literalsAsStrings, string json)
    {
        var options = Options(literalsAsStrings);

        JsonSerializer.Serialize<NumberOrParam>(12.5m, options).Should().Be(json);
        JsonSerializer.Deserialize<NumberOrParam>(json, options).Should().Be(new NumberOrParam.Literal(12.5m));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_number_reference_round_trips_as_a_param_object(bool literalsAsStrings)
    {
        var options = Options(literalsAsStrings);
        const string json = "{\"param\":\"minPerGroup\"}";

        JsonSerializer.Serialize(NumberOrParam.Param("minPerGroup"), options).Should().Be(json);
        JsonSerializer.Deserialize<NumberOrParam>(json, options).Should().Be(new NumberOrParam.Ref("minPerGroup"));
    }

    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    public void A_flag_literal_round_trips_as_a_json_boolean(bool value, string json)
    {
        var options = Options();

        JsonSerializer.Serialize<FlagOrParam>(value, options).Should().Be(json);
        JsonSerializer.Deserialize<FlagOrParam>(json, options).Should().Be(new FlagOrParam.Literal(value));
    }

    [Fact]
    public void A_flag_reference_round_trips_as_a_param_object()
    {
        var options = Options();
        const string json = "{\"param\":\"carryPenalties\"}";

        JsonSerializer.Serialize(FlagOrParam.Param("carryPenalties"), options).Should().Be(json);
        JsonSerializer.Deserialize<FlagOrParam>(json, options).Should().Be(new FlagOrParam.Ref("carryPenalties"));
    }

    [Theory]
    [InlineData("{}", "exactly one property")]
    [InlineData("{\"other\":\"x\"}", "exactly one property")]
    [InlineData("{\"param\":5}", "takes a parameter name")]
    [InlineData("{\"param\":null}", "takes a parameter name")]
    [InlineData("{\"param\":\"x\",\"extra\":1}", "no other properties")]
    [InlineData("{\"param\":\"x\",\"param\":\"y\"}", "no other properties")]
    public void A_malformed_reference_object_is_refused_for_numbers_and_flags_with_the_reason(string json, string reason)
    {
        var options = Options();

        FluentActions.Invoking(() => JsonSerializer.Deserialize<NumberOrParam>(json, options))
            .Should().Throw<JsonException>().WithMessage($"*{reason}*");
        FluentActions.Invoking(() => JsonSerializer.Deserialize<FlagOrParam>(json, options))
            .Should().Throw<JsonException>().WithMessage($"*{reason}*");
    }

    [Fact]
    public void A_truncated_reference_object_is_refused()
    {
        FluentActions.Invoking(() => JsonSerializer.Deserialize<NumberOrParam>("{\"param\":\"x\"", Options()))
            .Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("\"x\"")]
    [InlineData("true")]
    [InlineData("[1]")]
    public void A_non_number_token_is_refused_for_a_number_slot(string json)
    {
        FluentActions.Invoking(() => JsonSerializer.Deserialize<NumberOrParam>(json, Options()))
            .Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("1")]
    [InlineData("\"true\"")]
    [InlineData("[true]")]
    public void A_non_boolean_token_is_refused_for_a_flag_slot(string json)
    {
        FluentActions.Invoking(() => JsonSerializer.Deserialize<FlagOrParam>(json, Options()))
            .Should().Throw<JsonException>();
    }
}
