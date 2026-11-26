using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using FakeEventStore = Soarscore.Application.Tests.Common.Entries.FakeEventStore;


namespace Soarscore.Application.Tests.Queries.Scoring;

/// <summary>
/// Scoring a group that holds dummies, through the real query pipeline. Group 2 holds the
/// real competitors and the dummy slots; group 1 holds the pilots who fly the dummies and one
/// other pilot. The draw is written straight into the stream so the tests do not depend on the
/// draw or on the open-entry guards; dummy entries are opened with the flyer as competitor.
/// </summary>
public class ScoreDummyGroupPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 27, 9, 0, 0, TimeSpan.Zero);

    private enum Mode { AsDummies, AsCompetitors, NoDummyEntries }

    /// <summary>One sample: flight times in seconds, and which dummy slots have a flight entered.</summary>
    private sealed record Spec(int[] RealTimes, int[] DummyTimes, bool[] DummyScored, int[] FlyerTimes, int OtherTime)
    {
        public int DummyCount => DummyTimes.Length;
    }

    // Built to produce: a lone real pilot (1) up to four; one to three dummies; flight times
    // from 0 to 600 so ties, zeros and a dummy that outflies every real pilot all occur; every
    // mix of scored and unscored dummy slots.
    private static Gen<Spec> Specs(int minTime) =>
        from realCount in Gen.Int[1, 4]
        from dummyCount in Gen.Int[1, 3]
        let time = Gen.Int[minTime, 10].Select(t => t * 60)
        from real in time.Array[realCount]
        from dummies in time.Array[dummyCount]
        from scored in Gen.Bool.Array[dummyCount]
        from flyers in time.Array[dummyCount]
        from other in time
        select new Spec(real, dummies, scored, flyers, other);

    private static readonly ClassDefinition Definition = ClassDefinitionFixtures.WithSingleTask(
        ClassDefinitionFixtures.Minimal(),
        new TaskDefinition
        {
            Code = "A",
            Name = "Task A",
            Metrics = [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number, Unit = "s" }],
            Flights = new LastFlight(),
            Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
            Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
            Group = new GroupConstraint { MinPerGroup = 2, MinValidResults = 2 },
            Normalise = new Normalisation
            {
                Direction = NormalisationDirection.HigherIsBetter,
                WinnerScore = 1000,
                Round = new Rounding(RoundingMode.HalfUp, 1m),
            },
        });

    private sealed record Ids(CompetitorId[] Real, CompetitorId[] Flyers, CompetitorId Other, CompetitorId[] Extras, GroupId Own, GroupId Short)
    {
        public static Ids For(Spec spec) => new(
            [.. spec.RealTimes.Select(_ => CompetitorId.New())],
            [.. spec.DummyTimes.Select(_ => CompetitorId.New())],
            CompetitorId.New(),
            [.. spec.DummyTimes.Select(_ => CompetitorId.New())],
            GroupId.New(),
            GroupId.New());
    }

    private sealed record World(FakeEventStore Store, FakeEntryQuery Entries, CompetitionId Id);

    private static World Build(Spec spec, Ids ids, Mode mode)
    {
        var store = new FakeEventStore();
        var entries = new FakeEntryQuery();
        var competitionId = CompetitionId.New();
        var created = new CompetitionCreated(
            competitionId, "Dummy Scoring Comp", "Nowhere", new DateOnly(2026, 8, 27), new DateOnly(2026, 8, 28), "1.0.0",
            new AdoptedRules { Definition = Definition, SourceClassId = "content-hash-synthetic", SourceVersion = Definition.Version, AdoptedAt = Now },
            Now);

        // In the AsCompetitors world the scored dummy flights belong to extra competitors in group 2.
        var scoredExtras = Enumerable.Range(0, spec.DummyCount).Where(i => spec.DummyScored[i]).Select(i => ids.Extras[i]).ToArray();
        var registered = ids.Real.Concat(ids.Flyers).Append(ids.Other)
            .Concat(mode == Mode.AsCompetitors ? scoredExtras : []).ToArray();
        List<IDomainEvent> events = [created, .. registered.Select((id, i) => new CompetitorRegistered(
            new Competitor { Id = id, PersonRef = PersonId.New(), CompetitorNumber = i + 1, RegisteredAt = Now }, Now))];

        var own = new Group { Id = ids.Own, Ordinal = 1, CompetitorRefs = [.. ids.Flyers, ids.Other] };
        var shortGroup = new Group
        {
            Id = ids.Short,
            Ordinal = 2,
            CompetitorRefs = [.. ids.Real, .. (mode == Mode.AsCompetitors ? scoredExtras : [])],
            Dummies = mode == Mode.AsCompetitors
                ? []
                : [.. Enumerable.Range(0, spec.DummyCount).Select(i => new DummySlot($"Dummy {(char)('A' + i)}", ids.Flyers[i]))],
        };
        events.Add(new PhaseDrawn(
            0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" },
            [new Round { Ordinal = 1, TaskRounds = [new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "A", Groups = [own, shortGroup] }] }],
            Now));
        events.Add(new DrawAccepted(0, Now));
        store.AppendAsync(competitionId.Value, ExpectedVersion.NoStream, TestActor.Value, events, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();

        foreach (var i in Enumerable.Range(0, spec.DummyCount))
        {
            Fly(store, entries, competitionId, own.Id, ids.Flyers[i], spec.FlyerTimes[i], null);
        }

        Fly(store, entries, competitionId, own.Id, ids.Other, spec.OtherTime, null);
        foreach (var i in Enumerable.Range(0, ids.Real.Length))
        {
            Fly(store, entries, competitionId, shortGroup.Id, ids.Real[i], spec.RealTimes[i], null);
        }

        foreach (var i in Enumerable.Range(0, spec.DummyCount))
        {
            if (!spec.DummyScored[i])
            {
                continue;
            }

            if (mode == Mode.AsDummies)
            {
                Fly(store, entries, competitionId, shortGroup.Id, ids.Flyers[i], spec.DummyTimes[i], $"Dummy {(char)('A' + i)}");
            }
            else if (mode == Mode.AsCompetitors)
            {
                Fly(store, entries, competitionId, shortGroup.Id, ids.Extras[i], spec.DummyTimes[i], null);
            }
        }

        return new World(store, entries, competitionId);
    }

    private static void Fly(FakeEventStore store, FakeEntryQuery entries, CompetitionId competitionId, GroupId group, CompetitorId competitor, int seconds, string? dummyLabel)
    {
        var opened = new EntryOpened(EntryId.New(), competitionId, 0, 1, 1, group, competitor, ReflightRole.Original, Now, DummyLabel: dummyLabel);
        var entry = Entry.Create(opened);
        var flightOpened = entry.OpenFlight(1, null, Now).Value;
        entry = entry.Apply(flightOpened);
        var captured = entry.CaptureMeasurement(1, "flightTime", MeasuredValue.Of(seconds), Now, Definition.Phases[0].Tasks[0].Metrics).Value;
        store.AppendAsync(entry.Id.Value, ExpectedVersion.NoStream, TestActor.Value, [opened, flightOpened, captured], TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult().IsSuccess.Should().BeTrue();
        entries.Seed(new EntrySummary(entry.Id, competitionId, 0, 1, 1, group, competitor, ReflightRole.Original));
    }

    private static IReadOnlyList<GroupScoreView> TaskRound(World world)
    {
        var result = new ScoreTaskRoundHandler(world.Store, world.Entries)
            .HandleAsync(new ScoreTaskRound(world.Id, 0, 1, 1, null), TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        result.IsSuccess.Should().BeTrue(result.Message);
        return result.Value;
    }

    private static CompetitionScoreView Competition(World world)
    {
        var result = new ScoreCompetitionHandler(world.Store, world.Entries)
            .HandleAsync(new ScoreCompetition(world.Id), TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        result.IsSuccess.Should().BeTrue(result.Message);
        return result.Value;
    }

    private static GroupScoreView ShortGroup(IReadOnlyList<GroupScoreView> views, Ids ids) => views.Single(v => v.GroupRef == ids.Short);

    private static IEnumerable<(decimal Raw, decimal Pre, ReflightRole Role)> RowsOf(GroupScoreView view, CompetitorId[] competitors) =>
        competitors.Select(c =>
        {
            var row = view.Results.Single(r => r.CompetitorRef == c && !r.ReferenceOnly);
            return (row.RawScore, row.PreNormalisationScore, row.Role);
        });

    [Fact]
    public void A_real_competitors_normalised_score_is_the_same_as_if_each_dummy_were_a_competitor_with_that_flight_and_the_dummy_shows_that_flights_scores()
    {
        Specs(0).Sample(spec =>
        {
            var ids = Ids.For(spec);
            var all = spec with { DummyScored = [.. spec.DummyScored.Select(_ => true)] };

            var asDummies = ShortGroup(TaskRound(Build(all, ids, Mode.AsDummies)), ids);
            var asCompetitors = ShortGroup(TaskRound(Build(all, ids, Mode.AsCompetitors)), ids);

            RowsOf(asDummies, ids.Real).Should().Equal(RowsOf(asCompetitors, ids.Real));
            var dummyRows = asDummies.Results.Where(r => r.ReferenceOnly).OrderBy(r => r.Label, StringComparer.Ordinal).ToArray();
            var extraRows = ids.Extras.Select(e => asCompetitors.Results.Single(r => r.CompetitorRef == e)).ToArray();
            dummyRows.Select(r => (r.RawScore, r.PreNormalisationScore))
                .Should().Equal(extraRows.Select(r => (r.RawScore, r.PreNormalisationScore)));
        });
    }

    [Fact]
    public void A_real_competitor_who_scores_zero_scores_zero_even_when_every_dummy_also_scores_zero()
    {
        Gen.Int[1, 4].SelectMany(n => Gen.Int[1, 3].Select(d => (n, d))).Sample(t =>
        {
            var spec = new Spec(new int[t.n], new int[t.d], [.. Enumerable.Repeat(true, t.d)], [.. Enumerable.Repeat(300, t.d)], 300);
            var ids = Ids.For(spec);

            var group = ShortGroup(TaskRound(Build(spec, ids, Mode.AsDummies)), ids);

            group.Results.Should().OnlyContain(r => r.RawScore == 0m);
            group.Results.Count(r => !r.ReferenceOnly).Should().Be(t.n);
        });
    }

    [Fact]
    public void Every_dummy_row_is_labelled_reference_only_and_names_no_competitor_and_no_real_row_is()
    {
        Specs(0).Sample(spec =>
        {
            var ids = Ids.For(spec);
            var all = spec with { DummyScored = [.. spec.DummyScored.Select(_ => true)] };

            var group = ShortGroup(TaskRound(Build(all, ids, Mode.AsDummies)), ids);

            var dummyRows = group.Results.Where(r => r.ReferenceOnly).ToArray();
            dummyRows.Select(r => r.Label).Order(StringComparer.Ordinal).Should().Equal(
                Enumerable.Range(0, spec.DummyCount).Select(i => $"Dummy {(char)('A' + i)}"));
            dummyRows.Select(r => r.CompetitorRef).Should().NotIntersectWith(ids.Flyers.Concat(ids.Real).Append(ids.Other));
            var realRows = group.Results.Where(r => !r.ReferenceOnly).ToArray();
            realRows.Should().OnlyContain(r => r.Label == null);
            realRows.Select(r => r.CompetitorRef).Should().BeEquivalentTo(ids.Real);
        });
    }

    [Fact]
    public void The_group_is_flagged_awaiting_until_every_dummy_is_scored_the_valid_and_annulled_counts_include_scored_dummies_and_the_real_pilots_never_wait()
    {
        Specs(1).Sample(spec =>
        {
            var ids = Ids.For(spec);
            var scoredCount = spec.DummyScored.Count(s => s);

            var group = ShortGroup(TaskRound(Build(spec, ids, Mode.AsDummies)), ids);
            var withoutAwaitedSlots = ShortGroup(TaskRound(Build(spec, ids, Mode.AsCompetitors)), ids);

            group.AwaitingDummy.Should().Be(scoredCount < spec.DummyCount);
            group.ValidCount.Should().Be(spec.RealTimes.Length + scoredCount);
            group.IsAnnulled.Should().Be(group.ValidCount < 2, "the class's minimum of valid results counts dummy flights");
            RowsOf(group, ids.Real).Should().Equal(RowsOf(withoutAwaitedSlots, ids.Real),
                "the real pilots are normalised against the flights that exist, as if the unflown dummies were absent");
        });
    }

    [Fact]
    public void A_dummy_flight_of_zero_clears_the_awaiting_flag()
    {
        var unscored = new Spec([300], [0], [false], [400], 500);
        var scored = unscored with { DummyScored = [true] };
        var ids = Ids.For(unscored);

        ShortGroup(TaskRound(Build(unscored, ids, Mode.AsDummies)), ids).AwaitingDummy.Should().BeTrue();

        var group = ShortGroup(TaskRound(Build(scored, ids, Mode.AsDummies)), ids);
        group.Results.Should().ContainSingle(r => r.ReferenceOnly).Which.RawScore.Should().Be(0m);
        group.AwaitingDummy.Should().BeFalse();
    }

    [Fact]
    public void No_dummy_flight_adds_to_or_replaces_any_score_of_the_pilot_who_flew_it_and_no_other_group_moves()
    {
        Specs(0).Sample(spec =>
        {
            var ids = Ids.For(spec);
            var all = spec with { DummyScored = [.. spec.DummyScored.Select(_ => true)] };
            var with = Build(all, ids, Mode.AsDummies);
            var without = Build(all, ids, Mode.NoDummyEntries);

            var totalsWith = Competition(with).Scores;
            var totalsWithout = Competition(without).Scores;

            foreach (var pilot in ids.Flyers.Append(ids.Other))
            {
                totalsWith.Single(s => s.CompetitorRef == pilot).Score
                    .Should().Be(totalsWithout.Single(s => s.CompetitorRef == pilot).Score);
            }

            var ownWith = TaskRound(with).Single(v => v.GroupRef == ids.Own);
            var ownWithout = TaskRound(without).Single(v => v.GroupRef == ids.Own);
            RowsOf(ownWith, [.. ids.Flyers, ids.Other]).Should().Equal(RowsOf(ownWithout, [.. ids.Flyers, ids.Other]));
        });
    }

    [Fact]
    public void A_dummy_never_appears_in_the_standings_and_every_competitor_is_placed()
    {
        Specs(0).Sample(spec =>
        {
            var ids = Ids.For(spec);
            var all = spec with { DummyScored = [.. spec.DummyScored.Select(_ => true)] };

            var scores = Competition(Build(all, ids, Mode.AsDummies)).Scores;

            scores.Select(s => s.CompetitorRef).Should().BeEquivalentTo(ids.Real.Concat(ids.Flyers).Append(ids.Other));
            scores.Should().OnlyContain(s => s.Placing != null && s.Placing >= 1 && s.Placing <= scores.Length);
        });
    }

    [Fact]
    public void The_group_stays_awaiting_while_a_slot_is_unflown_even_if_another_slot_has_two_live_entries()
    {
        var spec = new Spec([300], [200, 0], [true, false], [400, 450], 500);
        var ids = Ids.For(spec);
        var world = Build(spec, ids, Mode.AsDummies);
        Fly(world.Store, world.Entries, world.Id, ids.Short, ids.Other, 250, "Dummy A");

        ShortGroup(TaskRound(world), ids).AwaitingDummy.Should().BeTrue("two entries for Dummy A are still one scored slot of two");
    }

    [Fact]
    public void Placings_rank_only_the_competitors_by_score_as_if_no_dummy_row_existed()
    {
        Specs(0).Sample(spec =>
        {
            var ids = Ids.For(spec);
            var all = spec with { DummyScored = [.. spec.DummyScored.Select(_ => true)] };

            var scores = Competition(Build(all, ids, Mode.AsDummies)).Scores;

            scores.Should().OnlyContain(s => s.Placing == 1 + scores.Count(o => o.Score > s.Score));
        });
    }
}
