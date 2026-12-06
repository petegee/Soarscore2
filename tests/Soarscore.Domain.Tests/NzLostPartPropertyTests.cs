using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// NZ.3.7(a)(ii): a flight is annulled, with no repeat attempt, if the model
/// loses any part during launch or flight. Driven through the public draw,
/// penalty and scoring surface of NZ Classes H, M, M (NDC), N, P and X5J, each
/// of which scores one flight a round, so an annulled flight is a round of 0.
/// </summary>
public class NzLostPartPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private const string LostPart = "lostPart";

    private const string H = "H";
    private const string M = "M";
    private const string MNdc = "M NDC";
    private const string N = "N";
    private const string P = "P";
    private const string X5J = "X5J";

    private static ClassDefinition DefinitionOf(string variant) => variant switch
    {
        H => SeedNzHThermal2M.Definition,
        M => SeedNzMAles200.Definition,
        MNdc => SeedNzMNdc.Definition,
        N => SeedNzNAles123.Definition,
        P => SeedNzPRadian.Definition,
        X5J => SeedX5J.Definition,
        _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, null),
    };

    // Values for the parameters the rules leave open; a group of 2 is the
    // smallest the draw accepts, so every group split below is legal.
    private static readonly Dictionary<string, MeasuredValue> Bindings = new()
    {
        ["roundDuration"] = MeasuredValue.Of(900m),
        ["contestTime"] = MeasuredValue.Of(10800m),
        ["groupSize"] = MeasuredValue.Of(2m),
        ["minRounds"] = MeasuredValue.Of(1m),
        ["minNewGroup"] = MeasuredValue.Of(4m),
    };

    // ------------------------------------------------------------ generators
    //
    // Flights reach 0 s, every class's target and the seconds either side (with
    // fractions that truncate), and well over it; landings reach exactly 0, the
    // spot edges of every class and far outside them. Half are strong flights
    // with a top landing, so an annulled flight usually had points to lose.
    // The other recorded exceptions (damage, touch, motor restart and its run
    // time, airborne at round end, beyond 75 m) are mixed in where the class
    // declares them. Class H entries carry one or two attempts (a repeat).
    // Fields run from 2 to the 65-pilot ceiling in groups from pairs to the
    // whole field; rounds run to each class's maximum, 16 for Class M.

    private sealed record Attempt(decimal Time, decimal Distance, ImmutableArray<bool> Exceptions, decimal RestartRun);

    private sealed record Contest(
        int Field, int GroupSize, ImmutableArray<ImmutableArray<ImmutableArray<Attempt>>> Rounds)
    {
        public ImmutableArray<Attempt> At(Site site) => Rounds[site.Round][site.Pilot];
    }

    /// <summary>One pilot's task-round, both zero-based.</summary>
    private readonly record struct Site(int Round, int Pilot);

    private static readonly Gen<decimal> AnyTime =
        from whole in Gen.OneOf(
            Gen.Int[0, 900].Select(i => (decimal)i),
            Gen.OneOfConst(0m, 1m, 180m, 240m, 299m, 300m, 301m, 360m, 361m, 420m, 480m, 600m, 601m, 660m))
        from hundredths in Gen.OneOf(Gen.Const(0), Gen.Int[1, 99])
        select whole + hundredths / 100m;

    private static readonly Gen<decimal> AnyDistance = Gen.OneOf(
        Gen.Int[0, 2000].Select(i => i / 100m),
        Gen.OneOfConst(0m, 0.5m, 1m, 7m, 10m, 15m, 15.1m, 80m));

    private static readonly Gen<bool> Rarely = Gen.Int[0, 7].Select(i => i == 0);

    private static Gen<Attempt> AnyAttempt =>
        from strong in Gen.Bool
        from time in AnyTime
        from distance in AnyDistance
        from exceptions in Rarely.Array[3]
        from run in Gen.Int[0, 30]
        select strong
            ? new Attempt(300m + time % 120m, 0.5m, [false, false, false], 0m)
            : new Attempt(time, distance, [.. exceptions], Math.Min(run, Math.Floor(time)));

    private static Gen<ImmutableArray<Attempt>> AnyEntry(string variant) =>
        AnyAttempt.Array[1, variant == H ? 2 : 1].Select(a => a.ToImmutableArray());

    private static Gen<int> RoundCount(string variant, int atLeast)
    {
        var maximum = DefinitionOf(variant).Phases[0].Rounds.MaxRounds ?? 16;
        return maximum > 8
            ? Gen.OneOf(Gen.Int[atLeast, 8], Gen.Const(maximum))
            : Gen.Int[atLeast, maximum];
    }

    private static readonly Gen<int> FieldSize = Gen.OneOf(Gen.Int[2, 12], Gen.Int[2, 12], Gen.Const(65));

    private static readonly Gen<int> AnyGroupSize = Gen.OneOf(Gen.Int[2, 8], Gen.Const(65));

    private static Gen<Contest> ContestOf(string variant, int atLeastRounds = 1) =>
        from field in FieldSize
        from groupSize in AnyGroupSize
        from count in RoundCount(variant, atLeastRounds)
        from rounds in AnyEntry(variant).Array[field].Array[count]
        select new Contest(field, groupSize, [.. rounds.Select(r => r.ToImmutableArray())]);

    private static readonly Gen<PenaltyScope> AnyScope =
        Gen.OneOfConst(PenaltyScope.Entry, PenaltyScope.Flight, PenaltyScope.TaskRound);

    // One to six annulled task-rounds anywhere in the contest; one time in
    // eight, a whole round's field loses parts, so no group has a winner.
    private static Gen<(Contest Contest, Dictionary<Site, PenaltyScope> Lost)> ContestWithLostParts(
        string variant, int atLeastRounds = 1) =>
        from contest in ContestOf(variant, atLeastRounds)
        from picks in Gen.Int[0, 15].Select(Gen.Int[0, 64], AnyScope).Array[1, 6]
        from wholeRound in Rarely
        select (contest, LostSites(contest, picks, wholeRound));

    private static Dictionary<Site, PenaltyScope> LostSites(
        Contest contest, (int Round, int Pilot, PenaltyScope Scope)[] picks, bool wholeRound)
    {
        var lost = picks
            .Select(p => (Site: new Site(p.Round % contest.Rounds.Length, p.Pilot % contest.Field), p.Scope))
            .DistinctBy(p => p.Site)
            .ToDictionary(p => p.Site, p => p.Scope);

        if (wholeRound)
        {
            foreach (var pilot in Enumerable.Range(0, contest.Field))
            {
                lost[new Site(picks[0].Round % contest.Rounds.Length, pilot)] = picks[0].Scope;
            }
        }

        return lost;
    }

    // ------------------------------------------------------------ arrangement

    private static ImmutableArray<ImmutableArray<int>> Groups(int field, int size)
    {
        var chunks = Enumerable.Range(0, field).Chunk(size).Select(c => c.ToList()).ToList();
        if (chunks.Count > 1 && chunks[^1].Count < 2)
        {
            chunks[^2].AddRange(chunks[^1]);
            chunks.RemoveAt(chunks.Count - 1);
        }

        return [.. chunks.Select(c => c.ToImmutableArray())];
    }

    private static (Competition Competition, ImmutableArray<CompetitorId> Pilots) Adopt(
        ClassDefinition definition, int field)
    {
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Lost Part Property Comp", "Nowhere",
            new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 6), "1.0.0",
            new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-lost-part",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            },
            Now));

        var pilots = Enumerable.Range(0, field).Select(_ => CompetitorId.New()).ToImmutableArray();
        foreach (var pilot in pilots)
        {
            competition = competition.Apply(competition.RegisterCompetitor(pilot, PersonId.New(), Now).Value);
        }

        foreach (var parameter in definition.Parameters.Where(p => p.DefaultValue is null))
        {
            var bound = competition.BindParameter(parameter.Name, Bindings[parameter.Name], "cd", Now);
            bound.IsSuccess.Should().BeTrue($"{bound.Code} {bound.Message}");
            competition = competition.Apply(bound.Value);
        }

        return (competition, pilots);
    }

    private static readonly string[] ExceptionFlags =
    [
        "damagedAndNotSafelyFlyable", "touchedByCompetitor", "motorRestarted", "airborneAtRoundEnd",
        "landedWithin75m",
    ];

    private static IEnumerable<(string Name, MeasuredValue Value)> Captures(TaskDefinition task, Attempt attempt)
    {
        var declared = task.Metrics.Select(m => m.Name).ToHashSet();
        var timeMetric = declared.Contains("glideTime") ? "glideTime" : "flightTime";
        yield return (timeMetric, MeasuredValue.Of(attempt.Time));
        yield return ("landingDistance", MeasuredValue.Of(attempt.Distance));

        // Only recorded exceptions are captured; an absent flag is compliance.
        var flags = ExceptionFlags.Where(declared.Contains);
        foreach (var (name, raised) in flags.Zip(attempt.Exceptions))
        {
            if (raised)
                yield return (name, MeasuredValue.Of(name != "landedWithin75m"));
        }

        if (declared.Contains("motorRestartRunTime") && attempt.RestartRun > 0m)
            yield return ("motorRestartRunTime", MeasuredValue.Of(attempt.RestartRun));
    }

    private static Entry Flown(Entry entry, TaskDefinition task, ImmutableArray<Attempt> attempts)
    {
        foreach (var (index, attempt) in attempts.Index())
        {
            var sequence = index + 1;
            entry = entry.Apply(new FlightOpened(sequence, Now));
            foreach (var (name, value) in Captures(task, attempt))
            {
                var captured = entry.CaptureMeasurement(sequence, name, value, Now, task.Metrics);
                captured.IsSuccess.Should().BeTrue($"{name}: {captured.Code} {captured.Message}");
                entry = entry.Apply(captured.Value);
            }
        }

        return entry;
    }

    private static Entry WithEntryPenalty(
        Entry entry, ClassDefinition definition, string infraction, PenaltyScope scope, int? sequence)
    {
        var recorded = entry.RecordPenalty(
            new Penalty { InfractionType = infraction, Scope = scope, FlightSequence = sequence },
            definition.Penalties);
        recorded.IsSuccess.Should().BeTrue(
            $"{definition.Name} records {infraction} at {scope} scope: {recorded.Code} {recorded.Message}");
        return entry.Apply(recorded.Value);
    }

    private static Competition WithTaskRoundPenalty(
        Competition competition, string infraction, CompetitorId pilot, TaskRoundCoordinate taskRound)
    {
        var recorded = competition.RecordPenalty(new Penalty
        {
            InfractionType = infraction,
            Scope = PenaltyScope.TaskRound,
            CompetitorRef = pilot,
            TaskRound = taskRound,
            By = "cd",
        });
        recorded.IsSuccess.Should().BeTrue(
            $"{competition.AdoptedRules.Definition.Name} records {infraction} for a task-round: "
            + $"{recorded.Code} {recorded.Message}");
        return competition.Apply(recorded.Value);
    }

    private sealed record Rulings
    {
        public IReadOnlyDictionary<Site, PenaltyScope> Lost { get; init; } = ImmutableDictionary<Site, PenaltyScope>.Empty;

        /// <summary>Task-rounds with no entry at all: the pilot has no result there.</summary>
        public IReadOnlySet<Site> Absent { get; init; } = ImmutableHashSet<Site>.Empty;

        /// <summary>The class's other declared penalties, recorded for a task-round.</summary>
        public IReadOnlyDictionary<Site, string> Other { get; init; } = ImmutableDictionary<Site, string>.Empty;

        public IReadOnlyDictionary<int, decimal> Deductions { get; init; } = ImmutableDictionary<int, decimal>.Empty;
    }

    private static (CompetitionResult Result, ImmutableArray<CompetitorId> Pilots) Score(
        ClassDefinition definition, Contest contest, Rulings rulings)
    {
        var (competition, pilots) = Adopt(definition, contest.Field);
        var groups = Groups(contest.Field, contest.GroupSize);
        var phase = definition.Phases[0];
        var fromCatalogue = phase.Rounds.Kind == CompositionKind.ChooseFromCatalogue;

        var drawn = competition.PrescribeDraw(
            [.. contest.Rounds.Index().Select(r => new PrescribedRound(
                fromCatalogue ? phase.Tasks[r.Index].Code : null,
                [.. groups.Select(g => new PrescribedGroup([.. g.Select(i => pilots[i])]))]))],
            "cd", Now);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code} {drawn.Message}");
        competition = competition.Apply(drawn.Value).Apply(new DrawAccepted(0, Now));

        var entries = new Dictionary<EntryId, Entry>();
        foreach (var round in competition.Phases[0].Rounds.ToList())
        {
            var taskRound = round.TaskRounds[0];
            var task = phase.Tasks.Single(t => t.Code == taskRound.TaskRef);
            var coordinate = new TaskRoundCoordinate(0, round.Ordinal, taskRound.Ordinal);
            foreach (var group in taskRound.Groups)
            {
                foreach (var pilot in group.CompetitorRefs)
                {
                    var site = new Site(round.Ordinal - 1, pilots.IndexOf(pilot));
                    if (rulings.Absent.Contains(site))
                        continue;

                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, pilot, ReflightRole.Original, Now);
                    opened.IsSuccess.Should().BeTrue($"{opened.Code} {opened.Message}");
                    var attempts = contest.At(site);
                    var entry = Flown(Entry.Create(opened.Value), task, attempts);

                    if (rulings.Lost.TryGetValue(site, out var scope))
                    {
                        if (scope == PenaltyScope.TaskRound)
                        {
                            competition = WithTaskRoundPenalty(competition, LostPart, pilot, coordinate);
                        }
                        else
                        {
                            // A flight-scoped record names the first attempt;
                            // in Class H a repeat in the same entry goes with it.
                            entry = WithEntryPenalty(
                                entry, definition, LostPart, scope, scope == PenaltyScope.Flight ? 1 : null);
                        }
                    }

                    if (rulings.Other.TryGetValue(site, out var infraction))
                        competition = WithTaskRoundPenalty(competition, infraction, pilot, coordinate);

                    entries[entry.Id] = entry;
                }
            }
        }

        foreach (var (pilotIndex, points) in rulings.Deductions)
        {
            var recorded = competition.RecordDiscretionaryPenalty(
                pilots[pilotIndex], null, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), "CD ruling", "cd");
            recorded.IsSuccess.Should().BeTrue($"{recorded.Code} {recorded.Message}");
            competition = competition.Apply(recorded.Value);
        }

        var scored = ScoringService.ScoreCompetition(competition, entries);
        scored.IsSuccess.Should().BeTrue($"{scored.Code} {scored.Message}");
        return (scored.Value, pilots);
    }

    /// <summary>What one task-round added to the pilot's running total; none of these classes drops a score.</summary>
    private static decimal Cell((CompetitionResult Result, ImmutableArray<CompetitorId> Pilots) scored, Site site)
    {
        var totals = scored.Result.RoundTotals[scored.Pilots[site.Pilot].ToString()];
        var through = totals.Single(t => t.RoundOrdinal == site.Round + 1).Score;
        var before = totals.SingleOrDefault(t => t.RoundOrdinal == site.Round)?.Score ?? 0m;
        return through - before;
    }

    private static IEnumerable<Site> AllSites(Contest contest) =>
        from round in Enumerable.Range(0, contest.Rounds.Length)
        from pilot in Enumerable.Range(0, contest.Field)
        select new Site(round, pilot);

    // Differences of running totals may disagree in the last decimal place.
    private const decimal Tolerance = 0.000000000000000001m;

    // ------------------------------------------------------------ invariant 1

    [Theory]
    [InlineData(H)]
    [InlineData(M)]
    [InlineData(MNdc)]
    [InlineData(N)]
    [InlineData(P)]
    [InlineData(X5J)]
    public void A_task_round_with_a_lost_part_scores_zero_whatever_the_flight_and_landing(string variant)
    {
        var definition = DefinitionOf(variant);

        ContestWithLostParts(variant).Sample(
            t =>
            {
                var scored = Score(definition, t.Contest, new Rulings { Lost = t.Lost });

                foreach (var (site, scope) in t.Lost)
                {
                    Cell(scored, site).Should().Be(
                        0m, $"NZ.3.7(a)(ii) {variant}, {scope} scope, {site}: {string.Join("; ", t.Contest.At(site))}");
                }
            },
            iter: 100);
    }

    // ------------------------------------------------------------ invariant 2

    [Fact]
    public void In_class_M_a_pilot_zeroed_for_a_lost_part_never_sets_the_groups_1000()
    {
        var definition = SeedNzMAles200.Definition;
        ImmutableArray<Attempt> unbeatable = [new(600m, 0.5m, [false, false, false], 0m)];

        // Two times in three the annulled flight is the best possible one, so
        // it would have taken the 1000 had it stood.
        (from generated in ContestWithLostParts(M)
         from best in Gen.Int[0, 2].Select(i => i > 0)
         select (generated.Contest, generated.Lost, best))
        .Sample(
            t =>
            {
                var contest = t.best
                    ? t.Contest with
                    {
                        Rounds = [.. t.Contest.Rounds.Index().Select(r => r.Item.Index()
                            .Select(p => t.Lost.ContainsKey(new Site(r.Index, p.Index)) ? unbeatable : p.Item)
                            .ToImmutableArray())],
                    }
                    : t.Contest;

                var zeroed = Score(definition, contest, new Rulings { Lost = t.Lost });
                var without = Score(definition, contest, new Rulings { Absent = t.Lost.Keys.ToHashSet() });

                foreach (var site in AllSites(contest))
                {
                    if (t.Lost.ContainsKey(site))
                    {
                        Cell(zeroed, site).Should().Be(0m, $"{site} lost a part");
                    }
                    else
                    {
                        Cell(zeroed, site).Should().BeApproximately(
                            Cell(without, site), Tolerance, $"{site} scores as if the zeroed pilots had no result");
                    }
                }
            },
            iter: 80);
    }

    // ------------------------------------------------------------ invariant 3

    [Theory]
    [InlineData(H)]
    [InlineData(MNdc)]
    [InlineData(N)]
    [InlineData(P)]
    [InlineData(X5J)]
    public void In_a_raw_sum_class_a_lost_part_changes_no_other_pilots_score(string variant)
    {
        var definition = DefinitionOf(variant);

        (from contest in ContestOf(variant)
         from victim in Gen.Int[0, 64]
         from rounds in Gen.Int[0, 15].Select(AnyScope).Array[1, 4]
         select (contest, lost: LostSites(
             contest, [.. rounds.Select(r => (r.Item1, victim, r.Item2))], wholeRound: false)))
        .Sample(
            t =>
            {
                var victim = t.lost.Keys.First().Pilot;
                var zeroed = Score(definition, t.contest, new Rulings { Lost = t.lost });
                var clean = Score(definition, t.contest, new Rulings());

                foreach (var site in t.lost.Keys)
                    Cell(zeroed, site).Should().Be(0m, $"{variant}: {site} lost a part");

                foreach (var pilot in Enumerable.Range(0, t.contest.Field).Where(i => i != victim))
                {
                    zeroed.Result.Scores[zeroed.Pilots[pilot].ToString()].Score.Should().Be(
                        clean.Result.Scores[clean.Pilots[pilot].ToString()].Score,
                        $"{variant}: pilot {pilot} is not the pilot ({victim}) who lost a part");
                }
            },
            iter: 80);
    }

    // ------------------------------------------------------------ invariant 4

    [Theory]
    [InlineData(H)]
    [InlineData(M)]
    [InlineData(MNdc)]
    [InlineData(N)]
    [InlineData(P)]
    [InlineData(X5J)]
    public void With_one_entry_a_lost_part_at_entry_scope_and_at_task_round_scope_gives_the_same_results(string variant)
    {
        var definition = DefinitionOf(variant);

        ContestWithLostParts(variant).Sample(
            t =>
            {
                Rulings At(PenaltyScope scope) => new() { Lost = t.Lost.Keys.ToDictionary(s => s, _ => scope) };

                var onEntry = Score(definition, t.Contest, At(PenaltyScope.Entry));
                var onTaskRound = Score(definition, t.Contest, At(PenaltyScope.TaskRound));

                ShouldMatch(onEntry, onTaskRound, t.Contest, variant);
                foreach (var site in t.Lost.Keys)
                    Cell(onEntry, site).Should().Be(0m, $"{variant}: {site} lost a part");
            },
            iter: 60);
    }

    // ------------------------------------------------------------ invariant 5

    [Theory]
    [InlineData(H)]
    [InlineData(M)]
    [InlineData(MNdc)]
    [InlineData(N)]
    [InlineData(P)]
    [InlineData(X5J)]
    public void A_lost_part_changes_no_other_task_round_of_the_same_pilot(string variant)
    {
        var definition = DefinitionOf(variant);

        (from contest in ContestOf(variant, atLeastRounds: 2)
         from round in Gen.Int[0, 15]
         from pilot in Gen.Int[0, 64]
         from scope in AnyScope
         select (contest, site: new Site(round % contest.Rounds.Length, pilot % contest.Field), scope))
        .Sample(
            t =>
            {
                var zeroed = Score(
                    definition, t.contest,
                    new Rulings { Lost = new Dictionary<Site, PenaltyScope> { [t.site] = t.scope } });
                var clean = Score(definition, t.contest, new Rulings());

                Cell(zeroed, t.site).Should().Be(0m, $"{variant}: {t.site} lost a part ({t.scope} scope)");
                foreach (var other in Enumerable.Range(0, t.contest.Rounds.Length)
                    .Where(r => r != t.site.Round)
                    .Select(r => t.site with { Round = r }))
                {
                    Cell(zeroed, other).Should().BeApproximately(
                        Cell(clean, other), Tolerance, $"{variant}: {other} is not the penalised round");
                }
            },
            iter: 80);
    }

    // ------------------------------------------------------------ invariant 6

    [Theory]
    [InlineData(H)]
    [InlineData(M)]
    [InlineData(MNdc)]
    [InlineData(N)]
    [InlineData(P)]
    [InlineData(X5J)]
    public void With_no_lost_part_recorded_a_contest_scores_as_it_does_without_the_declaration(string variant)
    {
        var definition = DefinitionOf(variant);
        var undeclared = definition with
        {
            Penalties = [.. definition.Penalties.Where(p => p.InfractionType != LostPart)],
        };
        var others = undeclared.Penalties.Select(p => p.InfractionType).ToArray();

        // Missed task-rounds, the class's other penalties and CD deductions
        // (one large enough to reach the zero floor) ride along.
        (from contest in ContestOf(variant)
         from absent in Gen.Int[0, 15].Select(Gen.Int[0, 64]).Array[0, 4]
         from penalised in Gen.Int[0, 15].Select(Gen.Int[0, 64], Gen.Int[0, 7]).Array[0, 4]
         from deducted in Gen.Int[0, 64].Array[0, 3]
         from points in Gen.OneOfConst(100m, 100_000m)
         select (contest, absent, penalised, deducted, points))
        .Sample(
            t =>
            {
                Site Within(int round, int pilot) => new(round % t.contest.Rounds.Length, pilot % t.contest.Field);

                var rulings = new Rulings
                {
                    Absent = t.absent.Select(a => Within(a.Item1, a.Item2)).ToHashSet(),
                    Other = others.Length == 0
                        ? ImmutableDictionary<Site, string>.Empty
                        : t.penalised
                            .Select(p => (Site: Within(p.Item1, p.Item2), Infraction: others[p.Item3 % others.Length]))
                            .DistinctBy(p => p.Site)
                            .ToDictionary(p => p.Site, p => p.Infraction),
                    Deductions = t.deducted
                        .Select(i => i % t.contest.Field)
                        .Distinct()
                        .ToDictionary(i => i, _ => t.points),
                };

                ShouldMatch(
                    Score(definition, t.contest, rulings), Score(undeclared, t.contest, rulings),
                    t.contest, variant);
            },
            iter: 60);
    }

    /// <summary>Two scorings of one contest agree pilot for pilot: totals, round totals, places and flags.</summary>
    private static void ShouldMatch(
        (CompetitionResult Result, ImmutableArray<CompetitorId> Pilots) first,
        (CompetitionResult Result, ImmutableArray<CompetitorId> Pilots) second,
        Contest contest,
        string variant)
    {
        first.Result.Scores.Count.Should().Be(second.Result.Scores.Count);
        foreach (var pilot in Enumerable.Range(0, contest.Field))
        {
            var a = first.Pilots[pilot].ToString();
            var b = second.Pilots[pilot].ToString();
            first.Result.Scores.ContainsKey(a).Should().Be(second.Result.Scores.ContainsKey(b));
            if (!first.Result.Scores.TryGetValue(a, out var score))
                continue;

            var other = second.Result.Scores[b];
            score.Score.Should().Be(other.Score, $"{variant}: pilot {pilot}");
            score.PreDropScore.Should().Be(other.PreDropScore, $"{variant}: pilot {pilot}");
            score.Disqualified.Should().Be(other.Disqualified, $"{variant}: pilot {pilot}");
            first.Result.Placings.GetValueOrDefault(a).Should().Be(
                second.Result.Placings.GetValueOrDefault(b), $"{variant}: pilot {pilot}");
            first.Result.RoundTotals.GetValueOrDefault(a, []).Should().Equal(
                second.Result.RoundTotals.GetValueOrDefault(b, []), $"{variant}: pilot {pilot}");
        }
    }
}
