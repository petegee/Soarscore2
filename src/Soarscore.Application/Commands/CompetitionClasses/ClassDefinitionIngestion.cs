// Input is untrusted, so size ceilings run before the adoption checks to bound their work.
// Options copy the seed tool's ingestion settings: plain JSON numbers, depth 24.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.CompetitionClasses;

public static class ClassDefinitionIngestion
{
    /// <summary>ADR-0002 §4: the input is untrusted, so nesting depth is bounded. Copied from SoarscoreJson.IngestionMaxDepth.</summary>
    public const int MaxDepth = 24;

    /// <summary>The request-body cap for every POST route, enforced at the Api before any JSON is parsed; not checked by this file's CheckLimits.</summary>
    public const long MaxPayloadBytes = 262_144;

    public const int MaxParametersPerDefinition = 64;

    public const int MaxTasksPerPhase = 64;

    public const int MaxScoreTermsPerTask = 64;

    public const int MaxBandsPerTerm = 16;

    public const int MaxRowsPerTerm = 64;

    /// <summary>What a `POST /publish-class-definition` body binds through.</summary>
    public static readonly JsonSerializerOptions Options = Build();

    /// <summary>
    /// Count ceilings only; payload size and nesting depth are refused before a definition exists.
    /// </summary>
    public static IReadOnlyList<Defect> CheckLimits(ClassDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return
        [
            .. CheckCount(definition.Parameters.Length, MaxParametersPerDefinition, "$.parameters", "parameters"),
            .. definition.Phases.SelectMany(CheckPhaseLimits),
        ];
    }

    private static IEnumerable<Defect> CheckPhaseLimits(PhaseDefinition phase, int phaseIndex)
    {
        var phasePath = string.Create(CultureInfo.InvariantCulture, $"$.phases[{phaseIndex}]");

        return CheckCount(phase.Tasks.Length, MaxTasksPerPhase, $"{phasePath}.tasks", "tasks")
            .Concat(phase.Tasks.SelectMany((task, t) =>
                CheckTaskLimits(task, string.Create(CultureInfo.InvariantCulture, $"{phasePath}.tasks[{t}]"))));
    }

    private static IEnumerable<Defect> CheckTaskLimits(TaskDefinition task, string taskPath) =>
        CheckCount(task.Score.Length + task.ScoreNormalised.Length, MaxScoreTermsPerTask, $"{taskPath}.score", "score terms")
            .Concat(task.Score.Concat(task.ScoreNormalised).SelectMany(term => CheckTermLimits(term, taskPath)));

    private static IEnumerable<Defect> CheckTermLimits(ScoreTerm term, string path) => term switch
    {
        PiecewiseTerm piecewise => CheckCount(piecewise.Bands.Length, MaxBandsPerTerm, $"{path}.bands", "bands"),
        LookupTerm lookup => CheckCount(lookup.Rows.Length, MaxRowsPerTerm, $"{path}.rows", "rows"),
        ConditionalTerm conditional => CheckTermLimits(conditional.Then, $"{path}.then")
            .Concat(CheckOptionalTermLimits(conditional.Else, $"{path}.else")),
        _ => [],
    };

    private static IEnumerable<Defect> CheckOptionalTermLimits(ScoreTerm? term, string path) =>
        term is null ? [] : CheckTermLimits(term, path);

    private static IEnumerable<Defect> CheckCount(int actual, int max, string path, string what)
    {
        if (actual <= max)
        {
            yield break;
        }

        yield return new Defect(
            $"class-definition.ingestion.too-many-{what.Replace(' ', '-')}",
            path,
            string.Create(CultureInfo.InvariantCulture, $"Too many {what}: {actual} exceeds the ingestion limit of {max}."));
    }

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
        options.Converters.Add(new NumberOrParamConverter());
        options.Converters.Add(new FlagOrParamConverter());
        return options;
    }
}
