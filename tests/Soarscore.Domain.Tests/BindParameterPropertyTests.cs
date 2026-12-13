// BindParameter, DrawPhase and ParameterResolver properties, driven directly at domain level.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class BindParameterPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 8, 9, 0, 0, TimeSpan.Zero);

    private static Competition CompetitionAdopting(ClassDefinition definition, int competitorCount)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Bind Parameter Test Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);

        foreach (var _ in Enumerable.Range(0, competitorCount))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
        }

        return competition;
    }

    /// <summary>F3J's first task with Group swapped to an unbound declared Param;
    /// BindParameter checks the declared list, so the parameter is added too.</summary>
    private static ClassDefinition WithParameterisedMinPerGroup(ClassDefinition definition, string parameterName)
    {
        var phase = definition.Phases[0];
        var task = phase.Tasks[0] with { Group = new GroupConstraint { MinPerGroup = NumberOrParam.Param(parameterName) } };
        var parameters = definition.Parameters.Any(p => p.Name == parameterName)
            ? definition.Parameters
            : definition.Parameters.Add(new Parameter { Name = parameterName, Kind = MeasuredKind.Number });
        return definition with { Phases = [phase with { Tasks = [task] }], Parameters = parameters };
    }

    /// <summary>Cuts the first phase to its first task, so catalogue or multi-task composition
    /// (unsupportedRoundComposition) cannot mask the parameter-resolution path.</summary>
    private static ClassDefinition IsolatedToFirstTask(ClassDefinition definition)
    {
        var phase = definition.Phases[0];
        var task = phase.Tasks[0];
        var isolatedPhase = phase with { Rounds = new RoundComposition(), Tasks = [task] };
        return definition with { Phases = [isolatedPhase] };
    }

    // ------------------------------------------------------------ property 1
    /// <summary>Draw fails parameterUnbound, binding succeeds, and the redraw places everyone
    /// once per round with no group below the bound minimum.</summary>
    private static void AssertBindingUnblocksTheDraw(
        ClassDefinition definition, string parameterName, int fieldSize, int rounds, decimal boundValue)
    {
        var competition = CompetitionAdopting(definition, fieldSize);

        var blocked = competition.DrawPhase(rounds, [], Now);
        blocked.IsFailure.Should().BeTrue();
        blocked.Code.Should().Be("drawPhase.parameterUnbound");

        var bound = competition.BindParameter(parameterName, MeasuredValue.Of(boundValue), "cd", Now);
        bound.IsSuccess.Should().BeTrue();
        competition = competition.Apply(bound.Value);

        var drawn = competition.DrawPhase(rounds, [], Now);
        drawn.IsSuccess.Should().BeTrue();
        drawn.Value.Rounds.Length.Should().Be(rounds);

        var minPerGroup = (int)boundValue;
        var groupCount = Math.Max(1, fieldSize / minPerGroup);
        var baseSize = fieldSize / groupCount;

        foreach (var round in drawn.Value.Rounds)
        {
            var taskRound = round.TaskRounds[0];
            var placed = taskRound.Groups.SelectMany(g => g.CompetitorRefs).ToArray();

            placed.Length.Should().Be(fieldSize);
            placed.Distinct().Count().Should().Be(fieldSize);
            taskRound.Groups.Length.Should().Be(groupCount);
            taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == baseSize || g.CompetitorRefs.Length == baseSize + 1);
            taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length >= minPerGroup);
        }
    }

    /// <summary>
    /// Property 1 — the unblocking property. This is the property that
    /// proves the thread did its job.
    /// </summary>
    [Fact]
    public void BindParameter_unblocks_DrawPhase_and_the_redrawn_groups_satisfy_the_size_invariants()
    {
        var definition = WithParameterisedMinPerGroup(SeedF3J.Definition, "minPerGroup");

        (from field in Gen.Int[4, 16]
         from minPerGroup in Gen.Int[2, Math.Max(2, field / 2)]
         from rounds in Gen.Int[1, 3]
         select (field, minPerGroup, rounds))
        .Sample(t => AssertBindingUnblocksTheDraw(definition, "minPerGroup", t.field, t.rounds, t.minPerGroup));
    }

    // ------------------------------------------------------------ property 2
    /// <summary>Last write wins, and earlier bindings stay in ParameterBindings.</summary>
    [Fact]
    public void BindParameter_last_write_wins_and_every_earlier_binding_survives_in_ParameterBindings()
    {
        var definition = WithParameterisedMinPerGroup(SeedF3J.Definition, "minPerGroup");

        (from field in Gen.Int[6, 16]
         from values in Gen.Int[2, Math.Max(2, field / 2)].Array[1, 6]
         from rounds in Gen.Int[1, 3]
         select (field, values, rounds))
        .Sample(t =>
        {
            var competition = CompetitionAdopting(definition, t.field);

            foreach (var value in t.values)
            {
                var bound = competition.BindParameter("minPerGroup", MeasuredValue.Of(value), "cd", Now);
                bound.IsSuccess.Should().BeTrue();
                competition = competition.Apply(bound.Value);
            }

            // Nothing overwritten or removed — every binding made is still there,
            // in the order it was made.
            competition.ParameterBindings.Length.Should().Be(t.values.Length);
            competition.ParameterBindings.Select(b => b.BoundValue.Number)
                .Should().Equal(t.values.Select(v => (decimal?)v));

            var finalValue = t.values[^1];

            var drawn = competition.DrawPhase(t.rounds, [], Now);
            drawn.IsSuccess.Should().BeTrue();

            var groupCount = Math.Max(1, t.field / finalValue);
            var baseSize = t.field / groupCount;

            foreach (var round in drawn.Value.Rounds)
            {
                var taskRound = round.TaskRounds[0];
                taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length == baseSize || g.CompetitorRefs.Length == baseSize + 1);
                taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length >= finalValue);
            }
        });
    }

    // ------------------------------------------------------------ property 3
    /// <summary>5.5.12.4: the fly-off group size equals the preliminary one; both phases
    /// reference one groupSize parameter, resolved directly through ParameterResolver.</summary>
    [Fact]
    public void F5L_binding_groupSize_once_resolves_both_phases_minPerGroup_slots_to_the_same_value()
    {
        var definition = SeedF5L.Definition;
        definition.Phases.Length.Should().Be(2);

        var preliminaryMinPerGroup = definition.Phases[0].Tasks[0].Group!.MinPerGroup;
        var flyoffMinPerGroup = definition.Phases[1].Tasks[0].Group!.MinPerGroup;

        preliminaryMinPerGroup.Should().BeOfType<NumberOrParam.Ref>().Subject.ParameterName.Should().Be("groupSize");
        flyoffMinPerGroup.Should().BeOfType<NumberOrParam.Ref>().Subject.ParameterName.Should().Be("groupSize");

        Gen.Int[2, 20].Sample(value =>
        {
            var bindings = new Dictionary<string, MeasuredValue> { ["groupSize"] = MeasuredValue.Of(value) };

            var preliminaryResolved = ParameterResolver.Resolve(preliminaryMinPerGroup, bindings, definition.Parameters);
            var flyoffResolved = ParameterResolver.Resolve(flyoffMinPerGroup, bindings, definition.Parameters);

            preliminaryResolved.Should().Be(value);
            flyoffResolved.Should().Be(value);
        });
    }

    // ------------------------------------------------------------ property 4
    /// <summary>Binding beats default, default beats nothing, for every seed Parameter
    /// with a DefaultValue, through ParameterResolver per Kind.</summary>
    [Fact]
    public void ParameterResolver_prefers_the_binding_over_the_default_and_the_default_over_nothing_for_every_defaulted_corpus_parameter()
    {
        var defaultedParameters = Corpus.All
            .SelectMany(c => c.Definition.Parameters)
            .Where(p => p.DefaultValue is not null)
            .ToImmutableArray();

        // Guard the premise, not the count.
        defaultedParameters.Should().NotBeEmpty();

        var emptyBindings = ImmutableDictionary<string, MeasuredValue>.Empty;

        foreach (var parameter in defaultedParameters)
        {
            var declared = ImmutableArray.Create(parameter);

            if (parameter.Kind == MeasuredKind.Number)
            {
                ParameterResolver.Resolve(NumberOrParam.Param(parameter.Name), emptyBindings, declared)
                    .Should().Be(parameter.DefaultValue!.Number!.Value);

                Gen.Int[-1000, 1000].Sample(
                    boundValue =>
                    {
                        var bindings = new Dictionary<string, MeasuredValue> { [parameter.Name] = MeasuredValue.Of(boundValue) };

                        ParameterResolver.Resolve(NumberOrParam.Param(parameter.Name), bindings, declared)
                            .Should().Be(boundValue);
                    },
                    iter: 20);
            }
            else
            {
                ParameterResolver.ResolveFlag(FlagOrParam.Param(parameter.Name), emptyBindings, declared)
                    .Should().Be(parameter.DefaultValue!.Flag!.Value);

                foreach (var boundFlag in new[] { true, false })
                {
                    var bindings = new Dictionary<string, MeasuredValue> { [parameter.Name] = MeasuredValue.Of(boundFlag) };

                    ParameterResolver.ResolveFlag(FlagOrParam.Param(parameter.Name), bindings, declared)
                        .Should().Be(boundFlag);
                }
            }
        }
    }

    // ------------------------------------------------------------ property 5
    /// <summary>Every seed class with a parameterised minPerGroup is discovered, and the set is
    /// asserted to be exactly F5K, F5L and NZ Class M ALES 200, so a new one fails loudly.</summary>
    [Fact]
    public void Every_seed_definition_with_a_parameterised_minPerGroup_is_unblocked_by_BindParameter()
    {
        var discovered = Corpus.All
            .Where(c => c.Definition.Phases.Any(phase => phase.Tasks.Any(task => task.Group?.MinPerGroup is NumberOrParam.Ref)))
            .ToImmutableArray();

        discovered.Select(c => c.FileName).Should().BeEquivalentTo("40-f5k", "60-f5l", "80-nz-m-ales200", "85d-nz-f5k-ndc", "85f-nz-q-f5k");

        foreach (var seedClass in discovered)
        {
            var isolated = IsolatedToFirstTask(seedClass.Definition);
            var parameterName = ((NumberOrParam.Ref)isolated.Phases[0].Tasks[0].Group!.MinPerGroup).ParameterName;

            (from field in Gen.Int[4, 16]
             from minPerGroup in Gen.Int[2, Math.Max(2, field / 2)]
             from rounds in Gen.Int[1, 3]
             select (field, minPerGroup, rounds))
            .Sample(
                t => AssertBindingUnblocksTheDraw(isolated, parameterName, t.field, t.rounds, t.minPerGroup),
                iter: 30);
        }
    }

    // ------------------------------------------------------------ property 6
    /// <summary>Round-scope order: the last binding scoped to the queried round, else the last
    /// unscoped one, else the parameter is absent from the result.</summary>
    [Fact]
    public void FlattenParameterBindings_resolves_a_round_scoped_binding_over_unscoped_over_absent()
    {
        const int queriedPhase = 0;
        const int queriedRound = 3;
        const int otherRound = 7;

        // 0 = unscoped, 1 = scoped to the queried round, 2 = scoped to some other round.
        var entryGen = from kind in Gen.Int[0, 2] from value in Gen.Int[1, 1000] select (kind, value);

        entryGen.Array[0, 10].Sample(entries =>
        {
            var bindings = entries
                .Select(e => new ParameterBinding
                {
                    ParameterName = "workingTime.A",
                    BoundValue = MeasuredValue.Of(e.value),
                    By = "cd",
                    At = Now,
                    PhaseOrdinal = e.kind == 0 ? null : queriedPhase,
                    RoundOrdinal = e.kind switch { 0 => null, 1 => queriedRound, _ => otherRound },
                })
                .ToImmutableArray();

            var flattened = ScoringService.FlattenParameterBindings(bindings, queriedPhase, queriedRound);

            var lastScopedIndex = -1;
            var lastUnscopedIndex = -1;
            foreach (var i in Enumerable.Range(0, entries.Length))
            {
                if (entries[i].kind == 1)
                    lastScopedIndex = i;
                if (entries[i].kind == 0)
                    lastUnscopedIndex = i;
            }

            if (lastScopedIndex >= 0)
            {
                flattened["workingTime.A"].Number.Should().Be(entries[lastScopedIndex].value);
            }
            else if (lastUnscopedIndex >= 0)
            {
                flattened["workingTime.A"].Number.Should().Be(entries[lastUnscopedIndex].value);
            }
            else
            {
                flattened.Should().NotContainKey("workingTime.A");
            }
        });
    }
}
