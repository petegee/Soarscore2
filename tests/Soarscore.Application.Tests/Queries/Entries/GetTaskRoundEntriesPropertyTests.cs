// kanban/completed/ui_task-round-entries-read.md — the Test plan's seven
// named invariants for GetTaskRoundEntries, as CsCheck properties driven
// through the real handler over FakeEventStore + FakeEntryQuery (no store, no
// HTTP):
//
//   Equivalence      — every element equals GetEntry(element.Id) field for
//                      field: structural, strict ordering of Flights,
//                      Measurements and Amendments, compared against
//                      GetEntryHandler's output (never the shared builder).
//   Completeness     — the ids, as a multiset, are exactly FindEntries' ids
//                      for the same coordinate (and group).
//   Scoping          — no element's competition/phase/round/task-round (or
//                      group, when filtered) differs from the request.
//   Annulled included — an annulled Entry is returned with its Annulment.
//   Total order (D5) — group Ordinal, competitor number, ReflightRole,
//                      EntryId; independent of append and index order.
//   Group slice (D6) — GroupRef = g is the unfiltered result restricted to g,
//                      in the same order.
//   Empty (D4)       — a request matching no Entry succeeds with [].
//
// The world is built as events (the Competition and every Entry stream), so
// the handler folds exactly what a real run appends. The generator is built
// to reach, and the Coverage tally asserts it reached:
//   - several groups per task-round, with ordinals deliberately NOT in array
//     order, plus an appended reflight group;
//   - a group holding a single pilot's Entry;
//   - competitor numbers deliberately NOT in registration order, crossing a
//     digit boundary (9 < 10 numerically, not as text);
//   - every ReflightRole, and ties on (group, number) and on
//     (group, number, role) so the role and EntryId tie-breaks both decide;
//   - entries with no flights, flights with no measurements, amended
//     measurements (ties and reversals in amendment At), changed instruments,
//     flag and number measurements, a counts-for round with its reason;
//   - annulled entries, a withdrawn competitor's entries, a cancelled
//     (annulled) task-round;
//   - noise Entries differing from the request in exactly one of competition,
//     phase, round or task-round;
//   - an empty target task-round, and the ~65-pilot scale ceiling;
//   - FAI and NZ class definitions (the read is class-generic).
// Streams are appended, and the index is seeded, in independently shuffled
// orders, so no oracle can pass by echoing insertion order.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Entries;

public class GetTaskRoundEntriesPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 26, 9, 0, 0, TimeSpan.Zero);

    // The request's coordinate. Phase is 0-based at draw time; round and
    // task-round are 1-based (Competition.DrawPhase).
    private const int Phase = 0;
    private const int Round = 1;
    private const int TaskRound = 1;

    private static readonly string[] MetricNames = ["flightTime", "landingDistance", "startHeight", "launchedInWorkingTime"];
    private const int FlagMetric = 3;

    private static readonly string?[] Instruments = [null, "tapeA", "tapeB"];

    // FAI and NZ classes alike: the read must not care which was adopted.
    private static readonly (string Name, ClassDefinition Definition, bool IsNz)[] Classes =
    [
        ("F5J", SeedF5J.Definition, false),
        ("F3B", SeedF3B.Definition, false),
        ("NZ M ALES 200", SeedNzMAles200.Definition, true),
        ("NZ P Radian", SeedNzPRadian.Definition, true),
    ];

    private enum Placement { Target, OtherTaskRound, OtherRound, OtherPhase, OtherCompetition }

    private sealed record GenAmendment(decimal NewValue, int AtMinute, int InstrumentIndex);

    private sealed record GenMeasurement(int MetricIndex, decimal Value, int InstrumentIndex, ImmutableArray<GenAmendment> Amendments);

    private sealed record GenFlight(int Sequence, ImmutableArray<GenMeasurement> Measurements);

    private sealed record GenEntry(
        Placement Where,
        int GroupIndex,
        int CompetitorIndex,
        ReflightRole Role,
        bool Annulled,
        bool CountsForAnotherRound,
        ImmutableArray<GenFlight> Flights,
        int AppendKey,
        int IndexKey);

    private sealed record Shape(
        int ClassIndex,
        int CompetitorCount,
        int GroupCount,
        bool ReflightGroup,
        bool TaskRoundAnnulled,
        int WithdrawEvery,
        ImmutableArray<int> GroupOrdinalKeys,
        ImmutableArray<int> NumberKeys,
        ImmutableArray<GenEntry> Entries);

    /// <summary>One generated Entry as built: its spec, id and the stream it was appended as.</summary>
    private sealed record BuiltEntry(GenEntry Spec, EntryId Id, GroupId GroupRef, CompetitorId CompetitorRef, Annulment? Annulment);

    private sealed record World(
        FakeEventStore Store,
        FakeEntryQuery Query,
        Shape Shape,
        CompetitionId CompetitionId,
        CompetitionId OtherCompetitionId,
        ImmutableArray<GroupId> TargetGroups,
        IReadOnlyDictionary<GroupId, int> GroupOrdinals,
        IReadOnlyDictionary<CompetitorId, int> CompetitorNumbers,
        ImmutableArray<CompetitorId> WithdrawnCompetitors,
        ImmutableArray<BuiltEntry> Entries)
    {
        public IEnumerable<BuiltEntry> TargetEntries => Entries.Where(e => e.Spec.Where == Placement.Target);
    }

    // ------------------------------------------------------------ generators

    private static readonly Gen<GenAmendment> GenAmendments =
        from newValue in Gen.Int[0, 900]
        from atMinute in Gen.Int[0, 4] // ties and reversals in At are the point
        from instrument in Gen.Int[0, 2]
        select new GenAmendment(newValue, atMinute, instrument);

    private static readonly Gen<GenMeasurement> GenMeasurements =
        from metric in Gen.Int[0, MetricNames.Length - 1]
        from value in Gen.Int[0, 900]
        from instrument in Gen.Int[0, 2]
        from amendments in GenAmendments.Array[0, 3]
        select new GenMeasurement(metric, value, instrument, [.. amendments]);

    private static readonly Gen<GenFlight> GenFlights =
        from sequence in Gen.Int[1, 4]
        from measurements in GenMeasurements.Array[0, 4]
        select new GenFlight(sequence, [.. measurements]);

    private static readonly Gen<GenEntry> GenEntries =
        from placement in Gen.Int[0, 9]
        from groupIndex in Gen.Int[0, 7]
        from competitorIndex in Gen.Int[0, 64]
        from role in Gen.Int[0, 2]
        from annulled in Gen.Int[0, 4]
        from countsFor in Gen.Int[0, 5]
        from flights in GenFlights.Array[0, 3]
        from appendKey in Gen.Int
        from indexKey in Gen.Int
        select new GenEntry(
            placement < 6 ? Placement.Target : (Placement)(placement - 5),
            groupIndex,
            competitorIndex,
            (ReflightRole)role,
            annulled == 0,
            countsFor == 0,
            [.. flights],
            appendKey,
            indexKey);

    // Small fields most of the time; the ~65-pilot ceiling (AGENTS.md) half
    // the time, with enough Entries to fill the target task-round.
    private static readonly Gen<Shape> Shapes =
        from big in Gen.Bool
        from competitorCount in big ? Gen.Int[60, 65] : Gen.Int[1, 12]
        from groupCount in Gen.Int[1, 4]
        from reflightGroup in Gen.Bool
        from taskRoundAnnulled in Gen.Int[0, 4]
        from withdrawEvery in Gen.Int[0, 4]
        from groupOrdinalKeys in Gen.Int.Array[groupCount]
        from numberKeys in Gen.Int.Array[competitorCount]
        from entryCount in big ? Gen.Int[90, 120] : Gen.Int[0, 14]
        from entries in GenEntries.Array[entryCount]
        from classIndex in Gen.Int[0, Classes.Length - 1]
        select new Shape(
            classIndex,
            competitorCount,
            groupCount,
            reflightGroup,
            taskRoundAnnulled == 0,
            withdrawEvery,
            [.. groupOrdinalKeys],
            [.. numberKeys],
            [.. entries]);

    // A fixed seed so the sampled shapes — and the hard cases the Coverage
    // guards below require — are the same every run, not a fresh random draw.
    private const string SampleSeed = "GetTaskRound-01";

    private static void SampleShapes(Action<Shape> assert) =>
        Shapes.Sample(assert, seed: SampleSeed);

    // ------------------------------------------------------------ invariants

    [Fact]
    public void Equivalence_every_element_equals_GetEntry_for_its_id_field_for_field()
    {
        var coverage = new Coverage();

        SampleShapes(shape =>
        {
            var world = Build(shape);
            coverage.Observe(world);

            var result = Read(world, null);
            var single = new GetEntryHandler(world.Store);

            foreach (var element in result)
            {
                var expected = single.HandleAsync(new GetEntry(element.Id), TestContext.Current.CancellationToken)
                    .GetAwaiter().GetResult();
                expected.IsSuccess.Should().BeTrue();
                element.Should().BeEquivalentTo(
                    expected.Value,
                    o => o.ComparingRecordsByMembers().WithStrictOrdering(),
                    "the task-round read and GET /entry must build each view one way");
            }
        });

        coverage.AssertReachedTheHardCases();
    }

    [Fact]
    public void Completeness_ids_are_exactly_FindEntries_ids_for_the_coordinate_and_group()
    {
        var coverage = new Coverage();

        SampleShapes(shape =>
        {
            var world = Build(shape);
            coverage.Observe(world);

            foreach (var group in new GroupId?[] { null }.Concat(world.TargetGroups.Select(g => (GroupId?)g)))
            {
                var result = Read(world, group);
                var found = new FindEntriesHandler(world.Query)
                    .HandleAsync(new FindEntries(world.CompetitionId, Phase, Round, TaskRound, group, null), TestContext.Current.CancellationToken)
                    .GetAwaiter().GetResult();
                found.IsSuccess.Should().BeTrue();

                result.Select(e => e.Id).Should().BeEquivalentTo(
                    found.Value.Select(e => e.Id),
                    "no Entry may be missing and none duplicated");

                // An independent oracle too, so a broken index fake cannot make
                // both sides agree on the wrong set.
                result.Select(e => e.Id).Should().BeEquivalentTo(
                    world.TargetEntries.Where(e => group is null || e.GroupRef == group).Select(e => e.Id));
            }
        });

        coverage.AssertReachedTheHardCases();
    }

    [Fact]
    public void Scoping_no_element_differs_from_the_requested_coordinate_or_group()
    {
        var coverage = new Coverage();

        SampleShapes(shape =>
        {
            var world = Build(shape);
            coverage.Observe(world);

            foreach (var group in new GroupId?[] { null }.Concat(world.TargetGroups.Select(g => (GroupId?)g)))
            {
                foreach (var element in Read(world, group))
                {
                    element.CompetitionRef.Should().Be(world.CompetitionId);
                    element.PhaseOrdinal.Should().Be(Phase);
                    element.RoundOrdinal.Should().Be(Round);
                    element.TaskRoundOrdinal.Should().Be(TaskRound);
                    if (group is { } g)
                    {
                        element.GroupRef.Should().Be(g);
                    }
                }
            }
        });

        coverage.Noise.Should().BeTrue("the generator should place entries one coordinate away from the request");
        coverage.AssertReachedTheHardCases();
    }

    [Fact]
    public void Annulled_entries_are_included_with_their_annulment()
    {
        var coverage = new Coverage();

        SampleShapes(shape =>
        {
            var world = Build(shape);
            coverage.Observe(world);

            var result = Read(world, null).ToDictionary(e => e.Id);

            foreach (var entry in world.TargetEntries)
            {
                result.Should().ContainKey(entry.Id);
                result[entry.Id].Annulment.Should().Be(entry.Annulment, "an annulled Entry is returned, never filtered out");
            }
        });

        coverage.Annulled.Should().BeTrue("the generator should produce annulled entries");
        coverage.AssertReachedTheHardCases();
    }

    [Fact]
    public void Total_order_is_group_ordinal_then_competitor_number_then_role_then_entry_id_whatever_the_insertion_order()
    {
        var coverage = new Coverage();

        SampleShapes(shape =>
        {
            var world = Build(shape);
            coverage.Observe(world);

            var expectedOrder = world.TargetEntries
                .OrderBy(e => world.GroupOrdinals[e.GroupRef])
                .ThenBy(e => world.CompetitorNumbers[e.CompetitorRef])
                .ThenBy(e => (int)e.Spec.Role) // declaration order: Original, Entitled, Filler
                .ThenBy(e => e.Id.Value)
                .Select(e => e.Id)
                .ToList();

            var result = Read(world, null);
            result.Select(e => e.Id).Should().Equal(expectedOrder);

            // The same streams, the index returning them in the reverse order:
            // the result must not move.
            var reversed = new FakeEntryQuery();
            foreach (var summary in IndexOrder(world).Reverse())
            {
                reversed.Seed(summary);
            }

            var again = new GetTaskRoundEntriesHandler(world.Store, reversed)
                .HandleAsync(Request(world, null), TestContext.Current.CancellationToken)
                .GetAwaiter().GetResult();
            again.IsSuccess.Should().BeTrue();
            again.Value.Select(e => e.Id).Should().Equal(expectedOrder);
        });

        coverage.CompetitorNumberTie.Should().BeTrue("two entries of one competitor in one group should make the role decide");
        coverage.RoleTie.Should().BeTrue("two entries of one competitor, group and role should make the EntryId decide");
        coverage.AssertReachedTheHardCases();
    }

    [Fact]
    public void Group_filter_is_the_unfiltered_result_restricted_to_that_group_in_the_same_order()
    {
        var coverage = new Coverage();

        SampleShapes(shape =>
        {
            var world = Build(shape);
            coverage.Observe(world);

            var unfiltered = Read(world, null);

            foreach (var group in world.TargetGroups)
            {
                Read(world, group).Select(e => e.Id).Should().Equal(
                    unfiltered.Where(e => e.GroupRef == group).Select(e => e.Id));
            }
        });

        coverage.AssertReachedTheHardCases();
    }

    [Fact]
    public void Empty_not_failure_a_request_matching_no_entry_succeeds_with_an_empty_list()
    {
        var coverage = new Coverage();

        SampleShapes(shape =>
        {
            var world = Build(shape);
            coverage.Observe(world);

            var handler = new GetTaskRoundEntriesHandler(world.Store, world.Query);
            GetTaskRoundEntries[] unmatched =
            [
                new(CompetitionId.New(), Phase, Round, TaskRound, null), // no such competition (no stream at all)
                new(world.CompetitionId, 7, Round, TaskRound, null),    // no such phase
                new(world.CompetitionId, Phase, 9, TaskRound, null),    // no such round
                new(world.CompetitionId, Phase, Round, 9, null),        // no such task-round
                new(world.CompetitionId, Phase, 3, 1, null),            // a drawn task-round nobody has entered yet
                new(world.CompetitionId, Phase, Round, TaskRound, GroupId.New()), // no such group
            ];

            foreach (var request in unmatched)
            {
                var result = handler.HandleAsync(request, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
                result.IsSuccess.Should().BeTrue($"{request} matches nothing, which is an empty list, not a failure (D4)");
                result.Value.Should().BeEmpty();
            }

            if (!world.TargetEntries.Any())
            {
                var target = handler.HandleAsync(Request(world, null), TestContext.Current.CancellationToken).GetAwaiter().GetResult();
                target.IsSuccess.Should().BeTrue();
                target.Value.Should().BeEmpty();
            }
        });

        coverage.EmptyTarget.Should().BeTrue("the generator should produce a task-round with no entries yet");
    }

    // --------------------------------------------------------------- helpers

    private static GetTaskRoundEntries Request(World world, GroupId? group) =>
        new(world.CompetitionId, Phase, Round, TaskRound, group);

    private static IReadOnlyList<EntryView> Read(World world, GroupId? group)
    {
        var result = new GetTaskRoundEntriesHandler(world.Store, world.Query)
            .HandleAsync(Request(world, group), TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult();
        result.IsSuccess.Should().BeTrue($"{result.Code}: {result.Message}");
        return result.Value;
    }

    private static IEnumerable<EntrySummary> IndexOrder(World world) =>
        world.Entries
            .OrderBy(e => e.Spec.IndexKey)
            .Select(e => Summary(world, e));

    private static EntrySummary Summary(World world, BuiltEntry e)
    {
        var (competition, phase, round, taskRound) = CoordinateOf(world.CompetitionId, e.Spec.Where, world.OtherCompetitionId);
        return new EntrySummary(e.Id, competition, phase, round, taskRound, e.GroupRef, e.CompetitorRef, e.Spec.Role);
    }

    // ------------------------------------------------------------------ world

    private static Group NewGroup(int ordinal, ImmutableArray<CompetitorId> members) =>
        new() { Id = GroupId.New(), Ordinal = ordinal, CompetitorRefs = members };

    private static TaskRound NewTaskRound(int ordinal, string taskRef, ImmutableArray<Group> groups) =>
        new() { Ordinal = ordinal, State = TaskRoundState.Drawn, TaskRef = taskRef, Groups = groups };

    private static World Build(Shape shape)
    {
        var store = new FakeEventStore();
        var query = new FakeEntryQuery();
        var (_, definition, _) = Classes[shape.ClassIndex];
        var competitionId = CompetitionId.New();
        var otherCompetitionId = CompetitionId.New();

        // Competitor numbers are a permutation of 1..n, NOT in registration
        // order, so "number" can never be confused with "registered first".
        var numbers = Permutation(shape.NumberKeys);
        var competitors = Enumerable.Range(0, shape.CompetitorCount)
            .Select(i => new Competitor
            {
                Id = CompetitorId.New(),
                PersonRef = PersonId.New(),
                CompetitorNumber = numbers[i],
                RegisteredAt = Now,
            })
            .ToImmutableArray();
        var competitorIds = competitors.Select(c => c.Id).ToImmutableArray();

        // The target task-round's groups: ordinals are a permutation of 1..k,
        // so the Groups array order is NOT the ordinal order.
        var ordinals = Permutation(shape.GroupOrdinalKeys);
        var drawnGroups = Enumerable.Range(0, shape.GroupCount)
            .Select(g => NewGroup(
                ordinals[g],
                [.. competitorIds.Where((_, i) => i % shape.GroupCount == g)]))
            .ToImmutableArray();
        var reflightGroup = shape.ReflightGroup ? NewGroup(shape.GroupCount + 1, [competitorIds[0]]) : null;
        var targetGroups = reflightGroup is null ? drawnGroups : drawnGroups.Add(reflightGroup);

        var taskRef = definition.Phases[0].Tasks[0].Code;
        var otherTaskRoundGroup = NewGroup(1, competitorIds);
        var otherRoundGroup = NewGroup(1, competitorIds);
        var emptyRoundGroup = NewGroup(1, competitorIds);
        var otherPhaseGroup = NewGroup(1, competitorIds);

        ImmutableArray<Round> rounds =
        [
            new() { Ordinal = 1, TaskRounds = [NewTaskRound(1, taskRef, drawnGroups), NewTaskRound(2, taskRef, [otherTaskRoundGroup])] },
            new() { Ordinal = 2, TaskRounds = [NewTaskRound(1, taskRef, [otherRoundGroup])] },
            new() { Ordinal = 3, TaskRounds = [NewTaskRound(1, taskRef, [emptyRoundGroup])] },
        ];

        var events = new List<IDomainEvent>
        {
            new CompetitionCreated(
                competitionId, "Task-round entries property", "Nowhere",
                new DateOnly(2026, 10, 26), new DateOnly(2026, 10, 27), "1.0.0",
                new AdoptedRules
                {
                    Definition = definition,
                    SourceClassId = "content-hash-task-round-entries",
                    SourceVersion = definition.Version,
                    AdoptedAt = Now,
                },
                Now),
        };
        events.AddRange(competitors.Select(c => new CompetitorRegistered(c, Now)));
        events.Add(new PhaseDrawn(Phase, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" }, rounds, Now));
        events.Add(new DrawAccepted(Phase, Now));
        if (reflightGroup is not null)
        {
            events.Add(new ReflightGroupAppended(Phase, Round, TaskRound, reflightGroup, "collision", Now));
        }

        if (shape.TaskRoundAnnulled)
        {
            events.Add(new TaskRoundAnnulled(Phase, Round, TaskRound, "weather", Now));
        }

        events.Add(new PhaseDrawn(
            Phase + 1, PhaseType.Flyoff, new Draw { CreatedAt = Now, Status = "drawn" },
            [new Round { Ordinal = 1, TaskRounds = [NewTaskRound(1, taskRef, [otherPhaseGroup])] }],
            Now));

        ImmutableArray<CompetitorId> withdrawn = shape.WithdrawEvery == 0
            ? []
            : [.. competitorIds.Where((_, i) => i % shape.WithdrawEvery == 0)];
        events.AddRange(withdrawn.Select(c => new CompetitorWithdrawn(c, Now)));

        Append(store, competitionId.Value, events);

        var built = shape.Entries
            .Select(spec =>
            {
                var competitorRef = competitorIds[spec.CompetitorIndex % shape.CompetitorCount];
                var groupRef = spec.Where switch
                {
                    Placement.Target => targetGroups[spec.GroupIndex % targetGroups.Length].Id,
                    Placement.OtherTaskRound => otherTaskRoundGroup.Id,
                    Placement.OtherRound => otherRoundGroup.Id,
                    Placement.OtherPhase => otherPhaseGroup.Id,
                    Placement.OtherCompetition => GroupId.New(), // another competition's group
                    _ => throw new InvalidOperationException($"Unplaced entry: {spec.Where}"),
                };
                var annulment = spec.Annulled
                    ? new Annulment { Reason = "protest upheld", By = "the jury", At = Now.AddHours(1) }
                    : null;
                return new BuiltEntry(spec, new EntryId(Guid.NewGuid()), groupRef, competitorRef, annulment);
            })
            .ToImmutableArray();

        var world = new World(
            store,
            query,
            shape,
            competitionId,
            otherCompetitionId,
            [.. targetGroups.Select(g => g.Id)],
            targetGroups.Concat([otherTaskRoundGroup, otherRoundGroup, emptyRoundGroup, otherPhaseGroup])
                .ToDictionary(g => g.Id, g => g.Ordinal),
            competitors.ToDictionary(c => c.Id, c => c.CompetitorNumber),
            withdrawn,
            built);

        // Streams appended in one shuffled order, the index seeded in another.
        foreach (var entry in built.OrderBy(e => e.Spec.AppendKey))
        {
            Append(store, entry.Id.Value, EntryEvents(world, entry));
        }

        foreach (var summary in IndexOrder(world))
        {
            query.Seed(summary);
        }

        return world;
    }

    private static List<IDomainEvent> EntryEvents(World world, BuiltEntry entry)
    {
        var summary = Summary(world, entry);
        var events = new List<IDomainEvent>
        {
            new EntryOpened(
                entry.Id, summary.CompetitionRef, summary.PhaseOrdinal, summary.RoundOrdinal, summary.TaskRoundOrdinal,
                entry.GroupRef, entry.CompetitorRef, entry.Spec.Role, Now,
                entry.Spec.CountsForAnotherRound ? 2 : null,
                entry.Spec.CountsForAnotherRound ? "missed round 2 through a timing failure" : null),
        };

        // Flights are opened in generated order (not ascending), each with
        // distinct metrics; duplicate sequences and metrics are dropped.
        foreach (var flight in entry.Spec.Flights.DistinctBy(f => f.Sequence))
        {
            events.Add(new FlightOpened(flight.Sequence, Now.AddMinutes(flight.Sequence)));
            foreach (var measurement in flight.Measurements.DistinctBy(m => m.MetricIndex))
            {
                var metric = MetricNames[measurement.MetricIndex];
                events.Add(new MeasurementCaptured(flight.Sequence, new Measurement
                {
                    Metric = metric,
                    Value = ValueOf(measurement.MetricIndex, measurement.Value),
                    Instrument = Instruments[measurement.InstrumentIndex],
                    CapturedAt = Now.AddMinutes(10 + flight.Sequence),
                }));

                foreach (var amendment in measurement.Amendments)
                {
                    events.Add(new MeasurementAmended(flight.Sequence, metric, new Amendment
                    {
                        NewValue = ValueOf(measurement.MetricIndex, amendment.NewValue),
                        Instrument = Instruments[amendment.InstrumentIndex],
                        Reason = "mis-keyed",
                        By = "the contest director",
                        At = Now.AddMinutes(20 + amendment.AtMinute),
                    }));
                }
            }
        }

        if (entry.Annulment is { } annulment)
        {
            events.Add(new EntryAnnulled(annulment));
        }

        return events;
    }

    private static MeasuredValue ValueOf(int metricIndex, decimal value) =>
        metricIndex == FlagMetric ? MeasuredValue.Of(value % 2 == 0) : MeasuredValue.Of(value);

    private static (CompetitionId Competition, int Phase, int Round, int TaskRound) CoordinateOf(
        CompetitionId target, Placement where, CompetitionId other) => where switch
        {
            Placement.Target => (target, Phase, Round, TaskRound),
            Placement.OtherTaskRound => (target, Phase, Round, 2),
            Placement.OtherRound => (target, Phase, 2, TaskRound),
            Placement.OtherPhase => (target, Phase + 1, Round, TaskRound),
            Placement.OtherCompetition => (other, Phase, Round, TaskRound),
            _ => throw new ArgumentOutOfRangeException(nameof(where), where, "Unplaced entry."),
        };

    /// <summary>1..n ranked by the generated keys — a shuffle that shrinks.</summary>
    private static int[] Permutation(ImmutableArray<int> keys)
    {
        var ranks = new int[keys.Length];
        var order = Enumerable.Range(0, keys.Length).OrderBy(i => keys[i]).ThenBy(i => i).ToArray();
        foreach (var rank in Enumerable.Range(0, order.Length))
        {
            ranks[order[rank]] = rank + 1;
        }

        return ranks;
    }

    private static void Append(FakeEventStore store, Guid streamId, IReadOnlyList<IDomainEvent> events) =>
        store.AppendAsync(streamId, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

    /// <summary>
    /// The generator's reach, tallied over a run and asserted afterwards: a
    /// property that never met the hard case proves nothing about it.
    /// </summary>
    private sealed class Coverage
    {
        private bool sawSeveralGroups;
        private bool sawSinglePilotGroup;
        private bool sawEveryRole;
        private bool sawNoFlights;
        private bool sawEmptyFlight;
        private bool sawAmended;
        private bool sawReflightGroupEntry;
        private bool sawWithdrawnWithEntry;
        private bool sawCancelledTaskRound;
        private bool sawScaleCeiling;
        private bool sawNzClass;
        private bool sawFaiClass;

        public bool CompetitorNumberTie { get; private set; }

        public bool RoleTie { get; private set; }

        public bool Annulled { get; private set; }

        public bool Noise { get; private set; }

        public bool EmptyTarget { get; private set; }

        public void Observe(World world)
        {
            var target = world.TargetEntries.ToList();
            var byGroup = target.GroupBy(e => e.GroupRef).ToList();

            this.sawSeveralGroups |= byGroup.Count >= 2;
            this.sawSinglePilotGroup |= byGroup.Exists(g => g.Count() == 1);
            this.sawEveryRole |= target.Select(e => e.Spec.Role).Distinct().Count() == 3;
            CompetitorNumberTie |= target
                .GroupBy(e => (e.GroupRef, e.CompetitorRef))
                .Any(g => g.Select(e => e.Spec.Role).Distinct().Count() >= 2);
            RoleTie |= target.GroupBy(e => (e.GroupRef, e.CompetitorRef, e.Spec.Role)).Any(g => g.Count() >= 2);
            this.sawNoFlights |= target.Exists(e => e.Spec.Flights.IsEmpty);
            this.sawEmptyFlight |= target.Exists(e => e.Spec.Flights.Any(f => f.Measurements.IsEmpty));
            this.sawAmended |= target.Exists(e => e.Spec.Flights.Any(f => f.Measurements.Any(m => !m.Amendments.IsEmpty)));
            Annulled |= target.Exists(e => e.Annulment is not null);
            this.sawReflightGroupEntry |= world.Shape.ReflightGroup && target.Exists(e => e.GroupRef == world.TargetGroups[^1]);
            this.sawWithdrawnWithEntry |= target.Exists(e => world.WithdrawnCompetitors.Contains(e.CompetitorRef));
            this.sawCancelledTaskRound |= world.Shape.TaskRoundAnnulled && target.Count > 0;
            Noise |= world.Entries.Any(e => e.Spec.Where != Placement.Target);
            EmptyTarget |= target.Count == 0;
            this.sawScaleCeiling |= world.Shape.CompetitorCount >= 60 && target.Count >= 50;
            this.sawNzClass |= Classes[world.Shape.ClassIndex].IsNz && target.Count > 0;
            this.sawFaiClass |= !Classes[world.Shape.ClassIndex].IsNz && target.Count > 0;
        }

        public void AssertReachedTheHardCases()
        {
            this.sawSeveralGroups.Should().BeTrue("the generator should spread a task-round over several groups");
            this.sawSinglePilotGroup.Should().BeTrue("the generator should produce a group holding a single pilot's entry");
            this.sawEveryRole.Should().BeTrue("the generator should produce every ReflightRole in one task-round");
            this.sawNoFlights.Should().BeTrue("the generator should produce entries with no flights");
            this.sawEmptyFlight.Should().BeTrue("the generator should produce flights with no measurements");
            this.sawAmended.Should().BeTrue("the generator should produce amended measurements");
            Annulled.Should().BeTrue("the generator should produce annulled entries");
            this.sawReflightGroupEntry.Should().BeTrue("the generator should produce entries in an appended reflight group");
            this.sawWithdrawnWithEntry.Should().BeTrue("the generator should produce entries of a withdrawn competitor");
            this.sawCancelledTaskRound.Should().BeTrue("the generator should produce an annulled (cancelled) task-round with entries");
            this.sawScaleCeiling.Should().BeTrue("the generator should reach the ~65-pilot scale ceiling");
            this.sawNzClass.Should().BeTrue("the generator should adopt an NZ class");
            this.sawFaiClass.Should().BeTrue("the generator should adopt an FAI class");
        }
    }
}
