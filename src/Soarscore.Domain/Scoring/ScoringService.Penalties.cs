// Routing of the penalties recorded on the Competition aggregate into scoring.

using System.Collections.Immutable;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

public static partial class ScoringService
{
    /// <summary>
    /// The declared TaskRound- and Competition-scoped records whose definition carries a
    /// zeroing effect and which name <paramref name="coordinate"/>, grouped per competitor
    /// for that task-round's raw stage. Fails on a zeroing record that names no task-round,
    /// rather than zero nothing.
    /// </summary>
    public static Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>> GetTaskRoundZeroPenalties(
        ImmutableArray<Penalty> competitionPenalties,
        ClassDefinition classDef,
        TaskRoundCoordinate coordinate)
    {
        ArgumentNullException.ThrowIfNull(classDef);

        bool CarriesZeroEffect(Penalty penalty) =>
            DeclaredDefinition(classDef, penalty) is { } def
            && def.Effects.Any(e => e.Effect is PenaltyEffect.ZeroFlight
                                             or PenaltyEffect.ZeroRound
                                             or PenaltyEffect.ZeroTask);

        var zeroing = competitionPenalties.Where(p => IsAggregateScoped(p) && CarriesZeroEffect(p)).ToList();

        if (zeroing.FirstOrDefault(p => p.TaskRound is null) is { } unanchored)
        {
            return Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>>.Failure(
                "score.zeroEffectUnanchored",
                $"Penalty '{unanchored.InfractionType}' against competitor "
                + $"{unanchored.CompetitorRef!.Value} (scope {unanchored.Scope}) carries a zeroing effect but names no "
                + "task-round — a zeroing rule always names the round it zeroes, so the record "
                + "cannot be anchored and scoring refuses rather than zero nothing.");
        }

        var map = zeroing
            .Where(p => p.TaskRound == coordinate && p.CompetitorRef is not null)
            .GroupBy(p => p.CompetitorRef!.Value.ToString())
            .ToImmutableDictionary(g => g.Key, g => CountByInfraction(g));

        return Result<ImmutableDictionary<string, ImmutableArray<RecordedPenalty>>>.Success(map);
    }

    // A points deduction is charged per attempt, so a record that names no task-round cannot be charged.
    private static Defect? FindUnanchoredDeduction(
        ImmutableArray<Penalty> competitionPenalties, ClassDefinition classDef) =>
        competitionPenalties.FirstOrDefault(p =>
            IsAggregateScoped(p)
            && p.TaskRound is null
            && DeclaredDefinition(classDef, p) is { } def
            && def.Effects.Any(e => e.Effect == PenaltyEffect.DeductPoints)) is { } unanchored
            ? new Defect("score.deductionUnanchored", "$.penalties",
                $"Penalty '{unanchored.InfractionType}' against competitor "
                + $"{unanchored.CompetitorRef!.Value} (scope {unanchored.Scope}) deducts points but names no "
                + "task-round, so its attempt is unknown and scoring refuses rather than guess it.")
            : null;

    /// <summary>
    /// One competitor's declared aggregate-stage penalties. Accrual, the cap and exclusion
    /// groups resolve separately for each attempt (a task-round plus a flight number, an
    /// absent number being its own attempt); the deductions add.
    /// </summary>
    private static PenaltyApplication ApplyDeclaredAggregatePenalties(
        decimal score, ImmutableArray<Penalty> competitionPenalties, string competitorRef,
        ImmutableArray<PenaltyDefinition> definitions)
    {
        var attempts = competitionPenalties
            .Where(p => p.Discretionary is null && IsAggregateScoped(p) && IsAgainst(p, competitorRef))
            .GroupBy(p => (p.TaskRound, p.FlightSequence))
            .Select(attempt => PenaltyEngine.ApplyAggregatePenalties(score, CountByInfraction(attempt), definitions))
            .ToList();

        return new PenaltyApplication(
            attempts.Sum(a => a.Deduction), attempts.Exists(a => a.Disqualified));
    }

    /// <summary>
    /// The competitors a discretionary ZeroRound or ZeroTask zeroes in one
    /// task-round. Like a declared Zero*, it acts there only, before normalisation.
    /// </summary>
    public static ImmutableHashSet<string> GetDiscretionaryTaskRoundZeros(
        ImmutableArray<Penalty> competitionPenalties,
        TaskRoundCoordinate coordinate) =>
        [.. competitionPenalties
            .Where(p => p.Discretionary is { Effect: PenaltyEffect.ZeroRound or PenaltyEffect.ZeroTask }
                        && p.TaskRound == coordinate)
            .Select(p => p.CompetitorRef)
            .OfType<CompetitorId>()
            .Select(c => c.ToString())];

    /// <summary>
    /// The competitor's discretionary points deduction and disqualification at the
    /// final aggregate: taken from the normalised total after the drop, on every
    /// task (C.19.1; general rule §6). The class floor, where it has one, applies
    /// afterwards. Each record counts once: nothing is grouped or excluded.
    /// </summary>
    private static (decimal Deduction, bool Disqualified) GetDiscretionaryAggregate(
        ImmutableArray<Penalty> competitionPenalties, string competitorRef)
    {
        var effects = competitionPenalties
            .Where(p => IsAggregateScoped(p) && IsAgainst(p, competitorRef))
            .Select(p => p.Discretionary)
            .OfType<PenaltyEffectSpec>()
            .ToList();

        var deduction = effects
            .Where(e => e.Effect == PenaltyEffect.DeductPoints)
            .Sum(e => e.Points ?? 0m);
        return (deduction, effects.Exists(e => e.Effect == PenaltyEffect.Disqualify));
    }

    private static bool IsAggregateScoped(Penalty penalty) =>
        penalty.Scope is PenaltyScope.TaskRound or PenaltyScope.Competition;

    // An aggregate penalty hits its named subject only, never the whole field.
    private static bool IsAgainst(Penalty penalty, string competitorRef) =>
        penalty.CompetitorRef is { } subject && subject.ToString() == competitorRef;

    // First match wins, as in the penalty engine; a discretionary record has no definition.
    private static PenaltyDefinition? DeclaredDefinition(ClassDefinition classDef, Penalty penalty) =>
        classDef.Penalties.FirstOrDefault(d => d.InfractionType == penalty.InfractionType);

    // One record is one occurrence. Callers group by what they charge, so no flight number is carried.
    private static ImmutableArray<RecordedPenalty> CountByInfraction(IEnumerable<Penalty> penalties) =>
        [.. penalties
            .GroupBy(DeclaredInfraction)
            .Select(g => new RecordedPenalty(g.Key, null, g.Count()))];

    // A declared penalty always names its class infraction. Competition and Entry
    // refuse a declared penalty without one, so only discretionary records lack it.
    private static string DeclaredInfraction(Penalty penalty) =>
        penalty.InfractionType ?? throw new InvalidOperationException("A declared penalty names its infraction type.");
}
