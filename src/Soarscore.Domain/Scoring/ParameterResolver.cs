// Resolves NumberOrParam/FlagOrParam to concrete values and builds ResolvedTask snapshots,
// so pipeline stages never resolve parameter refs themselves.

using System.Collections.Immutable;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Thrown when a ParameterRef has no corresponding binding in the bindings dictionary.
/// </summary>
public sealed class UnresolvedParameterException : Exception
{
    public string ParameterName { get; }

    public UnresolvedParameterException(string parameterName)
        : base($"Parameter '{parameterName}' has no binding in the provided bindings dictionary.")
    {
        ParameterName = parameterName;
    }

    public UnresolvedParameterException(string parameterName, string? message)
        : base(message ?? $"Parameter '{parameterName}' has no binding.")
    {
        ParameterName = parameterName;
    }

    public UnresolvedParameterException()
        : this(string.Empty)
    {
    }

    public UnresolvedParameterException(string message, Exception innerException)
        : base(message, innerException)
    {
        ParameterName = string.Empty;
    }
}

/// <summary>
/// Resolves NumberOrParam/FlagOrParam to concrete values and produces
/// ResolvedTask snapshots.
/// </summary>
public static class ParameterResolver
{
    /// <summary>
    /// A literal passes through; a ref takes its binding, else the parameter's default.
    /// Throws UnresolvedParameterException when it has neither.
    /// </summary>
    public static decimal Resolve(
        NumberOrParam value,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        return value switch
        {
            NumberOrParam.Literal l => l.Value,
            NumberOrParam.Ref r => ResolveBinding(r.ParameterName, bindings, declaredParameters),
            _ => throw new ArgumentException($"Unknown NumberOrParam subtype: {value.GetType().Name}", nameof(value)),
        };
    }

    /// <summary>
    /// Resolve with a fallback when the slot itself is null.
    /// </summary>
    public static decimal ResolveOr(
        NumberOrParam? value,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters,
        decimal @default)
    {
        return value is not null ? Resolve(value, bindings, declaredParameters) : @default;
    }

    // ----------------------------------------------------- FlagOrParam

    /// <summary>
    /// Resolve a FlagOrParam to a concrete bool.
    /// </summary>
    public static bool ResolveFlag(
        FlagOrParam value,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        return value switch
        {
            FlagOrParam.Literal l => l.Value,
            FlagOrParam.Ref r => ResolveFlagBinding(r.ParameterName, bindings, declaredParameters),
            _ => throw new ArgumentException($"Unknown FlagOrParam subtype: {value.GetType().Name}", nameof(value)),
        };
    }

    /// <summary>
    /// Resolve with a fallback when the slot itself is null.
    /// </summary>
    public static bool ResolveFlagOr(
        FlagOrParam? value,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters,
        bool @default)
    {
        return value is not null ? ResolveFlag(value, bindings, declaredParameters) : @default;
    }

    /// <summary>
    /// Resolve every NumberOrParam/FlagOrParam slot of a task against the bindings.
    /// </summary>
    public static ResolvedTask ResolveTask(
        TaskDefinition task,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        ArgumentNullException.ThrowIfNull(task);

        return new ResolvedTask(
            Code: task.Code,
            Name: task.Name,
            Metrics: task.Metrics,
            Flights: task.Flights,
            Timing: ResolveTiming(task.Timing, bindings, declaredParameters),
            Group: task.Group is not null ? ResolveGroup(task.Group, bindings, declaredParameters) : null,
            Normalise: task.Normalise,
            ValidWhen: task.ValidWhen,
            FlightValidWhen: task.FlightValidWhen,
            RawScore: task.RawScore,
            Reflight: task.Reflight,
            Score: ResolveScoreTerms(task.Score, bindings, declaredParameters),
            ScoreNormalised: ResolveScoreTerms(task.ScoreNormalised, bindings, declaredParameters),
            FloorAtZero: task.FloorAtZero
        );
    }

    /// <summary>
    /// True if <paramref name="task"/> names <paramref name="parameterName"/> in any ParameterRef slot
    /// of its Timing, Group, Reflight override or score term lists.
    /// </summary>
    public static bool TaskReferencesParameter(TaskDefinition task, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(task);

        if (References(task.Timing.WorkingTime, parameterName))
            return true;
        if (References(task.Timing.PreparationTime, parameterName))
            return true;
        if (References(task.Timing.MaxLaunches, parameterName))
            return true;
        if (task.Group is not null && References(task.Group.MinPerGroup, parameterName))
            return true;
        if (task.Reflight?.MinNewGroupSize is not null && References(task.Reflight.MinNewGroupSize, parameterName))
            return true;
        if (task.Score.Any(t => ScoreTermReferences(t, parameterName)))
            return true;
        if (task.ScoreNormalised.Any(t => ScoreTermReferences(t, parameterName)))
            return true;

        return false;
    }

    private static bool References(NumberOrParam? value, string parameterName) =>
        value is NumberOrParam.Ref r && r.ParameterName == parameterName;

    private static bool ScoreTermReferences(ScoreTerm term, string parameterName) =>
        term switch
        {
            RateTerm t => References(t.Cap, parameterName),

            PiecewiseTerm t => References(t.Origin, parameterName)
                || t.Bands.Any(b => References(b.From, parameterName) || References(b.To, parameterName)),

            ConditionalTerm t => ScoreTermReferences(t.Then, parameterName)
                || (t.Else is not null && ScoreTermReferences(t.Else, parameterName)),

            LookupTerm or ConstantTerm => false,

            _ => throw new ArgumentException($"Unknown ScoreTerm subtype: {term.GetType().Name}", nameof(term)),
        };

