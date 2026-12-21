using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Discretionary penalties: an undeclared infraction sized by the CD under C.19.1, accepted
/// whatever the class (FAI or NZ), with any effect, reason, amount and task-round.</summary>
public class RecordDiscretionaryPenaltyDecideTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 9, 0, 0, TimeSpan.Zero);
    private static readonly TaskRoundCoordinate Round1 = new(0, 1, 1);
    private const string ValidReason = "unsporting conduct at the launch point";

    // Two FAI classes and one NZ class: nothing in the engine may depend on which is adopted.
    private static readonly ClassDefinition[] AdoptableClasses =
        [SeedF5K.Definition, SeedF3B.Definition, SeedNzHThermal2M.Definition];

    // Every defined effect, plus two codes outside the enum (a client sending an undefined effect).
    private static readonly PenaltyEffect[] EffectsIncludingUndefined =
        [.. Enum.GetValues<PenaltyEffect>(), (PenaltyEffect)99, (PenaltyEffect)(-1)];

    // Declared penalties that may carry Competition scope (PermittedScopes null or containing it).
    private static readonly string[] CompetitionScopedDeclaredInfractions =
        [.. SeedF5K.Definition.Penalties
            .Where(p => p.PermittedScopes is null || p.PermittedScopes.Value.Contains(PenaltyScope.Competition))
            .Select(p => p.InfractionType)];

    private static readonly ImmutableArray<PenaltyDefinition> EntryPathDefinitions =
    [
        new() { InfractionType = "motorRestartInFlight", Effects = [new(PenaltyEffect.ZeroFlight)] },
    ];

    private static AdoptedRules AdoptedRulesFor(ClassDefinition definition) =>
        new()
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };

    /// <summary>CompetitionCreated → CompetitorRegistered → PhaseDrawn, one competitor in one group.</summary>
    private static (Competition Competition, CompetitorId Competitor) SeedCompetition(ClassDefinition definition)
    {
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Club Champs 2026", "Auckland",
            new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", AdoptedRulesFor(definition), Now));

        var competitor = new Competitor
        {
            Id = CompetitorId.New(),
            PersonRef = PersonId.New(),
            CompetitorNumber = 1,
            RegisteredAt = Now,
        };
        competition = competition.Apply(new CompetitorRegistered(competitor, Now));

        var group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [competitor.Id] };
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "A", Groups = [group] };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        competition = competition.Apply(new PhaseDrawn(
            0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, [round], Now));

        return (competition, competitor.Id);
    }

    private static Entry SampleEntry() =>
        Entry.Create(new EntryOpened(
            EntryId.New(), CompetitionId.New(), 1, 1, 1,
            GroupId.New(), CompetitorId.New(), ReflightRole.Original, Now))
            .Apply(new FlightOpened(1, Now));

    private static decimal? PointsFor(PenaltyEffect effect) =>
        effect == PenaltyEffect.DeductPoints ? 100m : null;

    private static bool IsZeroing(PenaltyEffect effect) =>
        effect is PenaltyEffect.ZeroRound or PenaltyEffect.ZeroTask;

    // ================================================================= effect and amount

    [Fact]
    public void Discretionary_effect_is_one_of_the_defined_effects_and_never_ZeroFlight()
    {
        // The defined effects other than ZeroFlight are accepted. ZeroFlight and undefined
        // codes are refused.
        var effects = Gen.OneOf(EffectsIncludingUndefined);

        effects.Sample(effect =>
        {
            var (competition, competitor) = SeedCompetition(SeedF5K.Definition);
            var taskRound = IsZeroing(effect) || effect == PenaltyEffect.ZeroFlight ? Round1 : null;
            var spec = new PenaltyEffectSpec(effect, PointsFor(effect));

            var result = competition.RecordDiscretionaryPenalty(competitor, taskRound, spec, ValidReason, null);

            if (effect is PenaltyEffect.DeductPoints or PenaltyEffect.Disqualify or PenaltyEffect.ZeroRound or PenaltyEffect.ZeroTask)
            {
                result.IsSuccess.Should().BeTrue($"{effect} is a defined discretionary effect");
            }
            else if (effect == PenaltyEffect.ZeroFlight)
            {
                result.Code.Should().Be("recordDiscretionaryPenalty.zeroFlightRefused");
            }
            else
            {
                result.Code.Should().Be("recordDiscretionaryPenalty.effectNotDefined");
            }
        });
    }

    [Fact]
    public void Discretionary_DeductPoints_needs_a_positive_amount_and_the_other_effects_refuse_one()
    {
        // C.19.1 sizes a conduct penalty; an amount means something only for DeductPoints.
        // Amounts cover absent, zero, negative and positive values.
        var effects = Gen.OneOf(PenaltyEffect.DeductPoints, PenaltyEffect.Disqualify, PenaltyEffect.ZeroRound, PenaltyEffect.ZeroTask);
        var amounts = Gen.OneOf<decimal?>(null, -50m, 0m, 1m, 250m);

        var gen = from effect in effects
                  from amount in amounts
                  select (effect, amount);

        gen.Sample(t =>
        {
            var (effect, amount) = t;
            var (competition, competitor) = SeedCompetition(SeedF5K.Definition);

            var result = competition.RecordDiscretionaryPenalty(
                competitor, Round1, new PenaltyEffectSpec(effect, amount), ValidReason, null);

            if (effect == PenaltyEffect.DeductPoints && amount is null)
            {
                result.Code.Should().Be("recordDiscretionaryPenalty.amountRequired");
            }
            else if (effect == PenaltyEffect.DeductPoints && amount <= 0m)
            {
                result.Code.Should().Be("recordDiscretionaryPenalty.amountNotPositive");
            }
            else if (effect != PenaltyEffect.DeductPoints && amount is not null)
            {
                result.Code.Should().Be("recordDiscretionaryPenalty.amountForbidden");
            }
            else
            {
                result.IsSuccess.Should().BeTrue();
            }
        });
    }

    [Fact]
    public void Discretionary_zeroing_effects_need_a_task_round_and_the_other_effects_do_not()
    {
        // Every zeroing clause names its round (F3K.1.2, F3K.4.1, F3B.2.2 p), so a zero
        // with no task-round is incomplete data. A deduction or a disqualification is competition scoped.
        var effects = Gen.OneOf(PenaltyEffect.ZeroRound, PenaltyEffect.ZeroTask, PenaltyEffect.DeductPoints, PenaltyEffect.Disqualify);
        var taskRounds = Gen.OneOf(null, Round1);

        var gen = from effect in effects
                  from taskRound in taskRounds
                  select (effect, taskRound);

        gen.Sample(t =>
        {
            var (effect, taskRound) = t;
            var (competition, competitor) = SeedCompetition(SeedF3B.Definition);

            var result = competition.RecordDiscretionaryPenalty(
                competitor, taskRound, new PenaltyEffectSpec(effect, PointsFor(effect)), ValidReason, null);

            if (IsZeroing(effect) && taskRound is null)
            {
                result.Code.Should().Be("recordDiscretionaryPenalty.zeroEffectRequiresTaskRound");
            }
            else
            {
                result.IsSuccess.Should().BeTrue($"{effect} with task-round {taskRound?.ToString() ?? "none"} is valid");
            }
        });
    }

    // ==================================================================== reason and payload

    [Fact]
    public void Discretionary_reason_is_required_and_a_blank_reason_is_refused()
    {
        // The recorder's own words are the only record of why the CD imposed the penalty.
        // Null, empty and whitespace-only reasons all count as no reason.
        var reasons = Gen.OneOf(null, "", " ", "\t", "\n  ", ValidReason, "ignored the safety marshal");

        reasons.Sample(reason =>
        {
            var (competition, competitor) = SeedCompetition(SeedF5K.Definition);

            var result = competition.RecordDiscretionaryPenalty(
                competitor, null, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m), reason!, null);

            if (string.IsNullOrWhiteSpace(reason))
            {
                result.Code.Should().Be("recordDiscretionaryPenalty.reasonRequired");
            }
            else
            {
                result.IsSuccess.Should().BeTrue();
                result.Value.Penalty.Reason.Should().Be(reason);
            }
        });
    }

    [Fact]
    public void Recorded_discretionary_penalty_derives_its_scope_and_carries_its_payload()
    {
        // Scope is derived from the task-round (none means Competition); no infraction type;
        // effect, reason and recorder are carried as given, By optional.
        var definitions = Gen.OneOf(AdoptableClasses);
        var effects = Gen.OneOf(PenaltyEffect.DeductPoints, PenaltyEffect.Disqualify, PenaltyEffect.ZeroRound, PenaltyEffect.ZeroTask);
        var bys = Gen.OneOf(null, "the contest director");

        var gen = from definition in definitions
                  from effect in effects
                  from taskRound in Gen.OneOf(null, Round1)
                  from byValue in bys
                  select (definition, effect, taskRound, byValue);

        gen.Sample(t =>
        {
            var (definition, effect, offeredTaskRound, byValue) = t;
            var (competition, competitor) = SeedCompetition(definition);
            var taskRound = IsZeroing(effect) ? Round1 : offeredTaskRound;
            var spec = new PenaltyEffectSpec(effect, PointsFor(effect));

            var result = competition.RecordDiscretionaryPenalty(competitor, taskRound, spec, ValidReason, byValue);

            result.IsSuccess.Should().BeTrue();
            var penalty = result.Value.Penalty;
            penalty.Scope.Should().Be(taskRound is null ? PenaltyScope.Competition : PenaltyScope.TaskRound);
            penalty.InfractionType.Should().BeNull();
            penalty.Discretionary.Should().Be(spec);
            penalty.Reason.Should().Be(ValidReason);
            penalty.CompetitorRef.Should().Be(competitor);
            penalty.TaskRound.Should().Be(taskRound);
            penalty.FlightSequence.Should().BeNull();
            penalty.By.Should().Be(byValue);
        });
    }

    // ===================================================================== declared paths

    [Fact]
    public void Declared_competition_path_refuses_a_discretionary_cost_or_a_reason()
    {
        // Declared penalties keep their shape: a discretionary cost or a reason is refused on
        // the declared path. A declared penalty with neither still records.
        var infractions = Gen.OneOf(CompetitionScopedDeclaredInfractions);
        var variants = Gen.OneOf("discretionary", "reason", "declared");

        var gen = from infraction in infractions
                  from variant in variants
                  select (infraction, variant);

        gen.Sample(t =>
        {
            var (infraction, variant) = t;
            var (competition, competitor) = SeedCompetition(SeedF5K.Definition);
            var penalty = new Penalty
            {
                InfractionType = infraction,
                Scope = PenaltyScope.Competition,
                CompetitorRef = competitor,
                TaskRound = Round1,
                Discretionary = variant == "discretionary" ? new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m) : null,
                Reason = variant == "reason" ? ValidReason : null,
            };

            var result = competition.RecordPenalty(penalty);

            switch (variant)
            {
                case "discretionary":
                    result.Code.Should().Be("recordPenalty.discretionaryNotAllowed");
                    break;
                case "reason":
                    result.Code.Should().Be("recordPenalty.reasonNotAllowed");
                    break;
                default:
                    result.IsSuccess.Should().BeTrue("a declared penalty without a cost or reason records as before");
                    break;
            }
        });
    }

    [Fact]
    public void Entry_path_refuses_a_discretionary_penalty_at_flight_and_entry_scope()
    {
        // A discretionary penalty is refused at flight and entry scope. A reason on a
        // declared penalty is refused on the entry path too.
        var scopes = Gen.OneOf(PenaltyScope.Flight, PenaltyScope.Entry);
        var variants = Gen.OneOf("discretionary", "reason");

        var gen = from scope in scopes
                  from variant in variants
                  select (scope, variant);

        gen.Sample(t =>
        {
            var (scope, variant) = t;
            var entry = SampleEntry();
            var flightSequence = scope == PenaltyScope.Flight ? 1 : (int?)null;
            var penalty = variant == "discretionary"
                ? new Penalty
                {
                    Scope = scope,
                    FlightSequence = flightSequence,
                    Discretionary = new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m),
                    Reason = ValidReason,
                }
                : new Penalty
                {
                    InfractionType = "motorRestartInFlight",
                    Scope = scope,
                    FlightSequence = flightSequence,
                    Reason = ValidReason,
                };

            var result = entry.RecordPenalty(penalty, EntryPathDefinitions);

            result.Code.Should().Be(variant == "discretionary"
                ? "recordPenalty.discretionaryScopeNotAllowed"
                : "recordPenalty.reasonNotAllowed");
        });
    }

    // ============================================================================= codes

    [Fact]
    public void Discretionary_penalty_against_an_unknown_competitor_keeps_the_existing_code()
    {
        var (competition, _) = SeedCompetition(SeedF5K.Definition);

        var result = competition.RecordDiscretionaryPenalty(
            CompetitorId.New(), null, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m), ValidReason, null);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("competition.competitor.notFound");
    }

    [Fact]
    public void Discretionary_penalty_naming_a_task_round_that_was_never_drawn_is_refused_under_its_own_command()
    {
        var (competition, competitor) = SeedCompetition(SeedF5K.Definition);

        var result = competition.RecordDiscretionaryPenalty(
            competitor, new TaskRoundCoordinate(0, 9, 1), new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m), ValidReason, null);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordDiscretionaryPenalty.taskRoundNotFound");
    }

    [Fact]
    public void Discretionary_penalty_with_a_blank_recorder_is_refused_but_an_absent_one_is_accepted()
    {
        var (competition, competitor) = SeedCompetition(SeedF5K.Definition);
        var effect = new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m);

        var blank = competition.RecordDiscretionaryPenalty(competitor, null, effect, ValidReason, "  ");
        var absent = competition.RecordDiscretionaryPenalty(competitor, null, effect, ValidReason, null);

        blank.IsFailure.Should().BeTrue();
        blank.Code.Should().Be("recordDiscretionaryPenalty.byBlank");
        absent.IsSuccess.Should().BeTrue();
    }
}
