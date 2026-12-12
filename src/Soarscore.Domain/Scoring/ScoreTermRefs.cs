// The one conditional unwrap for "which metric does this term consume", shared so that the per-term
// wire projection and the engine's target clamp cannot drift apart.

using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

public static class ScoreTermRefs
{
    /// <summary>
    /// The metric this term consumes, or null for <see cref="ConstantTerm"/>; a conditional unwraps
    /// to its Then branch, else its Else.
    /// </summary>
    public static string? GetTermMetricRef(ScoreTerm term) => term switch
    {
        RateTerm t => t.MetricRef,
        LookupTerm t => t.MetricRef,
        PiecewiseTerm t => t.MetricRef,
        ConditionalTerm t => GetTermMetricRef(t.Then)
                           ?? (t.Else is not null ? GetTermMetricRef(t.Else) : null),
        _ => null,
    };
}