    // --------------------------------------------------------- private

    private static decimal ResolveBinding(
        string parameterName,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        var value = ResolveBindingOrDefault(parameterName, bindings, declaredParameters);

        if (value.Kind != MeasuredKind.Number)
        {
            throw new UnresolvedParameterException(parameterName,
                $"Parameter '{parameterName}' is bound as {value.Kind}, but Number was expected.");
        }

        if (value.Number is null)
        {
            throw new UnresolvedParameterException(parameterName,
                $"Parameter '{parameterName}' is bound but has no Number value.");
        }

        return value.Number.Value;
    }

    private static bool ResolveFlagBinding(
        string parameterName,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        var value = ResolveBindingOrDefault(parameterName, bindings, declaredParameters);

        if (value.Kind != MeasuredKind.Flag)
        {
            throw new UnresolvedParameterException(parameterName,
                $"Parameter '{parameterName}' is bound as {value.Kind}, but Flag was expected.");
        }

        if (value.Flag is null)
        {
            throw new UnresolvedParameterException(parameterName,
                $"Parameter '{parameterName}' is bound but has no Flag value.");
        }

        return value.Flag.Value;
    }

    /// <summary>
    /// A binding (already flattened, last write wins), else the parameter's default, else throw.
    /// </summary>
    private static MeasuredValue ResolveBindingOrDefault(
        string parameterName,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        if (bindings.TryGetValue(parameterName, out var bound))
            return bound;

        var declared = declaredParameters.IsDefault
            ? null
            : declaredParameters.FirstOrDefault(p => p.Name == parameterName);

        if (declared?.DefaultValue is { } defaultValue)
            return defaultValue;

        throw new UnresolvedParameterException(parameterName);
    }

    private static ResolvedTiming ResolveTiming(
        TaskTiming timing,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        return new ResolvedTiming(
            Kind: timing.Kind,
            WorkingTime: timing.WorkingTime is not null
                ? Resolve(timing.WorkingTime, bindings, declaredParameters)
                : null,
            PreparationTime: timing.PreparationTime is not null
                ? Resolve(timing.PreparationTime, bindings, declaredParameters)
                : null,
            MaxLaunches: timing.MaxLaunches is not null
                ? (int)Resolve(timing.MaxLaunches, bindings, declaredParameters)
                : null
        );
    }

    /// <summary>
    /// A task's <see cref="GroupConstraint"/> as a concrete minimum plus its hardness (absent means
    /// <see cref="Soarscore.Domain.PublishedClassDefinition.MinEnforcement.Shall"/>), also for a ParameterRef.
    /// </summary>
    public static ResolvedGroupConstraint ResolveGroup(
        GroupConstraint group,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        ArgumentNullException.ThrowIfNull(group);

        return new ResolvedGroupConstraint(
            MinPerGroup: Resolve(group.MinPerGroup, bindings, declaredParameters),
            MinValidResults: group.MinValidResults,
            MinEnforcement: group.MinEnforcement ?? MinEnforcement.Shall
        );
    }

    /// <summary>
    /// Replace every NumberOrParam.Ref in the ScoreTerm tree with its resolved literal.
    /// </summary>
    private static ImmutableArray<ScoreTerm> ResolveScoreTerms(
        ImmutableArray<ScoreTerm> terms,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        if (terms.IsDefaultOrEmpty)
            return [];

        var builder = ImmutableArray.CreateBuilder<ScoreTerm>(terms.Length);
        foreach (var term in terms)
            builder.Add(ResolveScoreTerm(term, bindings, declaredParameters));
        return builder.MoveToImmutable();
    }

    private static ScoreTerm ResolveScoreTerm(
        ScoreTerm term,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        return term switch
        {
            RateTerm t => t with
            {
                Cap = ResolveNumberOrParamNullable(t.Cap, bindings, declaredParameters),
            },

            LookupTerm t => t,  // no NumberOrParam slots

            PiecewiseTerm t => t with
            {
                Origin = ResolveNumberOrParamNullable(t.Origin, bindings, declaredParameters),
                Bands = [.. t.Bands.Select(b => b with
                {
                    From = ResolveNumberOrParamNullable(b.From, bindings, declaredParameters),
                    To = ResolveNumberOrParamNullable(b.To, bindings, declaredParameters),
                })],
            },

            ConstantTerm t => t,  // no NumberOrParam slots

            ConditionalTerm t => t with
            {
                Then = ResolveScoreTerm(t.Then, bindings, declaredParameters),
                Else = t.Else is not null ? ResolveScoreTerm(t.Else, bindings, declaredParameters) : null,
            },

            _ => throw new ArgumentException($"Unknown ScoreTerm subtype: {term.GetType().Name}", nameof(term)),
        };
    }

    /// <summary>
    /// If the value is a Ref, resolve it to a Literal. If Literal or null, pass through.
    /// </summary>
    private static NumberOrParam? ResolveNumberOrParamNullable(
        NumberOrParam? value,
        IReadOnlyDictionary<string, MeasuredValue> bindings,
        ImmutableArray<Parameter> declaredParameters)
    {
        if (value is null)
            return null;

        if (value is NumberOrParam.Literal)
            return value;

        if (value is NumberOrParam.Ref r)
            return (NumberOrParam)Resolve(r, bindings, declaredParameters);  // implicit conversion decimal → Literal

        return value;
    }
}
