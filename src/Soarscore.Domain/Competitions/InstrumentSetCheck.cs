using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Competitions;

internal static class InstrumentSetCheck
{
    /// <summary>Checks each instrument and every lookup it would compose with, using scoring's own
    /// <c>TapeComposition.Compose</c>. First defect wins, keeping its <c>tapeComposition.*</c> code.</summary>
    internal static Defect? Validate(ClassDefinition definition, ImmutableArray<DeclaredInstrument> instruments, string codePrefix)
    {
        var seen = new HashSet<string>();
        foreach (var binding in instruments)
        {
            if (string.IsNullOrWhiteSpace(binding.Instrument))
            {
                return new Defect($"{codePrefix}.instrumentBlank", "$.instruments", "A declared instrument must be named.");
            }

            if (!seen.Add(binding.Instrument))
            {
                return new Defect(
                    $"{codePrefix}.duplicateInstrument",
                    "$.instruments",
                    $"Instrument '{binding.Instrument}' is declared more than once — a measurement names an instrument, so names must resolve uniquely.");
            }

            if (string.IsNullOrWhiteSpace(binding.Metric))
            {
                return new Defect(
                    $"{codePrefix}.metricBlank",
                    "$.instruments",
                    $"Instrument '{binding.Instrument}' names no metric — a declaration binds a tape to a named metric.");
            }

            var metric = definition.Phases
                .SelectMany(p => p.Tasks)
                .SelectMany(t => t.Metrics)
                .FirstOrDefault(m => m.Name == binding.Metric);
            if (metric is null)
            {
                return new Defect(
                    $"{codePrefix}.metricNotDeclared",
                    "$.instruments",
                    $"Instrument '{binding.Instrument}' names metric '{binding.Metric}', which no adopted task declares.");
            }

            if (metric.Kind != MeasuredKind.Number)
            {
                return new Defect(
                    $"{codePrefix}.metricNotNumeric",
                    "$.instruments",
                    $"Instrument '{binding.Instrument}' names metric '{binding.Metric}', which is a {metric.Kind} metric — a tape reads numbers.");
            }

            foreach (var lookup in LookupTermsOver(definition, binding.Metric))
            {
                var composed = TapeComposition.Compose(binding.Scale, metric, lookup);
                if (composed.IsFailure)
                {
                    return new Defect(
                        composed.Code!,
                        "$.instruments",
                        $"Instrument '{binding.Instrument}' cannot score metric '{binding.Metric}': " +
                        "that side of the tape cannot score this class — " +
                        composed.Message);
                }
            }
        }

        return null;
    }

    /// <summary>Every LookupTerm over <paramref name="metric"/>, including ScoreNormalised and
    /// conditional branches, so declaration checks every lookup composition could reach.</summary>
    private static IEnumerable<LookupTerm> LookupTermsOver(ClassDefinition definition, string metric)
    {
        foreach (var task in definition.Phases.SelectMany(p => p.Tasks))
        {
            foreach (var term in task.Score.Concat(task.ScoreNormalised))
            {
                foreach (var lookup in LookupTermsIn(term))
                {
                    if (lookup.MetricRef == metric)
                    {
                        yield return lookup;
                    }
                }
            }
        }
    }

    private static IEnumerable<LookupTerm> LookupTermsIn(ScoreTerm term)
    {
        switch (term)
        {
            case LookupTerm lookup:
                yield return lookup;
                break;
            case ConditionalTerm conditional:
                foreach (var inner in LookupTermsIn(conditional.Then))
                {
                    yield return inner;
                }

                if (conditional.Else is { } otherwise)
                {
                    foreach (var inner in LookupTermsIn(otherwise))
                    {
                        yield return inner;
                    }
                }

                break;
        }
    }
}
