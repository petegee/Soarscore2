using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// The NZ Class C (Premier Thermal Duration) rules that act on a whole round or
/// contest: the three-round minimum, the penalties that take a pilot out of a
/// round, re-flights, and disqualification. Every model lands far from the spot,
/// so a raw score is the flight time in seconds.
/// </summary>
public class NzCPremierContestRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static ClassDefinition Definition => SeedNzCPremier.Definition;

    // Two groups, flown alike in each of two rounds: A 1000, B 500, C 250 and
    // D 1000, E 500 a round.
    private static readonly int[][] TwoGroups = [[0, 1, 2], [3, 4]];

    private static readonly decimal[] Seconds = [600m, 300m, 150m, 400m, 200m];

    // NZ.5.3(i)(i): the contest is void unless at least three rounds are
    // completed; there is no maximum.
    [Theory]
    [InlineData(2, 2, false)]
    [InlineData(4, 2, false)]
    [InlineData(3, 3, true)]
    [InlineData(16, 16, true)]
    public void A_contest_is_finalised_only_with_at_least_three_completed_rounds(int drawn, int completed, bool allowed)
    {
        var (competition, pilots, _) = Drawn(drawn, [[0, 1]]);
        competition = Enumerable.Range(1, completed).Aggregate(
            competition,
            (current, round) => current.Apply(current.CompleteTaskRound(0, round, 1, Now).Value));

        var result = competition.Finalise(
            [new DeclaredResult { CompetitorRef = pilots[0], Aggregate = 1000m, Placing = 1, Promoted = false }],
            [], "cd", Now);

        result.IsSuccess.Should().Be(allowed, $"{completed} of {drawn} rounds completed: {result.Code} {result.Message}");
        if (!allowed)
        {
            result.Code.Should().Be("finalise.notEnoughRounds");
        }
    }

    // NZ.5.3(k)(iii): a model controlled by another disqualifies the competitor
    // from the round. (k)(vi), (vii): a winch pulley coming loose or a winch part
    // ejected cancels the flight with no further attempt. The group's winner
    // still scores 1000 (j)(i), so it is the best of the pilots left.
    [Theory]
    [InlineData("modelControlledByAnother")]
    [InlineData("winchPulleyCameLoose")]
    [InlineData("winchPartEjected")]
    public void A_round_zeroing_penalty_takes_only_that_pilots_round_and_the_group_renormalises(string infraction)
    {
        var (competition, pilots, entries) = FlownTwoRounds();
        competition = Record(competition, infraction, pilots[0], new TaskRoundCoordinate(0, 1, 1));

        var result = Score(competition, entries);

        Totals(result, pilots).Should().Equal(
            [1000m, 1500m, 750m, 2000m, 1000m],
            "the winner keeps only round 2, the rest of that group move up in round 1, the other group is untouched");
        result.Scores.Values.Should().OnlyContain(s => !s.Disqualified, "only the round is lost");
    }

    [Theory]
    [InlineData("modelControlledByAnother")]
    [InlineData("winchPulleyCameLoose")]
    [InlineData("winchPartEjected")]
    public void A_round_zeroing_penalty_naming_no_task_round_is_refused(string infraction)
    {
        var (competition, pilots, _) = Drawn(1, [[0, 1]]);

        var result = competition.RecordPenalty(new Penalty
        {
            InfractionType = infraction,
            Scope = PenaltyScope.Competition,
            CompetitorRef = pilots[0],
            By = "cd",
        });

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.zeroEffectRequiresTaskRound");
    }

    // NZ.5.3(h)(i): for a pilot entitled to the additional attempt the repeat is
    // the official score; others take the better of their two results.
    [Fact]
    public void A_repeat_replaces_the_entitled_pilots_score_and_the_others_keep_the_better_of_theirs()
    {
        var (competition, pilots, groups) = Drawn(1, [[0, 1, 2, 3]], reflightMinimum: 3);
        var entries = new Dictionary<EntryId, Entry>();
        foreach (var (pilot, seconds) in new[] { (0, 600m), (1, 600m), (2, 300m), (3, 600m) })
        {
            Fly(competition, entries, 1, groups[1][0], pilots[pilot], seconds);
        }

        var appended = competition.AppendReflightGroup(0, 1, 1, [pilots[0], pilots[1], pilots[2]], "mid-air collision", Now);
        appended.IsSuccess.Should().BeTrue($"{appended.Code} {appended.Message}");
        competition = competition.Apply(appended.Value);

        // In the new group: the entitled pilot and one filler do worse than
        // before, the other filler better.
        var repeat = appended.Value.Group.Id;
        Fly(competition, entries, 1, repeat, pilots[0], 300m, ReflightRole.Entitled);
        Fly(competition, entries, 1, repeat, pilots[1], 300m, ReflightRole.Filler);
        Fly(competition, entries, 1, repeat, pilots[2], 600m, ReflightRole.Filler);

        Totals(Score(competition, entries), pilots).Should().Equal(500m, 1000m, 1000m, 1000m);
    }

    // NZ.5.3(h) states no minimum for a new group: the Contest Director sets it.
    [Theory]
    [InlineData(3, 2, false)]
    [InlineData(3, 3, true)]
    [InlineData(5, 4, false)]
    [InlineData(5, 5, true)]
    public void A_new_reflight_group_below_the_Contest_Directors_minimum_is_refused(int minimum, int members, bool allowed)
    {
        var (competition, pilots, _) = Drawn(1, [[0, 1, 2, 3, 4, 5]], reflightMinimum: minimum);

        var result = competition.AppendReflightGroup(0, 1, 1, [.. pilots.Take(members)], "crossed lines", Now);

        result.IsSuccess.Should().Be(allowed, $"{members} pilots against a minimum of {minimum}: {result.Code} {result.Message}");
        if (!allowed)
        {
            result.Code.Should().Be("appendReflightGroup.groupTooSmall");
        }
    }

    // NZ.5.3(k)(i): for a flagrant violation the Contest Director may disqualify
    // the competitor.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_flagrant_violation_disqualifies_the_competitor_and_the_places_below_close_up(bool namesARound)
    {
        var (competition, pilots, entries) = FlownTwoRounds();
        var clean = Score(competition, entries);
        Places(clean, pilots).Should().Equal(1, 3, 5, 1, 3);

        competition = Record(
            competition, "flagrantViolation", pilots[0], namesARound ? new TaskRoundCoordinate(0, 1, 1) : null);
        var result = Score(competition, entries);

        result.Scores[pilots[0].ToString()].Disqualified.Should().BeTrue();
        result.Placings.Should().NotContainKey(pilots[0].ToString(), "a disqualified competitor takes no place");
        var others = pilots.Skip(1).ToImmutableArray();
        Places(result, others).Should().Equal(2, 4, 1, 2);
        Totals(result, others).Should().Equal(Totals(clean, others), "nobody else's score moves");
        others.Should().OnlyContain(p => !result.Scores[p.ToString()].Disqualified);
    }

    // ------------------------------------------------------------ arrangement

    private static (Competition Competition, ImmutableArray<CompetitorId> Pilots, Dictionary<int, GroupId[]> Groups) Drawn(
        int rounds, int[][] groups, int? reflightMinimum = null)
    {
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Premier Duration Rules Comp", "Nowhere",
            new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 7), "1.0.0",
            new AdoptedRules
            {
                Definition = Definition,
                SourceClassId = "content-hash-premier",
                SourceVersion = Definition.Version,
                AdoptedAt = Now,
            },
            Now));

        var pilots = Enumerable.Range(0, groups.Sum(g => g.Length)).Select(_ => CompetitorId.New()).ToImmutableArray();
        foreach (var pilot in pilots)
        {
            competition = competition.Apply(competition.RegisterCompetitor(pilot, PersonId.New(), Now).Value);
        }

        // The minimum is set at competition setup: it freezes once the draw is accepted.
        if (reflightMinimum is { } minimum)
        {
            competition = BindReflightMinimum(competition, minimum);
        }

        var drawn = competition.PrescribeDraw(
            [.. Enumerable.Range(0, rounds).Select(_ => new PrescribedRound(
                null, [.. groups.Select(g => new PrescribedGroup([.. g.Select(i => pilots[i])]))]))],
            "cd", Now);
        drawn.IsSuccess.Should().BeTrue($"{drawn.Code} {drawn.Message}");
        competition = competition.Apply(drawn.Value).Apply(new DrawAccepted(0, Now));

        var groupIds = competition.Phases[0].Rounds.ToDictionary(
            r => r.Ordinal, r => r.TaskRounds[0].Groups.Select(g => g.Id).ToArray());
        return (competition, pilots, groupIds);
    }

    private static (Competition Competition, ImmutableArray<CompetitorId> Pilots, Dictionary<EntryId, Entry> Entries) FlownTwoRounds()
    {
        var (competition, pilots, groups) = Drawn(2, TwoGroups);
        var entries = new Dictionary<EntryId, Entry>();
        foreach (var (round, ids) in groups)
        {
            foreach (var (members, id) in TwoGroups.Zip(ids))
            {
                foreach (var i in members)
                {
                    Fly(competition, entries, round, id, pilots[i], Seconds[i]);
                }
            }
        }

        return (competition, pilots, entries);
    }

    private static void Fly(
        Competition competition,
        Dictionary<EntryId, Entry> entries,
        int round,
        GroupId group,
        CompetitorId pilot,
        decimal seconds,
        ReflightRole role = ReflightRole.Original)
    {
        var opened = competition.OpenEntry(EntryId.New(), 0, round, 1, group, pilot, role, Now);
        opened.IsSuccess.Should().BeTrue($"{opened.Code} {opened.Message}");

        var entry = Entry.Create(opened.Value).Apply(new FlightOpened(1, Now));
        foreach (var (metric, value) in new[] { ("flightTime", seconds), ("landingDistance", 100m) })
        {
            var captured = entry.CaptureMeasurement(1, metric, MeasuredValue.Of(value), Now, Definition.Phases[0].Tasks[0].Metrics);
            captured.IsSuccess.Should().BeTrue($"{metric}: {captured.Code} {captured.Message}");
            entry = entry.Apply(captured.Value);
        }

        entries[entry.Id] = entry;
    }

    private static Competition BindReflightMinimum(Competition competition, int minimum)
    {
        var bound = competition.BindParameter("minNewGroup", MeasuredValue.Of(minimum), "cd", Now);
        bound.IsSuccess.Should().BeTrue($"{bound.Code} {bound.Message}");
        return competition.Apply(bound.Value);
    }

    private static Competition Record(
        Competition competition, string infraction, CompetitorId pilot, TaskRoundCoordinate? taskRound)
    {
        var recorded = competition.RecordPenalty(new Penalty
        {
            InfractionType = infraction,
            Scope = taskRound is null ? PenaltyScope.Competition : PenaltyScope.TaskRound,
            CompetitorRef = pilot,
            TaskRound = taskRound,
            By = "cd",
        });
        recorded.IsSuccess.Should().BeTrue($"{recorded.Code} {recorded.Message}");
        return competition.Apply(recorded.Value);
    }

    private static CompetitionResult Score(Competition competition, Dictionary<EntryId, Entry> entries)
    {
        var scored = ScoringService.ScoreCompetition(competition, entries);
        scored.IsSuccess.Should().BeTrue($"{scored.Code} {scored.Message}");
        return scored.Value;
    }

    private static decimal[] Totals(CompetitionResult result, ImmutableArray<CompetitorId> pilots) =>
        [.. pilots.Select(p => result.Scores[p.ToString()].Score)];

    private static int[] Places(CompetitionResult result, ImmutableArray<CompetitorId> pilots) =>
        [.. pilots.Select(p => result.Placings[p.ToString()])];
}
