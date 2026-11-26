using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Competitions;

internal static class InstrumentSetCheck
{
    /// <summary>
    /// The pairing checks shared by declaration and correction: names, metric
    /// declared and numeric, and every lookup over the metric composable with
    /// the tape through WI-1's <see cref="TapeComposition.Compose(ReadingScale, MetricDefinition, LookupTerm)"/> — the
    /// same function scoring will resolve through (WI-4), so a refused pairing
    /// can never reach scoring in any form. First defect wins: declaration-time
    /// refusal is actionable per pairing, not a batch report. A refused
    /// pairing keeps WI-1's stable <c>tapeComposition.*</c> code — surfaced
    /// unchanged, the capture-handler precedent — wrapped in the declaration's
    /// answer: that side of the tape cannot score this class.
    /// </summary>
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

    /// <summary>
    /// Every LookupTerm consuming <paramref name="metric"/>, wherever it sits:
    /// the raw Score list, the post-normalisation ScoreNormalised list, and
    /// inside any ConditionalTerm's branches. Composition rewrites only what a
    /// lookup is evaluated against (owner decision 7) — so the declaration
    /// check must see every lookup it could reach, not just top-level ones. A
    /// metric no lookup consumes composes vacuously and contributes no check.
    /// </summary>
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
