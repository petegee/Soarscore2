// Reflight selection invariants R1-R3 on a synthetic un-normalised class,
// so the aggregate score is the selected score.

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

public class ReflightSelectionPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 9, 9, 0, 0, TimeSpan.Zero);

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [new() { Name = "raw", Kind = MeasuredKind.Number }];

    private static readonly ImmutableArray<ScoreTerm> ScoreTerms =
        [new RateTerm { MetricRef = "raw", Rate = 1 }];

    private static TaskDefinition MakeTask() => new()
    {
        Code = "T",
        Name = "Test task",
        Metrics = MetricDefs,
        Flights = new LastFlight(),
        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
        Group = new GroupConstraint { MinPerGroup = 2 },
        Score = ScoreTerms,
    };

    private static ClassDefinition MakeClassDefinition(ReflightSelection entitled, ReflightSelection others, decimal minNewGroupSize)
    {
        var task = MakeTask();
        return new ClassDefinition
        {
            Name = "Synthetic",
            Version = "1.0",
            Reflight = new ReflightRule
            {
                EntitledScores = entitled,
                OthersScore = others,
                MinNewGroupSize = minNewGroupSize,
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
    }

    private static Entry OpenAndCapture(Competition competition, GroupId group, CompetitorId competitor, ReflightRole role, decimal rawScore)
    {
        var opened = competition.OpenEntry(EntryId.New(), 0, 1, 1, group, competitor, role, Now).Value;
        var entry = Entry.Create(opened).Apply(new FlightOpened(1, Now));
        var captured = entry.CaptureMeasurement(1, "raw", MeasuredValue.Of(rawScore), Now, MetricDefs);
        captured.IsSuccess.Should().BeTrue();
        return entry.Apply(captured.Value);
    }

    /// <summary><paramref name="competitorCount"/> competitors in one Drawn group, each with an Original at
    /// <paramref name="baseRaw"/>; index 0 takes <paramref name="reflightEntries"/>.</summary>
    private static (Competition Competition, ImmutableArray<CompetitorId> Competitors, Dictionary<EntryId, Entry> Entries) BuildCompetition(
        ReflightSelection entitled,
        ReflightSelection others,
        IReadOnlyList<(ReflightRole Role, decimal Raw)> reflightEntries,
        int competitorCount,
        decimal baseRaw = 100m)
    {
        var classDefinition = MakeClassDefinition(entitled, others, minNewGroupSize: 2);
        var adoptedRules = new AdoptedRules
        {
            Definition = classDefinition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = classDefinition.Version,
            AdoptedAt = Now,
        };
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Reflight Property Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15), "1.0.0", adoptedRules, Now));

        var competitors = ImmutableArray.CreateBuilder<CompetitorId>();
        foreach (var _ in Enumerable.Range(0, competitorCount))
        {
            var id = CompetitorId.New();
            competition = competition.Apply(competition.RegisterCompetitor(id, PersonId.New(), Now).Value);
            competitors.Add(id);
        }

        var group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = competitors.ToImmutable() };
        var taskRound = new TaskRound { Ordinal = 1, State = Competitions.TaskRoundState.Drawn, TaskRef = "T", Groups = [group] };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        var draw = new Draw { CreatedAt = Now, Status = "drawn" };
        competition = competition.Apply(new PhaseDrawn(0, PhaseType.Preliminary, draw, [round], Now));
        // Entries open only against an accepted draw (D4) — arrangement here.
        competition = competition.Apply(new DrawAccepted(0, Now));

        var entries = new Dictionary<EntryId, Entry>();
        foreach (var competitorRef in competitors)
        {
            var original = OpenAndCapture(competition, group.Id, competitorRef, ReflightRole.Original, baseRaw);
            entries[original.Id] = original;
        }

        // The reflight-role entries, all against the same (original) group —
        // the priority-(c) shape, both entries in one group.
        foreach (var (role, raw) in reflightEntries)
        {
            var entry = OpenAndCapture(competition, group.Id, competitors[0], role, raw);
            entries[entry.Id] = entry;
        }

        return (competition, competitors.ToImmutable(), entries);
    }

    // ========================================================== R1 — one score per task-round

    /// <summary>R1: however many live entries (Original plus one reflight-role entry),
    /// scoring produces exactly one aggregate score for the competitor.</summary>
    [Fact]
    public void A_competitor_with_two_live_entries_gets_exactly_one_score()
    {
        (from reflightRole in Gen.OneOf(ReflightRole.Entitled, ReflightRole.Filler)
         from reflightRaw in Gen.Decimal[1, 1000]
         select (reflightRole, reflightRaw))
        .Sample(t =>
        {
            var (competition, competitors, entries) =
                BuildCompetition(ReflightSelection.Replacement, ReflightSelection.BetterOf,
                    [(t.reflightRole, t.reflightRaw)], competitorCount: 4);

            var result = ScoringService.ScoreCompetition(competition, entries);

            result.IsSuccess.Should().BeTrue();
            // R1: exactly one score for the two-entry competitor (and one each
            // for the other three).
            result.Value.Scores.Should().HaveCount(4);
            result.Value.Scores.Values.Count(s => s.CompetitorRef == competitors[0].ToString()).Should().Be(1);
        });
    }

    // ========================================================== R2 — the selection law

    /// <summary>R2: BetterOf selects the max candidate score; Replacement the reflight-role one.</summary>
    [Fact]
    public void The_selection_law_holds_for_generated_score_pairs()
    {
        (from original in Gen.Decimal[1, 1000]
         from reflight in Gen.Decimal[1, 1000]
         from selection in Gen.OneOf(ReflightSelection.Replacement, ReflightSelection.BetterOf)
         select (original, reflight, selection))
        .Sample(t =>
        {
            var rule = new ReflightRule { EntitledScores = t.selection, OthersScore = ReflightSelection.BetterOf };
            var candidates = new List<(ReflightRole, decimal)>
            {
                (ReflightRole.Original, t.original),
                (ReflightRole.Entitled, t.reflight),
            };

            var result = ReflightSelector.Select(candidates, rule);

            result.IsSuccess.Should().BeTrue();
            var expected = t.selection == ReflightSelection.BetterOf
                ? Math.Max(t.original, t.reflight)
                : t.reflight;
            result.Value.Should().Be(expected);
        });
    }

    // ========================================================== R3 — reflight groups are additive

    /// <summary>R3: appending a reflight group changes no task-round score of a competitor
    /// who holds no reflight-role entry there.</summary>
    [Fact]
    public void Appending_a_reflight_group_leaves_untouched_competitors_scoring_the_same()
    {
        (from reflightRaw in Gen.Decimal[1, 1000]
         from fillerRaw in Gen.Decimal[1, 1000]
         select (reflightRaw, fillerRaw))
        .Sample(t =>
        {
            // [0] and [1] open into an appended reflight group; [2..5] must score identically.
            var (competition, competitors, beforeEntries) =
                BuildCompetition(ReflightSelection.Replacement, ReflightSelection.BetterOf,
                    [], competitorCount: 6);

            var before = ScoringService.ScoreCompetition(competition, beforeEntries);
            before.IsSuccess.Should().BeTrue();

            var appended = competition.AppendReflightGroup(0, 1, 1, [competitors[0], competitors[1]], "Mid-air collision", Now);
            appended.IsSuccess.Should().BeTrue();
            var afterCompetition = competition.Apply(appended.Value);
            var reflightGroup = appended.Value.Group.Id;

            var afterEntries = beforeEntries.ToDictionary(kv => kv.Key, kv => kv.Value);
            var entitled = OpenAndCapture(afterCompetition, reflightGroup, competitors[0], ReflightRole.Entitled, t.reflightRaw);
            afterEntries[entitled.Id] = entitled;
            var filler = OpenAndCapture(afterCompetition, reflightGroup, competitors[1], ReflightRole.Filler, t.fillerRaw);
            afterEntries[filler.Id] = filler;

            var after = ScoringService.ScoreCompetition(afterCompetition, afterEntries);
            after.IsSuccess.Should().BeTrue();

            foreach (var untouched in competitors.Skip(2))
            {
                var beforeScore = before.Value.Scores.Values.Single(s => s.CompetitorRef == untouched.ToString()).Score;
                var afterScore = after.Value.Scores.Values.Single(s => s.CompetitorRef == untouched.ToString()).Score;
                afterScore.Should().Be(beforeScore);
            }
        });
    }

    // ========================================================== RR1..RR3 — the ruling laws

    /// <summary>RR1: a ruling fills silences only. Where the role's class slot speaks,
    /// the outcome equals the no-ruling call.</summary>
    [Fact]
    public void A_ruled_selection_never_changes_the_outcome_where_the_class_rule_speaks()
    {
        (from original in Gen.Decimal[1, 1000]
         from reflight in Gen.Decimal[1, 1000]
         from role in Gen.OneOf(ReflightRole.Entitled, ReflightRole.Filler)
         from slot in Gen.OneOf(ReflightSelection.Replacement, ReflightSelection.BetterOf)
         from ruled in Gen.OneOf(
             ReflightSelection.Replacement,
             ReflightSelection.BetterOf,
             ReflightSelection.NotPermitted,
             ReflightSelection.UndefinedRequiresRuling)
         select (original, reflight, role, slot, ruled))
        .Sample(t =>
        {
            // The generated slot lands on the generated ROLE's own rule slot;
            // the other slot stays defined too, so both calls always succeed.
            var rule = t.role == ReflightRole.Entitled
                ? new ReflightRule { EntitledScores = t.slot, OthersScore = ReflightSelection.BetterOf }
                : new ReflightRule { EntitledScores = ReflightSelection.BetterOf, OthersScore = t.slot };
            var candidates = new List<(ReflightRole, decimal)>
            {
                (ReflightRole.Original, t.original),
                (t.role, t.reflight),
            };

            var withoutRuling = ReflightSelector.Select(candidates, rule);
            var withRuling = ReflightSelector.Select(candidates, rule, t.ruled);

            withRuling.IsSuccess.Should().BeTrue();
            withRuling.Value.Should().Be(withoutRuling.Value);
        });
    }

    /// <summary>RR2′: where the slot is silent, Replacement gives the reflight score
    /// and BetterOf the max of both candidates.</summary>
    [Fact]
    public void A_ruled_selection_over_a_silent_rule_is_exactly_the_ruled_application()
    {
        (from original in Gen.Decimal[1, 1000]
         from reflight in Gen.Decimal[1, 1000]
         from role in Gen.OneOf(ReflightRole.Entitled, ReflightRole.Filler)
         from ruled in Gen.OneOf(ReflightSelection.Replacement, ReflightSelection.BetterOf)
         select (original, reflight, role, ruled))
        .Sample(t =>
        {
            var rule = new ReflightRule
            {
                EntitledScores = ReflightSelection.UndefinedRequiresRuling,
                OthersScore = ReflightSelection.UndefinedRequiresRuling,
            };
            var candidates = new List<(ReflightRole, decimal)>
            {
                (ReflightRole.Original, t.original),
                (t.role, t.reflight),
            };

            var result = ReflightSelector.Select(candidates, rule, t.ruled);

            result.IsSuccess.Should().BeTrue();
            var expected = t.ruled == ReflightSelection.BetterOf
                ? Math.Max(t.original, t.reflight)
                : t.reflight;
            result.Value.Should().Be(expected);
        });
    }

    /// <summary>RR3: per (task-round, competitor) the last folded ruling wins.</summary>
    [Fact]
    public void The_folded_rulings_lookup_per_key_equals_the_final_logged_selection()
    {
        (from keys in Gen.Int[0, 2].Array[2, 8]
         from selections in Gen.OneOf(ReflightSelection.Replacement, ReflightSelection.BetterOf).Array[keys.Length]
         select (keys, selections))
        .Sample(t =>
        {
            var competition = BuildRuledCompetition();
            var competitors = RegisteredCompetitors(competition);

            foreach (var i in Enumerable.Range(0, t.keys.Length))
            {
                var recorded = competition.RecordReflightRuling(new ReflightRuling
                {
                    TaskRound = new TaskRoundCoordinate(0, 1, 1),
                    CompetitorRef = competitors[t.keys[i]],
                    Selection = t.selections[i],
                    Reason = $"Ruling {i + 1}",
                    At = Now.AddMinutes(i),
                });
                recorded.IsSuccess.Should().BeTrue();
                competition = competition.Apply(recorded.Value);
            }

            competition.Rulings.Length.Should().Be(t.keys.Length);

            foreach (var key in t.keys.Distinct())
            {
                var lastAt = t.keys.Select((k, i) => (k, i)).Last(p => p.k == key).i;
                var expected = t.selections[lastAt];

                competition.Rulings.Last(r => r.CompetitorRef == competitors[key]).Selection.Should().Be(expected);
            }
        });
    }

    /// <summary>A minimal NZ-Class-M-shaped competition: a silent × 2 rule and three registered competitors.</summary>
    private static Competition BuildRuledCompetition()
    {
        var definition = MakeClassDefinition(
            ReflightSelection.UndefinedRequiresRuling, ReflightSelection.UndefinedRequiresRuling, minNewGroupSize: 2);
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Ruling Property Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15), "1.0.0", adoptedRules, Now));

        foreach (var _ in Enumerable.Range(0, 3))
        {
            competition = competition.Apply(
                competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now).Value);
        }

        var group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [] };
        var taskRound = new TaskRound
        {
            Ordinal = 1,
            State = Competitions.TaskRoundState.Drawn,
            TaskRef = "T",
            Groups = [group],
        };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        var draw = new Draw { CreatedAt = Now, Status = "drawn" };

        return competition
            .Apply(new PhaseDrawn(0, PhaseType.Preliminary, draw, [round], Now))
            .Apply(new DrawAccepted(0, Now));
    }

    private static ImmutableArray<CompetitorId> RegisteredCompetitors(Competition competition) =>
        [.. competition.Competitors.Select(c => c.Id)];
}
