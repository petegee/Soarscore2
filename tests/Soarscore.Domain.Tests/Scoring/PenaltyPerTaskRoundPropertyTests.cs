using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests.Scoring;

/// <summary>
/// <para>Aggregate-stage penalties resolve once per attempt key: the task-round a record names
/// plus its flight number, an absent number being its own key. Every property records through
/// <see cref="Competition.RecordPenalty"/> and reads the deduction back from
/// <see cref="ScoringService.ScoreCompetition"/> as the total without the records less the total
/// with them.</para>
/// <para>The class is synthetic (NFR-1): a rate-1 task with no normalisation, so totals are plain
/// arithmetic. Generators produce one pilot, small fields and the ceiling of 65 pilots by 16
/// rounds; one to three task-rounds per round; records with and without flight numbers, at both
/// scopes, several per key, on flown and unflown task-rounds.</para>
/// </summary>
public class PenaltyPerTaskRoundPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [new() { Name = "value", Kind = MeasuredKind.Number }];

    private static PenaltyDefinition Deduct(
        string infractionType,
        decimal points,
        PenaltyAccrual accrual = PenaltyAccrual.OncePerAttempt,
        decimal? max = null,
        ImmutableArray<string> exclusionGroups = default) => new()
        {
            InfractionType = infractionType,
            Accrual = accrual,
            MaxDeduction = max,
            ExclusionGroups = exclusionGroups.IsDefault ? [] : exclusionGroups,
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points)],
        };

    // Declaration order matters: tieEarly and tieLate tie at 300 in gT, and tieEarly is declared
    // first. tieEarly also sits in gO, where bigO outranks it.
    private static readonly ImmutableArray<PenaltyDefinition> Definitions =
    [
        Deduct("object", 300m, exclusionGroups: ["contact"]),
        Deduct("person", 1000m, exclusionGroups: ["contact"]),
        Deduct("tieEarly", 300m, exclusionGroups: ["gT", "gO"]),
        Deduct("tieLate", 300m, exclusionGroups: ["gT"]),
        Deduct("bigO", 500m, exclusionGroups: ["gO"]),
        Deduct("crossing", 100m, PenaltyAccrual.PerOccurrence, max: 1000m),
        Deduct("launch", 50m, PenaltyAccrual.PerOccurrence),
        Deduct("winch", 1000m),
        new() { InfractionType = "dsq", Effects = [new PenaltyEffectSpec(PenaltyEffect.Disqualify)] },
        new()
        {
            InfractionType = "misconduct",
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 500m), new PenaltyEffectSpec(PenaltyEffect.Disqualify)],
        },
        new() { InfractionType = "zeroOnly", Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight)] },
        new()
        {
            InfractionType = "zeroAndDeduct",
            Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight), new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000m)],
        },
    ];

    private static readonly string[] PointsInfractions =
        ["object", "person", "tieEarly", "tieLate", "bigO", "crossing", "launch", "winch", "misconduct"];

    // ================================================================ generators

    private sealed record Shape(int Pilots, int Rounds, int TasksPerRound);

    /// <summary>One attempt key for one pilot, addressed by indices into the drawn field.</summary>
    private sealed record Key(int Pilot, int Round, int Task, int? Flight);

    private sealed record Rec(Key Key, string Infraction, PenaltyScope Scope = PenaltyScope.Competition);

    private static readonly Gen<Shape> AnyShape = Gen.Frequency(
        (4, from pilots in Gen.Const(1)
            from rounds in Gen.Int[1, 4]
            from tasks in Gen.Int[1, 3]
            select new Shape(pilots, rounds, tasks)),
        (25, from pilots in Gen.Int[2, 4]
             from rounds in Gen.Int[1, 4]
             from tasks in Gen.Int[1, 3]
             select new Shape(pilots, rounds, tasks)),
        (1, Gen.Const(new Shape(65, 16, 3))));

    private static readonly Gen<int?> AnyFlight = Gen.Frequency(
        (3, Gen.Const((int?)null)),
        (2, Gen.Int[1, 3].Select(i => (int?)i)));

    private static Gen<Key> KeyIn(Shape shape) =>
        from pilot in Gen.Int[0, shape.Pilots - 1]
        from round in Gen.Int[0, shape.Rounds - 1]
        from task in Gen.Int[0, shape.TasksPerRound - 1]
        from flight in AnyFlight
        select new Key(pilot, round, task, flight);

    private static readonly Gen<PenaltyScope> AnyScope = Gen.OneOfConst(PenaltyScope.TaskRound, PenaltyScope.Competition);

    // A few keys, each hit by several records, so that both "same key twice" and "same
    // infraction under two keys" are common.
    private static Gen<Rec[]> RecordsIn(Shape shape, Gen<string> infraction) =>
        from keys in KeyIn(shape).Array[1, 5]
        from records in (
            from key in Gen.OneOfConst(keys)
            from type in infraction
            from scope in AnyScope
            select new Rec(key, type, scope)).Array[1, 12]
        select records;

    private static Gen<(Shape Shape, Rec[] Records)> Scenario(params string[] infractions) =>
        from shape in AnyShape
        from records in RecordsIn(shape, Gen.OneOfConst(infractions))
        select (shape, records);

    // ================================================================ properties

    [Fact]
    public void Aggregate_deduction_is_the_sum_over_attempt_keys_of_each_key_resolved_on_its_own()
    {
        Scenario(PointsInfractions).Sample(t =>
        {
            var field = BuildField(t.Shape);
            var all = Deductions(field, t.Records);

            var alone = t.Records.GroupBy(r => r.Key).Select(g => (g.Key.Pilot, Deductions: Deductions(field, [.. g]))).ToArray();

            foreach (var pilot in Enumerable.Range(0, t.Shape.Pilots))
            {
                all[pilot].Should().Be(alone.Where(a => a.Pilot == pilot).Sum(a => a.Deductions[pilot]));
            }
        }, iter: 60);
    }

    [Fact]
    public void A_once_per_attempt_penalty_is_charged_once_per_key_however_many_records()
    {
        Scenario("winch").Sample(t =>
        {
            var deductions = Deductions(BuildField(t.Shape), t.Records);

            foreach (var pilot in Enumerable.Range(0, t.Shape.Pilots))
            {
                deductions[pilot].Should().Be(1000m * DistinctKeys(t.Records, pilot));
            }
        });
    }

    [Fact]
    public void Within_a_key_only_the_largest_of_an_exclusion_group_is_charged_and_suppression_does_not_cross_keys()
    {
        Scenario("object", "person", "tieEarly", "tieLate", "bigO").Sample(t =>
        {
            var deductions = Deductions(BuildField(t.Shape), t.Records);

            foreach (var pilot in Enumerable.Range(0, t.Shape.Pilots))
            {
                var expected = t.Records.Where(r => r.Key.Pilot == pilot)
                    .GroupBy(r => r.Key)
                    .Sum(g => ExcludedKeyCost(g.Select(r => r.Infraction).ToHashSet()));
                deductions[pilot].Should().Be(expected);
            }
        });
    }

    [Fact]
    public void A_tie_in_an_exclusion_group_goes_to_the_earlier_declared_definition_in_every_key()
    {
        // tieEarly takes gT from tieLate but loses gO to bigO, so a key holding all three charges
        // 500; had the tie gone to tieLate it would charge 800.
        (from shape in AnyShape
         from keys in KeyIn(shape).Array[2, 5]
         select (shape, keys: keys.Distinct().ToArray()))
        .Sample(t =>
        {
            Rec[] records = [.. t.keys.SelectMany(k => new[] { new Rec(k, "tieLate"), new Rec(k, "bigO"), new Rec(k, "tieEarly") })];

            var deductions = Deductions(BuildField(t.shape), records);

            foreach (var pilot in Enumerable.Range(0, t.shape.Pilots))
            {
                deductions[pilot].Should().Be(500m * DistinctKeys(records, pilot));
            }
        });
    }

    [Fact]
    public void Max_deduction_caps_each_key_separately()
    {
        (from shape in AnyShape
         from counts in (
             from key in KeyIn(shape)
             from count in Gen.Frequency((2, Gen.Int[1, 9]), (1, Gen.Int[10, 11]), (1, Gen.Int[12, 25]))
             select (key, count)).Array[1, 4]
         select (shape, counts))
        .Sample(t =>
        {
            Rec[] records = [.. t.counts.SelectMany(c => Enumerable.Repeat(new Rec(c.key, "crossing"), c.count))];

            var deductions = Deductions(BuildField(t.shape), records);

            foreach (var pilot in Enumerable.Range(0, t.shape.Pilots))
            {
                var expected = records.Where(r => r.Key.Pilot == pilot)
                    .GroupBy(r => r.Key)
                    .Sum(g => Math.Min(100m * g.Count(), 1000m));
                deductions[pilot].Should().Be(expected);
            }
        });
    }

    [Fact]
    public void A_per_occurrence_penalty_with_no_cap_or_group_costs_points_times_records_however_they_spread_over_keys()
    {
        Scenario("launch").Sample(t =>
        {
            var deductions = Deductions(BuildField(t.Shape), t.Records);

            foreach (var pilot in Enumerable.Range(0, t.Shape.Pilots))
            {
                deductions[pilot].Should().Be(50m * t.Records.Count(r => r.Key.Pilot == pilot));
            }
        });
    }

    [Fact]
    public void Task_round_and_competition_scoped_records_with_the_same_coordinates_share_a_key()
    {
        (from shape in AnyShape
         from keys in KeyIn(shape).Array[2, 5]
         select (shape, keys: keys.Distinct().ToArray()))
        .Sample(t =>
        {
            Rec[] records =
            [
                .. t.keys.SelectMany(k => new[]
                {
                    new Rec(k, "winch", PenaltyScope.TaskRound),
                    new Rec(k, "winch", PenaltyScope.Competition),
                }),
            ];

            var deductions = Deductions(BuildField(t.shape), records);

            foreach (var pilot in Enumerable.Range(0, t.shape.Pilots))
            {
                deductions[pilot].Should().Be(1000m * DistinctKeys(records, pilot));
            }
        });
    }

    [Fact]
    public void Task_rounds_of_one_round_are_different_keys()
    {
        (from tasks in Gen.Int[2, 3]
         from pilots in Gen.Int[1, 4]
         from rounds in Gen.Int[1, 3]
         from round in Gen.Int[0, rounds - 1]
         from pilot in Gen.Int[0, pilots - 1]
         from flight in AnyFlight
         select (shape: new Shape(pilots, rounds, tasks), round, pilot, flight))
        .Sample(t =>
        {
            Rec[] records = [.. Enumerable.Range(0, t.shape.TasksPerRound)
                .Select(task => new Rec(new Key(t.pilot, t.round, task, t.flight), "winch"))];

            var deductions = Deductions(BuildField(t.shape), records);

            deductions[t.pilot].Should().Be(1000m * t.shape.TasksPerRound);
        });
    }

    [Fact]
    public void One_competitors_records_never_change_anothers_deduction()
    {
        (from shape in AnyShape
         from records in RecordsIn(shape, Gen.Const("winch"))
         from extra in RecordsIn(shape, Gen.Const("winch"))
         select (shape, records: records.Concat(extra).ToArray()))
        .Sample(t =>
        {
            var field = BuildField(t.shape);
            var all = Deductions(field, t.records);

            foreach (var pilot in t.records.Select(r => r.Key.Pilot).Distinct())
            {
                var own = Deductions(field, [.. t.records.Where(r => r.Key.Pilot == pilot)]);

                all[pilot].Should().Be(own[pilot]);
                all[pilot].Should().Be(1000m * DistinctKeys(t.records, pilot));
            }

            foreach (var untouched in Enumerable.Range(0, t.shape.Pilots).Except(t.records.Select(r => r.Key.Pilot)))
            {
                all[untouched].Should().Be(0m);
            }
        }, iter: 50);
    }

    [Fact]
    public void The_deduction_does_not_depend_on_the_order_of_recording()
    {
        (from scenario in Scenario("object", "person", "crossing")
         from shuffled in Gen.Shuffle(scenario.Records.ToArray())
         select (scenario.Shape, scenario.Records, shuffled))
        .Sample(t =>
        {
            var field = BuildField(t.Shape);
            var inOrder = Deductions(field, t.Records);
            var reordered = Deductions(field, t.shuffled);

            foreach (var pilot in Enumerable.Range(0, t.Shape.Pilots))
            {
                var expected = t.Records.Where(r => r.Key.Pilot == pilot)
                    .GroupBy(r => r.Key)
                    .Sum(g => ContactCost(g.Select(r => r.Infraction).ToHashSet())
                        + Math.Min(100m * g.Count(r => r.Infraction == "crossing"), 1000m));
                inOrder[pilot].Should().Be(expected);
                reordered[pilot].Should().Be(expected);
            }
        });
    }

    private enum Fate { Scored, Unscored, Annulled }

    [Fact]
    public void The_deduction_is_the_same_whether_the_named_task_round_is_scored_unscored_annulled_or_dropped()
    {
        // The class drops each pilot's worst round. One task-round, chosen at random, is always
        // flown so every pilot holds a result.
        var scoredAndDropped = false;

        (from pilots in Gen.Int[1, 4]
         from rounds in Gen.Int[2, 5]
         from tasks in Gen.Int[1, 2]
         from fates in Gen.OneOfConst(Fate.Scored, Fate.Unscored, Fate.Annulled).Array[rounds * tasks]
         from flown in Gen.Int[0, (rounds * tasks) - 1]
         let shape = new Shape(pilots, rounds, tasks)
         from records in RecordsIn(shape, Gen.Const("winch"))
         select (shape, fates, flown, records))
        .Sample(t =>
        {
            var drops = (ImmutableArray<DropPolicy>)[new DropPolicy
            {
                Dimension = DropDimension.ByRound,
                DropCount = 1,
                ApplyWhenRoundsCompletedAtLeast = 1,
            }];
            var field = BuildField(
                t.shape,
                (r, task) =>
                {
                    var cell = (r * t.shape.TasksPerRound) + task;
                    return cell == t.flown ? Fate.Scored : t.fates[cell];
                },
                drops);

            var clean = Score(field.Competition, field);
            var penalised = Score(Record(field, t.records), field);

            foreach (var pilot in Enumerable.Range(0, t.shape.Pilots))
            {
                var row = field.Pilots[pilot].ToString();
                var expected = 1000m * DistinctKeys(t.records, pilot);
                (clean.Scores[row].Score - penalised.Scores[row].Score).Should().Be(expected);
                (clean.Scores[row].PreDropScore - penalised.Scores[row].PreDropScore).Should().Be(expected);
                scoredAndDropped |= clean.Scores[row].PreDropScore > clean.Scores[row].Score;
            }
        }, threads: 1);

        // Some generated case must really have dropped a flown round.
        scoredAndDropped.Should().BeTrue();
    }

    [Fact]
    public void A_competitor_is_disqualified_exactly_when_a_recorded_declared_penalty_disqualifies()
    {
        (from shape in AnyShape
         from records in RecordsIn(shape, Gen.OneOfConst("dsq", "misconduct", "winch", "launch"))
         from unanchored in Gen.Int[0, shape.Pilots - 1].Array[0, 2]
         select (shape, records, unanchored))
        .Sample(t =>
        {
            var field = BuildField(t.shape);
            var competition = Record(field, t.records);
            foreach (var pilot in t.unanchored)
            {
                competition = Decide(competition, Declared("dsq", field.Pilots[pilot], PenaltyScope.Competition, null, null));
            }

            var result = Score(competition, field);

            foreach (var pilot in Enumerable.Range(0, t.shape.Pilots))
            {
                var expected = t.unanchored.Contains(pilot)
                    || t.records.Any(r => r.Key.Pilot == pilot && r.Infraction is "dsq" or "misconduct");
                result.Scores[field.Pilots[pilot].ToString()].Disqualified.Should().Be(expected);
            }
        });
    }

    [Fact]
    public void The_discretionary_deduction_is_the_sum_of_the_discretionary_points_whatever_their_task_rounds()
    {
        (from shape in AnyShape
         from records in (
             from key in KeyIn(shape)
             from anchored in Gen.Bool
             from points in Gen.Int[1, 500]
             select (key, anchored, points)).Array[1, 8]
         select (shape, records))
        .Sample(t =>
        {
            var field = BuildField(t.shape);
            var competition = field.Competition;
            foreach (var (key, anchored, points) in t.records)
            {
                var decided = competition.RecordDiscretionaryPenalty(
                    field.Pilots[key.Pilot],
                    anchored ? Coordinate(key) : null,
                    new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points),
                    "conduct at the launch point",
                    null);
                decided.IsSuccess.Should().BeTrue(decided.Code);
                competition = competition.Apply(decided.Value);
            }

            var clean = Score(field.Competition, field);
            var penalised = Score(competition, field);

            foreach (var pilot in Enumerable.Range(0, t.shape.Pilots))
            {
                var row = field.Pilots[pilot].ToString();
                (clean.Scores[row].Score - penalised.Scores[row].Score)
                    .Should().Be(t.records.Where(r => r.key.Pilot == pilot).Sum(r => (decimal)r.points));
            }
        });
    }

    // ================================================================ refusals

    [Fact]
    public void A_points_penalty_without_a_task_round_is_refused_at_either_scope()
    {
        var field = BuildField(new Shape(1, 1, 1));

        (from infraction in Gen.OneOfConst([.. Definitions.Select(d => d.InfractionType)])
         from scope in AnyScope
         from anchored in Gen.Bool
         select (infraction, scope, anchored))
        .Sample(t =>
        {
            var effects = Definitions.Single(d => d.InfractionType == t.infraction).Effects;
            var zeroes = effects.Any(e => e.Effect is PenaltyEffect.ZeroFlight);
            var deducts = effects.Any(e => e.Effect is PenaltyEffect.DeductPoints);
            var coordinate = t.anchored ? new TaskRoundCoordinate(0, 1, 1) : null;

            var result = field.Competition.RecordPenalty(Declared(t.infraction, field.Pilots[0], t.scope, coordinate, null));

            if (!t.anchored && zeroes)
            {
                result.Code.Should().Be("recordPenalty.zeroEffectRequiresTaskRound");
            }
            else if (!t.anchored && deducts)
            {
                result.Code.Should().Be("recordPenalty.deductionRequiresTaskRound");
            }
            else
            {
                result.IsSuccess.Should().BeTrue(result.Code);
            }
        });
    }

    [Fact]
    public void Scoring_refuses_a_points_record_with_no_task_round()
    {
        // Such a record cannot be decided, so it is folded straight onto the competition as an
        // event already in the log, among well-formed ones.
        (from shape in AnyShape
         from records in RecordsIn(shape, Gen.Const("winch"))
         from infraction in Gen.OneOfConst(PointsInfractions)
         from scope in AnyScope
         from pilot in Gen.Int[0, shape.Pilots - 1]
         from before in Gen.Bool
         select (shape, records, infraction, scope, pilot, before))
        .Sample(t =>
        {
            var field = BuildField(t.shape);
            var unanchored = new Competitions.PenaltyRecorded(Declared(t.infraction, field.Pilots[t.pilot], t.scope, null, null));
            var competition = t.before
                ? Record(field with { Competition = field.Competition.Apply(unanchored) }, t.records)
                : Record(field, t.records).Apply(unanchored);

            var result = ScoringService.ScoreCompetition(competition, field.Entries);

            result.IsFailure.Should().BeTrue();
            result.Code.Should().Be("score.deductionUnanchored");
        }, iter: 50);
    }

    [Fact]
    public void A_flight_number_below_one_is_refused_and_one_or_more_is_recorded_unchecked_against_flights()
    {
        // The field's task-rounds hold at most one flown flight, so most accepted numbers name no
        // captured flight.
        var field = BuildField(new Shape(1, 2, 1));

        (from flight in Gen.Frequency((3, Gen.Int[-3, 3]), (1, Gen.Int[int.MinValue, -4]), (1, Gen.Int[4, 99]))
         from infraction in Gen.OneOfConst("object", "launch", "dsq", "misconduct")
         from scope in AnyScope
         from round in Gen.Int[1, 2]
         select (flight, infraction, scope, round))
        .Sample(t =>
        {
            var result = field.Competition.RecordPenalty(Declared(
                t.infraction, field.Pilots[0], t.scope, new TaskRoundCoordinate(0, t.round, 1), t.flight));

            if (t.flight < 1)
            {
                result.IsFailure.Should().BeTrue();
                result.Code.Should().Be("recordPenalty.flightSequenceInvalid");
            }
            else
            {
                result.IsSuccess.Should().BeTrue(result.Code);
                result.Value.Penalty.FlightSequence.Should().Be(t.flight);
            }
        });
    }

    [Fact]
    public void A_flight_number_with_no_task_round_is_refused()
    {
        var field = BuildField(new Shape(1, 1, 1));

        (from flight in Gen.Int[1, 99]
         from scope in AnyScope
         select (flight, scope))
        .Sample(t =>
        {
            var result = field.Competition.RecordPenalty(Declared("dsq", field.Pilots[0], t.scope, null, t.flight));

            result.IsFailure.Should().BeTrue();
            result.Code.Should().Be("recordPenalty.flightSequenceRequiresTaskRound");
        });
    }

    // ================================================================ oracles

    private static int DistinctKeys(IEnumerable<Rec> records, int pilot) =>
        records.Where(r => r.Key.Pilot == pilot).Select(r => r.Key).Distinct().Count();

    private static decimal ContactCost(HashSet<string> recorded)
    {
        if (recorded.Contains("person"))
        {
            return 1000m;
        }

        return recorded.Contains("object") ? 300m : 0m;
    }

    // What one key costs, by hand: bigO outranks tieEarly in gO, so tieEarly is never charged
    // beside it; tieEarly takes gT from tieLate whether or not it survives gO.
    private static decimal ExcludedKeyCost(HashSet<string> recorded)
    {
        var early = recorded.Contains("tieEarly");
        var late = recorded.Contains("tieLate");
        var big = recorded.Contains("bigO");
        var tieGroups = (early, late, big) switch
        {
            (false, false, false) => 0m,
            (_, _, false) => 300m,
            (false, true, true) => 800m,
            _ => 500m,
        };
        return ContactCost(recorded) + tieGroups;
    }

    // ================================================================ fixture

    private sealed record Field(Competition Competition, Dictionary<EntryId, Entry> Entries, CompetitorId[] Pilots);

    private static ClassDefinition MakeClass(int tasks, ImmutableArray<DropPolicy> drops) => new()
    {
        Name = "Synthetic",
        Version = "1.0",
        Reflight = new ReflightRule
        {
            EntitledScores = ReflightSelection.Replacement,
            OthersScore = ReflightSelection.BetterOf,
        },
        Penalties = Definitions,
        Phases =
        [
            new PhaseDefinition
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Rounds = new RoundComposition { Kind = CompositionKind.FixedSequence, TasksPerRound = tasks },
                Validity = new ValidityRule { MinRounds = 1 },
                Drops = drops,
                Tasks =
                [
                    .. Enumerable.Range(1, tasks).Select(i => new TaskDefinition
                    {
                        Code = $"T{i}",
                        Name = $"Task {i}",
                        Metrics = MetricDefs,
                        Flights = new LastFlight(),
                        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
                        Score = [new RateTerm { MetricRef = "value", Rate = 1 }],
                    }),
                ],
            },
        ],
    };

    /// <summary>
    /// A drawn and accepted competition. Flown task-rounds are completed. Without
    /// <paramref name="fate"/> the first task-round is flown and every other is unscored.
    /// </summary>
    private static Field BuildField(
        Shape shape, Func<int, int, Fate>? fate = null, ImmutableArray<DropPolicy> drops = default)
    {
        var definition = MakeClass(shape.TasksPerRound, drops.IsDefault ? [] : drops);
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Per Task-round Penalty Test", "Nowhere",
            new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 7),
            "1.0.0", new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-synthetic",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            }, Now));

        var pilots = Enumerable.Range(0, shape.Pilots).Select(_ => CompetitorId.New()).ToArray();
        foreach (var pilot in pilots)
        {
            competition = competition.Apply(competition.RegisterCompetitor(pilot, PersonId.New(), Now).Value);
        }

        var drawn = competition.DrawPhase(shape.Rounds, [], Now);
        drawn.IsSuccess.Should().BeTrue(drawn.Code);
        competition = competition.Apply(drawn.Value);
        competition = competition.Apply(new DrawAccepted(0, Now));

        var rounds = competition.Phases[0].Rounds;
        rounds.Length.Should().Be(shape.Rounds);
        rounds.Should().OnlyContain(r => r.TaskRounds.Length == shape.TasksPerRound);

        fate ??= (round, task) => round == 0 && task == 0 ? Fate.Scored : Fate.Unscored;
        var entries = new Dictionary<EntryId, Entry>();
        var flown = new List<(int Round, int TaskRound)>();
        var annulled = new List<(int Round, int TaskRound)>();
        foreach (var (roundIndex, round) in rounds.Index())
        {
            foreach (var (taskIndex, taskRound) in round.TaskRounds.Index())
            {
                var outcome = fate(roundIndex, taskIndex);
                if (outcome == Fate.Annulled)
                {
                    annulled.Add((round.Ordinal, taskRound.Ordinal));
                }

                if (outcome == Fate.Unscored)
                {
                    continue;
                }

                if (outcome == Fate.Scored)
                {
                    flown.Add((round.Ordinal, taskRound.Ordinal));
                }

                foreach (var group in taskRound.Groups)
                {
                    foreach (var pilot in group.CompetitorRefs)
                    {
                        var opened = competition.OpenEntry(
                            EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, pilot, ReflightRole.Original, Now);
                        opened.IsSuccess.Should().BeTrue(opened.Code);
                        var entry = Entry.Create(opened.Value).Apply(new FlightOpened(1, Now));
                        var value = (100m * (roundIndex + 1)) + (10m * taskIndex) + Array.IndexOf(pilots, pilot);
                        var captured = entry.CaptureMeasurement(1, "value", MeasuredValue.Of(value), Now, MetricDefs);
                        entries[entry.Id] = entry.Apply(captured.Value);
                    }
                }
            }
        }

        foreach (var (round, taskRound) in flown)
        {
            var decided = competition.CompleteTaskRound(0, round, taskRound, Now);
            decided.IsSuccess.Should().BeTrue(decided.Code);
            competition = competition.Apply(decided.Value);
        }

        foreach (var (round, taskRound) in annulled)
        {
            var decided = competition.AnnulTaskRound(0, round, taskRound, "Winch failure", Now);
            decided.IsSuccess.Should().BeTrue(decided.Code);
            competition = competition.Apply(decided.Value);
        }

        return new Field(competition, entries, pilots);
    }

    private static TaskRoundCoordinate Coordinate(Key key) => new(0, key.Round + 1, key.Task + 1);

    private static Penalty Declared(
        string infraction, CompetitorId pilot, PenaltyScope scope, TaskRoundCoordinate? taskRound, int? flight) => new()
        {
            InfractionType = infraction,
            Scope = scope,
            CompetitorRef = pilot,
            TaskRound = taskRound,
            FlightSequence = flight,
        };

    private static Competition Decide(Competition competition, Penalty penalty)
    {
        var decided = competition.RecordPenalty(penalty);
        decided.IsSuccess.Should().BeTrue($"{decided.Code} {decided.Message}");
        return competition.Apply(decided.Value);
    }

    private static Competition Record(Field field, IEnumerable<Rec> records) =>
        records.Aggregate(field.Competition, (competition, r) => Decide(
            competition, Declared(r.Infraction, field.Pilots[r.Key.Pilot], r.Scope, Coordinate(r.Key), r.Key.Flight)));

    private static CompetitionResult Score(Competition competition, Field field)
    {
        var result = ScoringService.ScoreCompetition(competition, field.Entries);
        result.IsSuccess.Should().BeTrue($"{result.Code} {result.Message}");
        return result.Value;
    }

    /// <summary>Each pilot's deduction, by pilot index: the total without the records less the total with them.</summary>
    private static decimal[] Deductions(Field field, IReadOnlyCollection<Rec> records)
    {
        var clean = Score(field.Competition, field);
        var penalised = Score(Record(field, records), field);
        return [.. field.Pilots.Select(p => clean.Scores[p.ToString()].Score - penalised.Scores[p.ToString()].Score)];
    }
}
