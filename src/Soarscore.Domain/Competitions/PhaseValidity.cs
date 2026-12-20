using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Competitions;

/// <summary>What a competition's flown rounds say about its class minima. The first miss is the
/// one a refusal reports; RoundsFlown counts rounds flown to a result across all phases.</summary>
internal sealed record PhaseValidity(
    ImmutableArray<UnmetMinimum> Unmet,
    string? FirstMissCode,
    string? FirstMissMessage,
    int RoundsFlown)
{
    // Refuses a miss unless a reason overrides it and a round was flown; a reason with no miss is refused.
    public static Result<ImmutableArray<UnmetMinimum>> Decide(Competition competition, string? belowMinimumReason)
    {
        var validity = Evaluate(competition);
        if (validity.IsFailure)
        {
            return Result<ImmutableArray<UnmetMinimum>>.Failure(validity.Code!, validity.Message!);
        }

        var (unmet, firstMissCode, firstMissMessage, roundsFlown) = validity.Value;
        var overridden = !string.IsNullOrWhiteSpace(belowMinimumReason);

        // The override needs a round flown to a result: nothing flown is not a contest result.
        if (firstMissCode is not null && (!overridden || roundsFlown == 0))
        {
            return Result<ImmutableArray<UnmetMinimum>>.Failure(firstMissCode, firstMissMessage!);
        }

        return overridden && unmet.IsEmpty
            ? Result<ImmutableArray<UnmetMinimum>>.Failure(
                "finalise.reasonNotNeeded", "Every class minimum was met, so no below-minimum reason applies.")
            : Result<ImmutableArray<UnmetMinimum>>.Success(unmet);
    }

    // Every drawn phase needs its class's MinRounds fully flown and, if set, MinTasks distinct tasks.
    private static Result<PhaseValidity> Evaluate(Competition competition)
    {
        // No round context: MinRounds is a phase-level datum, exactly as DrawPhase
        // resolves MinPerGroup with no round context.
        var bindings = ScoringService.FlattenParameterBindings(competition.ParameterBindings);
        var parameters = competition.AdoptedRules.Definition.Parameters;
        var unmet = ImmutableArray.CreateBuilder<UnmetMinimum>();
        string? firstCode = null;
        string? firstMessage = null;
        var roundsFlown = 0;

        foreach (var (phaseOrdinal, phase) in competition.Phases.Index())
        {
            // Phases are held in draw order, so the position selects the class's phase definition.
            var validity = competition.AdoptedRules.Definition.Phases[phaseOrdinal].Validity;

            decimal minRounds;
            try
            {
                minRounds = ParameterResolver.Resolve(validity.MinRounds, bindings, parameters);
            }
            catch (UnresolvedParameterException ex)
            {
                return Result<PhaseValidity>.Failure(
                    "finalise.parameterUnbound",
                    string.Create(CultureInfo.InvariantCulture, $"Phase {phase.Ordinal}: {ex.Message}"));
            }

            // IsFullyFlown, not IsCompleteOrAnnulled: an annulled round produced no result.
            var flownRounds = phase.Rounds.Where(r => r.IsFullyFlown).ToImmutableArray();
            roundsFlown += flownRounds.Length;

            if (flownRounds.Length < minRounds)
            {
                unmet.Add(new UnmetMinimum { PhaseOrdinal = phaseOrdinal, Minimum = ValidityMinimum.MinRounds, Required = minRounds, Achieved = flownRounds.Length });
                firstCode ??= "finalise.notEnoughRounds";
                firstMessage ??= string.Create(CultureInfo.InvariantCulture, $"Phase {phase.Ordinal}: {flownRounds.Length} round(s) flown to a result, but the class requires {minRounds}.");
            }

            if (validity.MinTasks is { } minTasks)
            {
                var distinctTasks = flownRounds
                    .SelectMany(r => r.TaskRounds)
                    .Select(tr => tr.TaskRef)
                    .Distinct()
                    .Count();

                if (distinctTasks < minTasks)
                {
                    unmet.Add(new UnmetMinimum { PhaseOrdinal = phaseOrdinal, Minimum = ValidityMinimum.MinTasks, Required = minTasks, Achieved = distinctTasks });
                    firstCode ??= "finalise.notEnoughTasks";
                    firstMessage ??= string.Create(CultureInfo.InvariantCulture, $"Phase {phase.Ordinal}: {distinctTasks} distinct task(s) flown to a result, but the class requires {minTasks}.");
                }
            }
        }

        return Result<PhaseValidity>.Success(new PhaseValidity(unmet.ToImmutable(), firstCode, firstMessage, roundsFlown));
    }

    // A minimum that cannot be resolved yet is not a draw-time problem: finalising reports it.
    public static ImmutableArray<Advisory> AdviseRoundsBelowMinimum(
        Competition competition,
        PhaseDefinition phaseDefinition,
        int rounds,
        string codePrefix)
    {
        decimal minRounds;
        try
        {
            minRounds = ParameterResolver.Resolve(
                phaseDefinition.Validity.MinRounds,
                ScoringService.FlattenParameterBindings(competition.ParameterBindings),
                competition.AdoptedRules.Definition.Parameters);
        }
        catch (UnresolvedParameterException)
        {
            return [];
        }

        return rounds < minRounds
            ?
            [
                new Advisory(
                    $"{codePrefix}.roundsBelowClassMinimum",
                    string.Create(CultureInfo.InvariantCulture, $"{rounds} round(s) is below the class minimum of {minRounds}; the competition can still be finalised with a recorded reason.")),
            ]
            : [];
    }
}
