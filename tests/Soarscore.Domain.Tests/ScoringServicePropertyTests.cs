using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>ScoringService's orchestration invariants (fold-order independence, purity)
/// on a minimal synthetic class.</summary>
public class ScoringServicePropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);

    private static readonly string[] MetricNames = ["alpha", "bravo", "charlie", "delta"];

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [.. MetricNames.Select(n => new MetricDefinition { Name = n, Kind = MeasuredKind.Number })];

    // Rate 1 per metric: raw is the sum of captured values, so a fold-order bug shows directly.
    private static readonly ImmutableArray<ScoreTerm> ScoreTerms =
        [.. MetricNames.Select<string, ScoreTerm>(n => new RateTerm { MetricRef = n, Rate = 1 })];

    private static TaskDefinition MakeTask() => new()
    {
        Code = "T",
        Name = "Test task",
        Metrics = MetricDefs,
        Flights = new LastFlight(),
        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Score = ScoreTerms,
    };

    private static ClassDefinition MakeClassDefinition(TaskDefinition task) => new()
    {
        Name = "Synthetic",
        Version = "1.0",
        Reflight = new ReflightRule
        {
            EntitledScores = ReflightSelection.Replacement,
            OthersScore = ReflightSelection.BetterOf,
        },
        Phases =
        [
            new PhaseDefinition
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new ValidityRule { MinRounds = 1 },
                Tasks = [task],
            },
        ],
    };

    private static readonly IReadOnlyDictionary<string, MeasuredValue> EmptyBindings =
        new Dictionary<string, MeasuredValue>();

    private static Entry OpenSampleEntry(CompetitorId competitorRef, GroupId groupRef) =>
        Entry.Create(new EntryOpened(
            EntryId.New(),
            CompetitionId.New(), 0, 1, 1,
            groupRef, competitorRef, ReflightRole.Original, Now));

    private static decimal ValueFor(string metric) => (Array.IndexOf(MetricNames, metric) + 1) * 10m;

    // ============================================================ invariant 2

    /// <summary>Folding the same measurements in any order yields an identical GroupResult.</summary>
    [Fact]
    public void Scoring_is_order_invariant_over_distinct_metrics()
    {
        (from permutationA in Gen.Shuffle(MetricNames)
         from permutationB in Gen.Shuffle(MetricNames)
         select (permutationA, permutationB))
        .Sample(t =>
        {
            var resultA = ScoreWithCaptureOrder(t.permutationA);
            var resultB = ScoreWithCaptureOrder(t.permutationB);

            resultA.State.Should().Be(resultB.State);
            resultA.RawScore.Should().Be(resultB.RawScore);
        });
    }

    private static TaskResult ScoreWithCaptureOrder(string[] captureOrder)
    {
        var groupRef = GroupId.New();
        var competitorRef = CompetitorId.New();

        var entry = OpenSampleEntry(competitorRef, groupRef)
            .Apply(new FlightOpened(1, Now));

        foreach (var metric in captureOrder)
        {
            var captured = entry.CaptureMeasurement(1, metric, MeasuredValue.Of(ValueFor(metric)), Now, MetricDefs);
            captured.IsSuccess.Should().BeTrue();
            entry = entry.Apply(captured.Value);
        }

        var task = MakeTask();
        var classDef = MakeClassDefinition(task);
        var entries = ImmutableDictionary<string, Entry>.Empty.Add(competitorRef.ToString(), entry);

        var group = ScoringService.ScoreGroup(groupRef.ToString(), task, classDef, entries, EmptyBindings);
        return group.Results[competitorRef.ToString()];
    }

    // ============================================================ invariant 3

    /// <summary>Scoring is pure: the same competition and entries give equal results, so
    /// derived-on-read leaderboards cannot drift.</summary>
    [Fact]
    public void Scoring_is_a_pure_function()
    {
        (from fieldSize in Gen.Int[1, 8]
         from rounds in Gen.Int[1, 2]
         select (fieldSize, rounds))
        .Sample(t =>
        {
            var (competition, entries) = BuildScoredCompetition(t.fieldSize, t.rounds);

            var first = ScoringService.ScoreCompetition(competition, entries);
            var second = ScoringService.ScoreCompetition(competition, entries);

            first.IsSuccess.Should().BeTrue();
            second.IsSuccess.Should().BeTrue();
            second.Value.Scores.Should().BeEquivalentTo(first.Value.Scores);
            second.Value.Placings.Should().BeEquivalentTo(first.Value.Placings);
        });
    }

    private static (Competition Competition, Dictionary<EntryId, Entry> Entries) BuildScoredCompetition(
        int fieldSize, int rounds)
    {
        var task = MakeTask();
        var classDefinition = MakeClassDefinition(task);

        var adoptedRules = new AdoptedRules
        {
            Definition = classDefinition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = classDefinition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Purity Test Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);

        foreach (var _ in Enumerable.Range(0, fieldSize))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
        }

        // task.Group is null (whole-field, one group), so DrawPhase needs no
        // parameter binding — see Competition.DrawPhase's minPerGroup default.
        var drawn = competition.DrawPhase(rounds, [], Now);
        drawn.IsSuccess.Should().BeTrue();
        competition = competition.Apply(drawn.Value);
        // Entries open only against an accepted draw (D4) — arrangement here.
        competition = competition.Apply(new DrawAccepted(0, Now));

        var entries = new Dictionary<EntryId, Entry>();

        foreach (var round in competition.Phases[0].Rounds)
        {
            var taskRound = round.TaskRounds[0];
            foreach (var group in taskRound.Groups)
            {
                foreach (var competitorRef in group.CompetitorRefs)
                {
                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, competitorRef, ReflightRole.Original, Now);
                    opened.IsSuccess.Should().BeTrue();

                    var entry = Entry.Create(opened.Value).Apply(new FlightOpened(1, Now));

                    foreach (var metric in MetricNames)
                    {
                        var captured = entry.CaptureMeasurement(1, metric, MeasuredValue.Of(ValueFor(metric)), Now, MetricDefs);
                        entry = entry.Apply(captured.Value);
                    }

                    entries[entry.Id] = entry;
                }
            }
        }

        return (competition, entries);
    }

    // ============================================================ aggregate penalties
    // An aggregate penalty lands on its subject alone, not on the whole field.

    private static readonly ImmutableArray<PenaltyDefinition> AggregatePenaltyDefs =
    [
        new() { InfractionType = "safetyZone", Effects = [new(PenaltyEffect.DeductPoints, 300)] },
        new() { InfractionType = "disqualify", Effects = [new(PenaltyEffect.Disqualify)] },
    ];

    private static readonly Gen<(string InfractionType, int SubjectIndex)> AggregatePenaltyFactGen =
        from infractionType in Gen.OneOf("safetyZone", "disqualify")
        from subjectIndex in Gen.Int[0, 2]
        select (infractionType, subjectIndex);

    /// <summary><paramref name="fieldSize"/> competitors each scoring 100 under <paramref name="penalties"/>,
    /// none recorded; ids are returned in registration (draw) order.</summary>
    private static (Competition Competition, Dictionary<EntryId, Entry> Entries, List<CompetitorId> Competitors)
        BuildCompetitionWithPenalties(
            int fieldSize,
            ImmutableArray<PenaltyDefinition> penalties)
    {
        var task = MakeTask();
        var classDefinition = MakeClassDefinition(task) with { Penalties = penalties };

        var adoptedRules = new AdoptedRules
        {
            Definition = classDefinition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = classDefinition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Aggregate Penalty Test Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);
        var competitorIds = new List<CompetitorId>();

        foreach (var _ in Enumerable.Range(0, fieldSize))
        {
            var id = CompetitorId.New();
            var registered = competition.RegisterCompetitor(id, PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
            competitorIds.Add(id);
        }

        var drawn = competition.DrawPhase(1, [], Now);
        drawn.IsSuccess.Should().BeTrue();
        competition = competition.Apply(drawn.Value);
        // Entries open only against an accepted draw (D4) — arrangement here.
        competition = competition.Apply(new DrawAccepted(0, Now));

        var entries = new Dictionary<EntryId, Entry>();

        foreach (var round in competition.Phases[0].Rounds)
        {
            var taskRound = round.TaskRounds[0];
            foreach (var group in taskRound.Groups)
            {
                foreach (var competitorRef in group.CompetitorRefs)
                {
                    var opened = competition.OpenEntry(
                        EntryId.New(), 0, round.Ordinal, taskRound.Ordinal, group.Id, competitorRef, ReflightRole.Original, Now);
                    opened.IsSuccess.Should().BeTrue();

                    var entry = Entry.Create(opened.Value).Apply(new FlightOpened(1, Now));
                    foreach (var metric in MetricNames)
                    {
                        var captured = entry.CaptureMeasurement(1, metric, MeasuredValue.Of(ValueFor(metric)), Now, MetricDefs);
                        entry = entry.Apply(captured.Value);
                    }

                    entries[entry.Id] = entry;
                }
            }
        }

        return (competition, entries, competitorIds);
    }

    private static CompetitionResult Score(Competition competition, Dictionary<EntryId, Entry> entries)
    {
        var result = ScoringService.ScoreCompetition(competition, entries);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    [Fact]
    public void A_deduct_points_penalty_lands_on_its_subject_only()
    {
        var (competition, entries, competitors) = BuildCompetitionWithPenalties(2, AggregatePenaltyDefs);
        competition = competition with
        {
            Penalties =
            [
                new Penalty
                {
                    InfractionType = "safetyZone",
                    Scope = PenaltyScope.Competition,
                    CompetitorRef = competitors[0],
                    TaskRound = new TaskRoundCoordinate(0, 1, 1),
                },
            ],
        };

        var result = Score(competition, entries);

        result.Scores[competitors[0].ToString()].Score.Should().Be(100m - 300m);
        result.Scores[competitors[0].ToString()].Disqualified.Should().BeFalse();
        // The other competitor's total is untouched: 100, not -200.
        result.Scores[competitors[1].ToString()].Score.Should().Be(100m);
        result.Scores[competitors[1].ToString()].Disqualified.Should().BeFalse();
    }

    [Fact]
    public void A_disqualify_penalty_flags_only_its_subject()
    {
        var (competition, entries, competitors) = BuildCompetitionWithPenalties(2, AggregatePenaltyDefs);
        competition = competition with
        {
            Penalties = [new Penalty { InfractionType = "disqualify", Scope = PenaltyScope.Competition, CompetitorRef = competitors[0] }],
        };

        var result = Score(competition, entries);

        result.Scores[competitors[0].ToString()].Disqualified.Should().BeTrue();
        result.Scores[competitors[1].ToString()].Disqualified.Should().BeFalse();
    }

    // ------------------------------------------------------- P4
    // Subject isolation: each deduction equals that from the competitor's own penalties alone.

    [Fact]
    public void Aggregate_penalties_are_subject_isolated()
    {
        AggregatePenaltyFactGen.Array[1, 6].Sample(facts =>
        {
            var (competition, entries, competitors) = BuildCompetitionWithPenalties(3, AggregatePenaltyDefs);

            // Fold the generated penalties onto the competition aggregate.
            var penalties = ImmutableArray.CreateBuilder<Penalty>(facts.Length);
            foreach (var (infractionType, subjectIndex) in facts)
            {
                penalties.Add(new Penalty
                {
                    InfractionType = infractionType,
                    Scope = PenaltyScope.Competition,
                    CompetitorRef = competitors[subjectIndex],
                    TaskRound = new TaskRoundCoordinate(0, 1, 1),
                });
            }

            competition = competition with { Penalties = penalties.ToImmutable() };
            var result = Score(competition, entries);

            // Partition oracle: for each competitor, the deduction is exactly what
            // their own penalties alone would produce.
            foreach (var subject in competitors)
            {
                var ownPenalties = penalties
                    .Where(p => p.CompetitorRef == subject)
                    .GroupBy(p => p.InfractionType!)
                    .Select(g => new RecordedPenalty(g.Key, null, g.Count()))
                    .ToImmutableArray();

                var expected = PenaltyEngine.ApplyAggregatePenalties(100m, ownPenalties, AggregatePenaltyDefs);

                var score = result.Scores[subject.ToString()];
                score.Score.Should().Be(100m - expected.Deduction);
                score.Disqualified.Should().Be(expected.Disqualified);
            }
        });
    }

    // P-ZeroRoutingEquivalence uses a PURE-Zero definition: DeductPoints acts at a different stage per
    // scope, so mixed definitions are not scope-equivalent. Ungrouped, as only deduct-only ones may group.
    private static readonly ImmutableArray<PenaltyDefinition> PureZeroDefs =
    [
        new()
        {
            InfractionType = "motorRestart",
            Effects = [new PenaltyEffectSpec(PenaltyEffect.ZeroFlight)],
        },
    ];

    // Normalisation configured, so winner-finding yields a WinnerRef to read.
    private static TaskDefinition MakeNormalisingTask() => MakeTask() with
    {
        Normalise = new Normalisation
        {
            Direction = NormalisationDirection.HigherIsBetter,
            WinnerScore = 1000,
        },
    };

    /// <summary>P-ZeroRoutingEquivalence: a TaskRound-scoped Zero* gives the entry-scoped outcome (NoResult, 0,
    /// no Selection, no winner). The subject flies the better raw, so a routing failure flips the winner.</summary>
    [Fact]
    public void P_ZeroRoutingEquivalence_task_round_scoped_and_entry_scoped_zero_records_produce_one_task_round_outcome()
    {
        (from occurrences in Gen.Int[1, 3]
         from subjectMultiplier in Gen.Int[2, 4]
         select (occurrences, subjectMultiplier))
        .Sample(t =>
        {
            var task = MakeNormalisingTask();
            var classDef = MakeClassDefinition(task) with { Penalties = PureZeroDefs };
            var coordinate = new TaskRoundCoordinate(0, 1, 1);
            var groupRef = GroupId.New();
            var subject = CompetitorId.New();
            var other = CompetitorId.New();

            // Route A: the record sits at TaskRound scope naming (0,1,1),
            // routed by the production helper into ScoreGroup's map (D-A2).
            var routed = ScoringService.GetTaskRoundZeroPenalties(
                [.. Enumerable.Range(0, t.occurrences).Select(_ => new Penalty
                {
                    InfractionType = "motorRestart",
                    Scope = PenaltyScope.TaskRound,
                    CompetitorRef = subject,
                    TaskRound = coordinate,
                })],
                classDef,
                coordinate);
            routed.IsSuccess.Should().BeTrue();

            var cleanEntries = ImmutableDictionary<string, Entry>.Empty
                .Add(subject.ToString(), CapturedEntryFor(subject, t.subjectMultiplier))
                .Add(other.ToString(), CapturedEntryFor(other, 1));

            var viaTaskRound = ScoringService.ScoreGroup(
                groupRef.ToString(), task, classDef, cleanEntries, EmptyBindings, routed.Value);

            // Route B: the identical infraction, occurrence for occurrence,
            // recorded entry-scoped on the subject's Entry.
            var penalisedSubject = CapturedEntryFor(subject, t.subjectMultiplier);
            foreach (var _ in Enumerable.Range(0, t.occurrences))
            {
                var decided = penalisedSubject.RecordPenalty(
                    new Penalty { InfractionType = "motorRestart", Scope = PenaltyScope.Entry },
                    classDef.Penalties);
                decided.IsSuccess.Should().BeTrue();
                penalisedSubject = penalisedSubject.Apply(decided.Value);
            }

            var penalisedEntries = ImmutableDictionary<string, Entry>.Empty
                .Add(subject.ToString(), penalisedSubject)
                .Add(other.ToString(), CapturedEntryFor(other, 1));

            var viaEntry = ScoringService.ScoreGroup(
                groupRef.ToString(), task, classDef, penalisedEntries, EmptyBindings);

            foreach (var (route, group) in new[] { ("taskRound", viaTaskRound), ("entry", viaEntry) })
            {
                var subjectRow = group.Results[subject.ToString()];
                subjectRow.State.Should().Be(TaskResultState.NoResult, $"subject via {route}");
                subjectRow.RawScore.Should().Be(0m, $"subject via {route}");
                subjectRow.Selection.Should().BeNull($"subject via {route}");
                subjectRow.Disqualified.Should().BeFalse($"subject via {route}");

                // Excluded from winner-finding: the same non-subject winner
                // both ways, despite the subject's higher raw.
                group.WinnerRef.Should().Be(other.ToString(), $"winner via {route}");

                var otherRow = group.Results[other.ToString()];
                otherRow.State.Should().Be(TaskResultState.Valid, $"other via {route}");
                otherRow.Disqualified.Should().BeFalse($"other via {route}");
            }
        });
    }

    private static Entry CapturedEntryFor(CompetitorId competitorRef, int multiplier)
    {
        var groupRef = GroupId.New();
        var entry = Entry.Create(new EntryOpened(
            EntryId.New(),
            CompetitionId.New(), 0, 1, 1,
            groupRef, competitorRef, ReflightRole.Original, Now)).Apply(new FlightOpened(1, Now));

        foreach (var metric in MetricNames)
        {
            var value = (Array.IndexOf(MetricNames, metric) + 1) * 10m * multiplier;
            var captured = entry.CaptureMeasurement(1, metric, MeasuredValue.Of(value), Now, MetricDefs);
            captured.IsSuccess.Should().BeTrue();
            entry = entry.Apply(captured.Value);
        }

        return entry;
    }

    // P-FlagOrAccumulation: pure-effect, ungrouped definitions: only deduct-only ones may join an exclusion group,
    // so a Disqualify can never be suppressed.
    private static readonly ImmutableArray<PenaltyDefinition> FlagOrAccumulationDefs =
    [
        new()
        {
            InfractionType = "lateLanding",
            Accrual = PenaltyAccrual.PerOccurrence,
            Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100)],
        },
        new()
        {
            InfractionType = "grossMisconduct",
            Effects = [new PenaltyEffectSpec(PenaltyEffect.Disqualify)],
        },
    ];

    private static readonly Gen<(string InfractionType, PenaltyScope Scope)> FlagOrAccumulationFactGen =
        from infractionType in Gen.OneOf("lateLanding", "grossMisconduct")
        from scope in Gen.OneOf(PenaltyScope.Entry, PenaltyScope.Competition)
        select (infractionType, scope);

    /// <summary>Scores the 100-raw field with the records folded in order (entry-scoped on the subject's Entry,
    /// aggregate-scoped on the Competition); rebuilt per call because folding mutates.</summary>
    private static FinalCompetitorScore ScoreSubjectWithRecords(
        List<(string InfractionType, PenaltyScope Scope)> records)
    {
        var (competition, entries, competitors) = BuildCompetitionWithPenalties(2, FlagOrAccumulationDefs);
        var subject = competitors[0];
        var definitions = competition.AdoptedRules.Definition.Penalties;

        var aggregateRecords = new List<Penalty>();

        foreach (var (infractionType, scope) in records)
        {
            if (scope == PenaltyScope.Entry)
            {
                var entryId = entries.Keys.Single(id => entries[id].CompetitorRef == subject);
                var decided = entries[entryId].RecordPenalty(
                    new Penalty { InfractionType = infractionType, Scope = PenaltyScope.Entry }, definitions);
                decided.IsSuccess.Should().BeTrue();
                entries[entryId] = entries[entryId].Apply(decided.Value);
            }
            else
            {
                aggregateRecords.Add(new Penalty
                {
                    InfractionType = infractionType,
                    Scope = PenaltyScope.Competition,
                    CompetitorRef = subject,
                    TaskRound = new TaskRoundCoordinate(0, 1, 1),
                });
            }
        }

        competition = competition with { Penalties = [.. aggregateRecords] };

        var result = ScoringService.ScoreCompetition(competition, entries);
        result.IsSuccess.Should().BeTrue();
        return result.Value.Scores[subject.ToString()];
    }

    /// <summary>P-FlagOrAccumulation: Disqualified is the OR of every entry- and aggregate-scoped Disqualify,
    /// flag-only, and Disqualified and Score are invariant under permuting the records.</summary>
    [Fact]
    public void P_FlagOrAccumulation_final_disqualified_is_the_order_independent_or_over_both_scopes()
    {
        FlagOrAccumulationFactGen.Array[0, 5].Sample(records =>
        {
            var list = records.ToList();

            var expectedDisqualified = list.Exists(r => r.InfractionType == "grossMisconduct");
            var entryDeduct = 100m * list.Count(r => r is ("lateLanding", PenaltyScope.Entry));
            var aggregateDeduct = 100m * list.Count(r => r is ("lateLanding", PenaltyScope.Competition));

            // Entry-scoped DeductPoints acts pre-normalisation (floored at zero), aggregate-scoped
            // flat after drops; a pure Disqualify changes no arithmetic.
            var expectedScore = Math.Max(0m, 100m - entryDeduct) - aggregateDeduct;

            var original = ScoreSubjectWithRecords(list);
            original.Disqualified.Should().Be(expectedDisqualified);
            original.Score.Should().Be(expectedScore);

            // Permutation invariance: the OR and the sum do not care about
            // the order the records were folded in.
            var reversed = ScoreSubjectWithRecords([.. list.AsEnumerable().Reverse()]);
            reversed.Disqualified.Should().Be(original.Disqualified);
            reversed.Score.Should().Be(original.Score);

            var rotated = list.Skip(list.Count / 2).Concat(list.Take(list.Count / 2)).ToList();
            var rotatedScore = ScoreSubjectWithRecords(rotated);
            rotatedScore.Disqualified.Should().Be(original.Disqualified);
            rotatedScore.Score.Should().Be(original.Score);
        });
    }
}
