// Property tests — kanban/in-progress/ss_multi-task-round-draws.md WI-4.
// CsCheck, in CatalogueDrawPropertyTests's style: drives PhaseDraw.BuildGroups
// and Competition.DrawPhase directly, domain level — no FakeEventStore, no
// command handler. Multi-task classes are discovered from Corpus.All, never
// named here.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class MultiTaskDrawPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 8, 9, 0, 0, TimeSpan.Zero);

    private static ImmutableArray<CompetitorId> Field(int size) =>
        Enumerable.Range(0, size).Select(_ => CompetitorId.New()).ToImmutableArray();

    /// <summary>
    /// Adopts <paramref name="definition"/> over exactly <paramref name="field"/>
    /// (ids pre-minted so two draws can share one field identity) and binds every
    /// declared parameter with no default, so the draw never hits parameterUnbound
    /// regardless of which parameters a class's first phase resolves.
    /// </summary>
    private static Competition Drawable(ClassDefinition definition, ImmutableArray<CompetitorId> field)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Multi-task Draw Property Test", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);

        foreach (var id in field)
        {
            var registered = competition.RegisterCompetitor(id, PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
        }

        foreach (var parameter in definition.Parameters.Where(p => p.DefaultValue is null))
        {
            var value = parameter.AllowedValues.Length > 0
                ? parameter.AllowedValues[0]
                : parameter.Kind == MeasuredKind.Number ? MeasuredValue.Of(5m) : MeasuredValue.Of(false);

            var bound = competition.BindParameter(parameter.Name, value, "cd", Now);
            bound.IsSuccess.Should().BeTrue($"{definition.Version}/{parameter.Name}: {bound.Code}");
            competition = competition.Apply(bound.Value);
        }

        return competition;
    }

    private static ImmutableArray<ClassDefinition> MultiTaskClasses() =>
        Corpus.All
            .Select(c => c.Definition)
            .Where(d => d.Phases[0].Rounds.TasksPerRound > 1)
            .ToImmutableArray();

    private static int MinPerGroupOf(TaskDefinition task, int fieldSize)
    {
        if (task.Group is null)
        {
            return fieldSize;
        }

        return task.Group.MinPerGroup is NumberOrParam.Literal literal
            ? (int)literal.Value
            : throw new InvalidOperationException($"Task '{task.Code}' declares a parameter-bound minimum; this property reads literals only.");
    }

    private static readonly Gen<(int Field, int Rounds)> DrawShape =
        from field in Gen.Int[16, 20]
        from rounds in Gen.Int[1, 3]
        select (field, rounds);

    // ------------------------------------------- property 1: task order round-trips

    [Fact]
    public void Every_drawn_multi_task_round_carries_the_definition_task_codes_in_order_with_ordinals_1_to_n()
    {
        var classes = MultiTaskClasses();
        classes.Should().NotBeEmpty("the corpus must carry at least one multi-task class for this property to mean anything");

        foreach (var definition in classes)
        {
            var codes = definition.Phases[0].Tasks.Select(t => t.Code).ToArray();

            DrawShape.Sample(t =>
            {
                var drawn = Drawable(definition, Field(t.Field)).DrawPhase(t.Rounds, [], Now);

                drawn.IsSuccess.Should().BeTrue($"{definition.Version}: {drawn.Code}");
                drawn.Value.Rounds.Select(r => r.Ordinal).Should().Equal(Enumerable.Range(1, t.Rounds));

                foreach (var round in drawn.Value.Rounds)
                {
                    round.TaskRounds.Select(tr => tr.Ordinal).Should().Equal(Enumerable.Range(1, codes.Length));
                    round.TaskRounds.Select(tr => tr.TaskRef).Should().Equal(codes);
                }
            }, iter: 30);
        }
    }

    // ------------------------------------------- property 2: partition per task-round

    [Fact]
    public void Every_task_round_places_each_competitor_exactly_once_into_groups_sized_by_its_own_task_minimum()
    {
        var classes = MultiTaskClasses();
        classes.Should().NotBeEmpty();

        foreach (var definition in classes)
        {
            var tasks = definition.Phases[0].Tasks;

            DrawShape.Sample(t =>
            {
                var field = Field(t.Field);
                var drawn = Drawable(definition, field).DrawPhase(t.Rounds, [], Now);

                drawn.IsSuccess.Should().BeTrue($"{definition.Version}: {drawn.Code}");

                foreach (var round in drawn.Value.Rounds)
                {
                    for (var taskIndex = 0; taskIndex < tasks.Length; taskIndex++)
                    {
                        var taskRound = round.TaskRounds[taskIndex];
                        var minPerGroup = MinPerGroupOf(tasks[taskIndex], t.Field);
                        var groupCount = Math.Max(1, t.Field / minPerGroup);

                        taskRound.Groups.Length.Should().Be(groupCount);
                        taskRound.Groups.Should().OnlyContain(g => g.CompetitorRefs.Length >= minPerGroup);

                        var placed = taskRound.Groups.SelectMany(g => g.CompetitorRefs).ToArray();
                        placed.Length.Should().Be(t.Field);
                        placed.Distinct().Count().Should().Be(t.Field);
                        placed.Should().BeEquivalentTo(field);
                    }
                }
            }, iter: 30);
        }
    }

    // ------------------------------------------- property 3: pairing fairness not degraded by task shape

    // Uniform-size flattened task-round lists: rounds × tasks groupings, every
    // entry the same minPerGroup, so this tests the cross-task-round pairing
    // history in isolation from per-task size variation (which the two-input
    // overload's own property covers). Field ≤ 8 and ≤ 6 groupings keep the
    // brute-force minimiser tractable — see PhaseDrawPropertyTests's note.
    private static readonly Gen<(int Field, int MinPerGroup, int Groupings)> FlattenedFairnessInput =
        from field in Gen.Int[4, 8]
        from minPerGroup in Gen.Int[2, Math.Max(2, field / 2)]
        from tasksPerRound in Gen.Int[2, 3]
        from rounds in Gen.Int[1, 6 / tasksPerRound]
        select (field, minPerGroup, rounds * tasksPerRound);

    [Fact]
    public void Flattened_task_rounds_maximum_pairwise_co_occurrence_matches_the_brute_force_minimum()
    {
        FlattenedFairnessInput.Sample(
            t =>
            {
                var field = Field(t.Field);
                var minPerGroupByTaskRound = Enumerable.Repeat(t.MinPerGroup, t.Groupings).ToImmutableArray();

                var actualTaskRounds = PhaseDraw.BuildGroups(field, minPerGroupByTaskRound);
                var actualMax = MaxPairwise(actualTaskRounds);

                // The oracle seeds its bound with actualMax, so it can only return
                // something lower if the builder is genuinely suboptimal.
                var trueMinimum = TrueMinimumMaxPairwise(field, minPerGroupByTaskRound, actualMax);

                actualMax.Should().Be(trueMinimum);
            },
            iter: 30);
    }

    // ------------------------------------------- property 4: determinism

    [Fact]
    public void DrawPhase_is_deterministic_for_the_same_field_and_bindings_across_task_rounds()
    {
        var classes = MultiTaskClasses();
        classes.Should().NotBeEmpty();

        foreach (var definition in classes)
        {
            DrawShape.Sample(t =>
            {
                // Same field ids fed to two independent draws — the Competition
                // mints nothing that feeds grouping, so identity is fixed here.
                var field = Field(t.Field);

                var first = Drawable(definition, field).DrawPhase(t.Rounds, [], Now);
                var second = Drawable(definition, field).DrawPhase(t.Rounds, [], Now);

                first.IsSuccess.Should().BeTrue(first.Code);
                second.IsSuccess.Should().BeTrue(second.Code);

                // GroupId is minted per draw and excluded from the comparison.
                Shape(first.Value).Should().Equal(Shape(second.Value));
            }, iter: 30);
        }
    }

    private static string[] Shape(PhaseDrawn drawn) =>
        drawn.Rounds
            .SelectMany(r => r.TaskRounds.Select(tr =>
                $"{r.Ordinal}.{tr.Ordinal}:{tr.TaskRef}:" +
                string.Join(";", tr.Groups.Select(g => string.Join(",", g.CompetitorRefs.Select(c => c.Value))))))
            .ToArray();

    // ------------------------------------------- property 5: corpus-generic

    [Fact]
    public void Every_corpus_class_with_tasks_per_round_above_one_draws_with_an_empty_selection()
    {
        var classes = Corpus.All
            .Where(c => c.Definition.Phases[0].Rounds.TasksPerRound > 1)
            .ToImmutableArray();

        // A sanity floor, not a name list: today the corpus has F3B alone in this
        // shape. A future multi-task class is picked up without editing this test.
        classes.Should().NotBeEmpty();

        foreach (var (fileName, definition) in classes)
        {
            var codes = definition.Phases[0].Tasks.Select(t => t.Code).ToArray();
            const int fieldSize = 20; // NFR-3's field ceiling.

            var drawn = Drawable(definition, Field(fieldSize)).DrawPhase(2, [], Now);

            drawn.IsSuccess.Should().BeTrue($"{fileName}: {drawn.Code}");
            drawn.Value.Rounds.Should().OnlyContain(r => r.TaskRounds.Select(tr => tr.TaskRef).SequenceEqual(codes));
        }
    }

    // ------------------------------------------- oracle helpers (property 3)
    // Copied from CatalogueDrawPropertyTests's per-entry-size oracle; the
    // catalogue file keeps its private copy, this file its own.

    private static int MaxPairwise(ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>> taskRounds)
    {
        var pairCount = new Dictionary<(CompetitorId, CompetitorId), int>();
        var max = 0;
        foreach (var groups in taskRounds)
        {
            foreach (var group in groups)
            {
                for (var i = 0; i < group.Length; i++)
                {
                    for (var j = i + 1; j < group.Length; j++)
                    {
                        var key = PairKey(group[i], group[j]);
                        var count = pairCount.GetValueOrDefault(key) + 1;
                        pairCount[key] = count;
                        if (count > max)
                        {
                            max = count;
                        }
                    }
                }
            }
        }

        return max;
    }

    /// <summary>
    /// Exhaustive search over every valid partition per task-round entry, each
    /// entry using PhaseDraw's own group-count/size formula, returning the true
    /// minimum achievable maximum pairwise count. Branch-and-bound seeded with
    /// <paramref name="incumbent"/>.
    /// </summary>
    private static int TrueMinimumMaxPairwise(
        ImmutableArray<CompetitorId> field, ImmutableArray<int> minPerGroupByTaskRound, int incumbent)
    {
        var fieldIndex = field
            .Select((c, i) => (c, i))
            .ToDictionary(x => x.c, x => x.i);

        var partitionsByTaskRound = minPerGroupByTaskRound
            .Select(minPerGroup =>
            {
                var groupCount = Math.Max(1, field.Length / minPerGroup);
                var sizes = GroupSizes(field.Length, groupCount);
                return AllPartitions(field, sizes, fieldIndex, -1).ToImmutableArray();
            })
            .ToImmutableArray();

        var pairCount = new Dictionary<(CompetitorId, CompetitorId), int>();

        return Search(partitionsByTaskRound, 0, pairCount, 0, incumbent);
    }

    private static int Search(
        ImmutableArray<ImmutableArray<ImmutableArray<ImmutableArray<CompetitorId>>>> partitionsByTaskRound,
        int entryIndex,
        Dictionary<(CompetitorId, CompetitorId), int> pairCount,
        int currentMax,
        int best)
    {
        if (entryIndex == partitionsByTaskRound.Length)
        {
            return Math.Min(best, currentMax);
        }

        foreach (var partition in partitionsByTaskRound[entryIndex])
        {
            var entryMax = currentMax;
            var deltas = new List<((CompetitorId, CompetitorId) Key, int OldValue)>();

            foreach (var group in partition)
            {
                for (var i = 0; i < group.Length; i++)
                {
                    for (var j = i + 1; j < group.Length; j++)
                    {
                        var key = PairKey(group[i], group[j]);
                        var oldValue = pairCount.GetValueOrDefault(key);
                        deltas.Add((key, oldValue));
                        pairCount[key] = oldValue + 1;
                        if (oldValue + 1 > entryMax)
                        {
                            entryMax = oldValue + 1;
                        }
                    }
                }
            }

            // Pairwise counts only ever grow, so a partial max already at or past
            // the incumbent can never produce a strictly better complete assignment.
            if (entryMax < best)
            {
                best = Search(partitionsByTaskRound, entryIndex + 1, pairCount, entryMax, best);
            }

            foreach (var (key, oldValue) in deltas)
            {
                if (oldValue == 0)
                {
                    pairCount.Remove(key);
                }
                else
                {
                    pairCount[key] = oldValue;
                }
            }
        }

        return best;
    }

    /// <summary>Mirrors PhaseDraw's own private group-sizing formula, so the oracle's partitions have the same shape BuildGroups produces.</summary>
    private static ImmutableArray<int> GroupSizes(int fieldSize, int groupCount)
    {
        var baseSize = fieldSize / groupCount;
        var remainder = fieldSize % groupCount;

        var builder = ImmutableArray.CreateBuilder<int>(groupCount);
        for (var g = 0; g < groupCount; g++)
        {
            builder.Add(g < remainder ? baseSize + 1 : baseSize);
        }

        return builder.MoveToImmutable();
    }

    /// <summary>
    /// Every way to partition <paramref name="remaining"/> into ordered slots of
    /// exactly <paramref name="sizes"/>, canonicalised against re-deriving the
    /// same unordered partition once per permutation of equal-size slots.
    /// </summary>
    private static IEnumerable<ImmutableArray<ImmutableArray<CompetitorId>>> AllPartitions(
        ImmutableArray<CompetitorId> remaining,
        ImmutableArray<int> sizes,
        Dictionary<CompetitorId, int> fieldIndex,
        int minIndexFloor)
    {
        if (sizes.IsEmpty)
        {
            yield return ImmutableArray<ImmutableArray<CompetitorId>>.Empty;
            yield break;
        }

        var size = sizes[0];
        var nextIsSameSize = sizes.Length > 1 && sizes[1] == size;

        foreach (var combo in Combinations(remaining, size))
        {
            var minIndex = combo.Min(c => fieldIndex[c]);
            if (minIndex <= minIndexFloor)
            {
                continue;
            }

            var rest = remaining.Where(c => !combo.Contains(c)).ToImmutableArray();
            var childFloor = nextIsSameSize ? minIndex : -1;

            foreach (var tail in AllPartitions(rest, sizes.RemoveAt(0), fieldIndex, childFloor))
            {
                yield return tail.Insert(0, combo);
            }
        }
    }

    private static IEnumerable<ImmutableArray<CompetitorId>> Combinations(ImmutableArray<CompetitorId> items, int k)
    {
        if (k == 0)
        {
            yield return ImmutableArray<CompetitorId>.Empty;
            yield break;
        }

        if (items.Length < k)
        {
            yield break;
        }

        var first = items[0];
        var rest = items.RemoveAt(0);

        foreach (var combo in Combinations(rest, k - 1))
        {
            yield return combo.Insert(0, first);
        }

        foreach (var combo in Combinations(rest, k))
        {
            yield return combo;
        }
    }

    private static (CompetitorId, CompetitorId) PairKey(CompetitorId a, CompetitorId b) =>
        a.Value.CompareTo(b.Value) <= 0 ? (a, b) : (b, a);
}
