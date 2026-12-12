// Canonical serialisation: "$kind" must not shadow a property, the discriminator is
// accepted in any position, and MaxDepth 24 caps input. Converters are readability only.

using System.Text.Json;
using System.Text.Json.Serialization;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.SeedData;

internal static class SoarscoreJson
{
    /// <summary>ADR-0002 §4: the input is untrusted, so nesting depth is bounded.</summary>
    public const int IngestionMaxDepth = 24;

    /// <summary>What is checked in: the canonical form, indented, for a reviewable diff.</summary>
    public static readonly JsonSerializerOptions Canonical = Build(indented: true, lenient: false);

    /// <summary>Canonical, unindented — what a content hash is taken over (ADR-0002 §5).</summary>
    public static readonly JsonSerializerOptions Hashable = Build(indented: false, lenient: false);

    /// <summary>The ingestion path: out-of-order discriminators tolerated, canonical order recoverable.</summary>
    public static readonly JsonSerializerOptions Ingestion = Build(indented: true, lenient: true);

    /// <summary>Canonical, resolved through the source-generated context.</summary>
    public static readonly JsonSerializerOptions SourceGenerated = BuildSourceGenerated();

    private static JsonSerializerOptions Build(bool indented, bool lenient)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = indented,
            MaxDepth = IngestionMaxDepth,
            AllowOutOfOrderMetadataProperties = lenient,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new NumberOrParamConverter());
        options.Converters.Add(new FlagOrParamConverter());
        return options;
    }

    private static JsonSerializerOptions BuildSourceGenerated()
    {
        var options = Build(indented: true, lenient: false);
        options.TypeInfoResolver = ClassDefinitionContext.Default;
        return options;
    }
}

// Polymorphic source generation needs Metadata mode and each derived type declared
// [JsonSerializable]; an omission fails at run time, not build time.
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(ClassDefinition))]
[JsonSerializable(typeof(TapeDefinition))]
[JsonSerializable(typeof(TapeMark))]
[JsonSerializable(typeof(Domain.PublishedClassDefinition.ScoreTerm))]
[JsonSerializable(typeof(RateTerm))]
[JsonSerializable(typeof(LookupTerm))]
[JsonSerializable(typeof(PiecewiseTerm))]
[JsonSerializable(typeof(ConstantTerm))]
[JsonSerializable(typeof(ConditionalTerm))]
[JsonSerializable(typeof(Domain.PublishedClassDefinition.Predicate))]
[JsonSerializable(typeof(Comparison))]
[JsonSerializable(typeof(AllOf))]
[JsonSerializable(typeof(FlightSelection))]
[JsonSerializable(typeof(LastFlight))]
[JsonSerializable(typeof(SingleFlight))]
[JsonSerializable(typeof(AllFlights))]
[JsonSerializable(typeof(LastNFlights))]
[JsonSerializable(typeof(BestNFlights))]
[JsonSerializable(typeof(ExactlyNInOrder))]
[JsonSerializable(typeof(LadderFlights))]
[JsonSerializable(typeof(TieBreakDirective))]
[JsonSerializable(typeof(BestDroppedScore))]
[JsonSerializable(typeof(QualifyingPosition))]
[JsonSerializable(typeof(AdditionalFullRound))]
[JsonSerializable(typeof(TieBreakFlyoff))]
[JsonSerializable(typeof(ClassificationRounds))]
[JsonSerializable(typeof(EqualPlaces))]
[JsonSerializable(typeof(UndefinedRequiresRuling))]
[JsonSerializable(typeof(NumberOrParam))]
[JsonSerializable(typeof(FlagOrParam))]
internal sealed partial class ClassDefinitionContext : JsonSerializerContext;
