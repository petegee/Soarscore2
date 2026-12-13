// Read-only tape load options. Application must not reference the seed tool, so the minimal
// wire shape is copied here.

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soarscore.Application.Tapes;

/// <summary>One mark as carried on the wire: UpTo nullable because a null there is a load-time refusal, not a parse error.</summary>
public sealed record TapeMarkDocument(decimal? UpTo, decimal Reading);

/// <summary>One tape file as carried on the wire (camelCase name/unit/marks/offTapeReading).</summary>
public sealed record TapeDocument
{
    public string? Name { get; init; }

    public string? Unit { get; init; }

    public ImmutableArray<TapeMarkDocument> Marks { get; init; }

    public decimal? OffTapeReading { get; init; }
}

public static class TapeIngestion
{
    /// <summary>ADR-0002 §4: the input is untrusted, so nesting depth is bounded. Copied from SoarscoreJson.IngestionMaxDepth.</summary>
    public const int MaxDepth = 24;

    /// <summary>What each seed tape file is parsed through at startup load.</summary>
    public static readonly JsonSerializerOptions Options = Build();

    private static JsonSerializerOptions Build()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            MaxDepth = MaxDepth,
            AllowOutOfOrderMetadataProperties = true,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
