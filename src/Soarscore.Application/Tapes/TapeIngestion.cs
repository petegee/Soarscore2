// The tape ingestion options — ss_tape-catalogue-on-the-wire.md WI-0.
//
// src must not reference Soarscore.SeedData (ClassDefinitionIngestion.cs:8-14
// precedent — copy, don't reference), so the minimal tape wire shape and its
// JSON options are ported here: camelCase, MaxDepth = 24 copied from
// SoarscoreJson.IngestionMaxDepth, same as ClassDefinitionIngestion.MaxDepth.
// The seed tool stays the sole author; this is the read-only load path.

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
