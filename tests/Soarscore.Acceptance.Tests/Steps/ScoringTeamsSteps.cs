// F5J teams walked end to end, standings checked after every capture (NFR-4). Pilot 1's
// 500 s wins; the check recomputes the classification from the individual leaderboard.

using System.Globalization;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ScoringTeamsSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    // Pilot 1 flies 500 and each later one 50 s less: a completed round is 2 x flightTime
    // and the final aggregate 8 x it.
    private static readonly decimal[] FlightTimes = [500m, 450m, 400m, 350m, 300m, 250m];

    // Scripted trickle order: round 2 arrives before round 1 and rounds complete 2, 1, 3, 4.
    // The batches make partial states, the winner of round 1 arriving last.
    private static readonly (int Round, int Competitor)[] FirstSix =
        [(2, 1), (2, 4), (4, 3), (2, 6), (1, 4), (2, 3)];

    private static readonly (int Round, int Competitor)[] NextNine =
        [(1, 2), (3, 5), (2, 2), (4, 1), (1, 6), (3, 2), (2, 5), (1, 3), (1, 1)];

    private static readonly (int Round, int Competitor)[] LastNine =
        [(4, 6), (3, 4), (1, 5), (4, 2), (3, 1), (3, 3), (4, 5), (3, 6), (4, 4)];

    private CompetitionId competitionId;
    private int rounds;

    private readonly List<CompetitorId> competitors = [];
    private readonly Dictionary<CompetitorId, int> ordinals = [];

    // Teams in definition order with each member's eligibility, as posted and as the engine reads.
    private readonly List<(string Name, List<(CompetitorId Ref, bool Contributes)> Members)> teams = [];
    private readonly Dictionary<string, ScoringTeamId> teamRefs = [];

    private (CompetitorId A, CompetitorId B) protectedPair;

    private readonly Dictionary<(int Round, int Group), GroupId> groupIds = [];

    // One standings-plus-leaderboard read per capture, verified by the Thens.
    private sealed record StandingsSnapshot(
        int CaptureIndex,
        int RoundOrdinal,
        int CompetitorOrdinal,
        CompetitionScoreView Leaderboard,
        TeamStandingsView Standings);

    private readonly List<StandingsSnapshot> snapshots = [];

    // The derived section as it stood when the field completed — the frozen
    // half's mirror for the declared-vs-derived comparison after finalisation.
    private TeamClassificationResult? finishedStandings;

    // ---------------------------------------------------------------- Given

    [Given(@"^an F5J competition with (\d+) registered competitors$")]
    public async Task GivenAnF5JCompetitionWithRegisteredCompetitors(int count)
    {
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JDefinition));

        // Pilot emails reject whitespace, so a hyphen-free per-scenario slug is used.
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Teams Acceptance {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, count))
        {
            var email = $"pilot-teams-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
            this.competitors.Add(competitorId);
            this.ordinals[competitorId] = i + 1;
        }
    }

    // A team is defined on first appearance, then each row assigns a competitor with
    // eligibility. Competitor 1, contributes no, is the defending-champion row.
    [Given("^the scoring teams are defined with these memberships$")]
    public async Task GivenTheScoringTeamsAreDefinedWithTheseMemberships(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        foreach (var row in table.Rows)
        {
            var name = row["team"];
            if (!this.teamRefs.TryGetValue(name, out var teamRef))
            {
                teamRef = await ApiClient.PostCommandAsync<ScoringTeamId>(
                    Client, "/define-scoring-team", new DefineScoringTeam(this.competitionId, name));
                this.teamRefs[name] = teamRef;
                this.teams.Add((name, []));
            }

            var competitorRef = Competitor(int.Parse(row["competitor"], CultureInfo.InvariantCulture));
            var contributes = row["contributes"] == "yes";

            await ApiClient.PostCommandAsync<CompetitionId>(
                Client, "/assign-scoring-team-membership",
                new AssignScoringTeamMembership(this.competitionId, competitorRef, teamRef, contributes));

            this.teams.Single(t => t.Name == name).Members.Add((competitorRef, contributes));
        }
    }

    [Given("^team classification is enabled with the bestThreeScoreSum method$")]
    public async Task GivenTeamClassificationIsEnabledWithTheBestThreeScoreSumMethod()
    {
        // The command carries enabled + by only: the one method is emitted by the decide, so the
        // standings assert it on every read.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/configure-team-classification",
            new ConfigureTeamClassification(this.competitionId, Enabled: true, By: "the contest director"));
    }

    // Membership edits are refused once a phase exists, so protect before drawing. The pair
    // spans two scoring teams, as the two vocabularies are unrelated.
    [Given(@"^a protection group pairs competitors (\d+) and (\d+)$")]
    public async Task GivenAProtectionGroupPairsCompetitors(int aOrdinal, int bOrdinal)
    {
        var groupRef = await ApiClient.PostCommandAsync<ProtectionGroupId>(
            Client, "/define-protection-group", new DefineProtectionGroup(this.competitionId, "Helper pair"));

        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/add-protection-group-member",
            new AddProtectionGroupMember(this.competitionId, Competitor(aOrdinal), groupRef));
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/add-protection-group-member",
            new AddProtectionGroupMember(this.competitionId, Competitor(bOrdinal), groupRef));

        this.protectedPair = (Competitor(aOrdinal), Competitor(bOrdinal));
    }

    [Given(@"^the preliminary phase is drawn for (\d+) rounds and accepted$")]
    public async Task GivenThePreliminaryPhaseIsDrawnForRoundsAndAccepted(int roundCount)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, roundCount));
        // D4: flying starts at acceptance, not at the draw.
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
        this.rounds = roundCount;
    }

    // ----------------------------------------------------------------- When

    [When("^the first six scores trickle in, round 2's before round 1's$")]
    public async Task WhenTheFirstSixScoresTrickleIn() => await TrickleInAsync(FirstSix);

    [When("^nine more trickle in, still skipping across rounds$")]
    public async Task WhenNineMoreTrickleIn() => await TrickleInAsync(NextNine);

    [When("^the last nine trickle in, completing the field$")]
    public async Task WhenTheLastNineTrickleIn() => await TrickleInAsync(LastNine);

    [When("^the contest director closes the flown rounds and finalises the competition$")]
    public async Task WhenTheContestDirectorClosesTheFlownRoundsAndFinalisesTheCompetition()
    {
        // Only a complete task-round counts as flown, so the CD closes each before finalising.
        foreach (var roundOrdinal in Enumerable.Range(1, this.rounds - 1 + 1))
        {
            await ApiClient.PostCommandAsync<CompetitionId>(
                Client, "/complete-task-round", new CompleteTaskRound(this.competitionId, 0, roundOrdinal, 1));
        }

        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/finalise-competition", new FinaliseCompetition(this.competitionId, "the contest director"));
    }

    // ----------------------------------------------------------------- Then
    // Six pilots draw one group, so the pair cannot be separated; the read names it every round.
    [Then(@"^the protection diagnostics name the paired competitors in all (\d+) rounds$")]
    public async Task ThenTheProtectionDiagnosticsNameThePairedCompetitorsInAllRounds(int roundCount)
    {
        var view = await ApiClient.GetAsync<DrawProtectionDiagnosticsView>(
            Client, new Uri($"/draw-diagnostics?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        view.Violations.Should().HaveCount(roundCount);
        view.Violations.Select(v => v.RoundOrdinal).Should().Equal(Enumerable.Range(1, roundCount));

        foreach (var violation in view.Violations)
        {
            violation.PhaseOrdinal.Should().Be(0);
            violation.TaskRoundOrdinal.Should().Be(1);
            violation.GroupOrdinal.Should().Be(1);
            new HashSet<CompetitorId> { violation.CompetitorA, violation.CompetitorB }
                .Should().BeEquivalentTo([this.protectedPair.A, this.protectedPair.B]);
        }
    }

    // Standings classify whatever the leaderboard holds, partial rounds and teams included.
    [Then("^the team standings derive correctly from those partial scores$")]
    public async Task ThenTheTeamStandingsDeriveCorrectlyFromThosePartialScores()
    {
        var leaderboard = await LeaderboardAsync();
        var standings = await StandingsAsync();

        standings.Derived.Should().NotBeNull("partial scores must still yield readable team standings (NFR-4)");

        VerifyDerived(standings.Derived!, leaderboard, "the live partial standings");

        // The defending-champion shape, asserted mid-contest where it matters:
        // their score derives like anyone else's, but they never count.
        var champion = Competitor(1);
        var harriers = standings.Derived!.Standings.Single(s => s.Name == "Harriers");
        harriers.Members.Single(m => m.CompetitorRef == champion)
            .State.Should().Be(TeamContributionState.Ineligible);
        harriers.Contributors.Should().NotContain(c => c.CompetitorRef == champion);
    }

    [Then("^every standings read (?:so far|after every capture) has matched the scores present at its moment$")]
    public void ThenEveryStandingsReadHasMatchedTheScoresPresentAtItsMoment()
    {
        this.snapshots.Should().NotBeEmpty();

        foreach (var snapshot in this.snapshots)
        {
            snapshot.Standings.Derived.Should().NotBeNull(
                "capture {0} (round {1}, competitor {2}) must leave the standings readable (NFR-4)",
                snapshot.CaptureIndex, snapshot.RoundOrdinal, snapshot.CompetitorOrdinal);

            VerifyDerived(
                snapshot.Standings.Derived!,
                snapshot.Leaderboard,
                $"capture {snapshot.CaptureIndex} (round {snapshot.RoundOrdinal}, competitor {snapshot.CompetitorOrdinal})");
        }
    }

    // The finished contest pinned literally (completed rounds are 2 x flightTime), with the
    // independent re-derivation run alongside.
    [Then("^the finished standings carry the full evidence, contributors and tie-breaks included$")]
    public async Task ThenTheFinishedStandingsCarryTheFullEvidence()
    {
        var leaderboard = await LeaderboardAsync();
        var standings = await StandingsAsync();
        standings.Derived.Should().NotBeNull();
        var derived = standings.Derived!;

        // 4 rounds of 2 x flightTime and no drop (F5J's needs 5), so the aggregate is 8 x time.
        leaderboard.Scores.Should().HaveCount(this.competitors.Count);
        foreach (var score in leaderboard.Scores)
        {
            var ordinal = this.ordinals[score.CompetitorRef];
            score.Disqualified.Should().BeFalse();
            score.Score.Should().Be(8m * FlightTimes[ordinal - 1]);
            score.Placing.Should().Be(ordinal);
        }

        derived.Method.Should().Be(TeamClassificationEngine.MethodBestThreeScoreSum);
        derived.SourceClassification.Should().Be(TeamClassificationEngine.SourceCompetitionFinalAggregate);

        derived.Standings.Should().HaveCount(2);

        var falcons = derived.Standings[0];
        var harriers = derived.Standings[1];

        // The champion's 4000 is the best individual score and is in no team total.
        falcons.Name.Should().Be("Falcons");
        falcons.Placing.Should().Be(1);
        falcons.Total.Should().Be(8400m);
        falcons.PlacingSum.Should().Be(12);
        falcons.BestIndividualPlacing.Should().Be(3);
        falcons.Contributors.Should().BeEquivalentTo(
        [
            new { CompetitorRef = Competitor(3), Score = 3200m, Placing = 3 },
            new { CompetitorRef = Competitor(4), Score = 2800m, Placing = 4 },
            new { CompetitorRef = Competitor(5), Score = 2400m, Placing = 5 },
        ], o => o.WithStrictOrdering());

        harriers.Name.Should().Be("Harriers");
        harriers.Placing.Should().Be(2);
        harriers.Total.Should().Be(5600m);
        harriers.PlacingSum.Should().Be(8);
        harriers.BestIndividualPlacing.Should().Be(2);
        harriers.Contributors.Should().BeEquivalentTo(
        [
            new { CompetitorRef = Competitor(2), Score = 3600m, Placing = 2 },
            new { CompetitorRef = Competitor(6), Score = 2000m, Placing = 6 },
        ], o => o.WithStrictOrdering());
        harriers.Members.Should().BeEquivalentTo(
        [
            new { CompetitorRef = Competitor(1), State = TeamContributionState.Ineligible },
            new { CompetitorRef = Competitor(2), State = TeamContributionState.Contributor },
            new { CompetitorRef = Competitor(6), State = TeamContributionState.Contributor },
        ]);

        this.finishedStandings = derived;

        // And the independent re-derivation still agrees with all of it.
        VerifyDerived(derived, leaderboard, "the finished standings");
    }

    // Declared team results, read from the standings query's declared section, equal the
    // derived standings field for field.
    [Then("^the declared team results equal the derived standings at that moment$")]
    public async Task ThenTheDeclaredTeamResultsEqualTheDerivedStandingsAtThatMoment()
    {
        var standings = await StandingsAsync();

        standings.Declared.Should().NotBeNull("finalisation is the declared section's only read surface");
        standings.Derived.Should().NotBeNull();

        var derived = standings.Derived!.Standings;
        var declared = standings.Declared!.Value;

        declared.Should().HaveCount(derived.Length);

        foreach (var i in Enumerable.Range(0, declared.Length))
        {
            var d = declared[i];
            var s = derived[i];

            d.TeamRef.Should().Be(s.TeamRef);
            d.Name.Should().Be(s.Name);
            d.Total.Should().Be(s.Total);
            d.Placing.Should().Be(s.Placing);
            d.PlacingSum.Should().Be(s.PlacingSum);
            d.BestIndividualPlacing.Should().Be(s.BestIndividualPlacing);

            d.Contributors.Should().HaveCount(s.Contributors.Length);
            foreach (var j in Enumerable.Range(0, d.Contributors.Length))
            {
                d.Contributors[j].CompetitorRef.Should().Be(s.Contributors[j].CompetitorRef);
                d.Contributors[j].Score.Should().Be(s.Contributors[j].Score);
                d.Contributors[j].Placing.Should().Be(s.Contributors[j].Placing);
            }
        }

        // The declaration froze the standings and re-derivation still matches; divergence needs a
        // later correction.
        standings.Derived.Should().BeEquivalentTo(this.finishedStandings, o => o.WithStrictOrdering());
    }

    // --------------------------------------------------------------- helpers

    private async Task TrickleInAsync((int Round, int Competitor)[] batch)
    {
        foreach (var (roundOrdinal, competitorOrdinal) in batch)
        {
            var groupId = await ResolveGroupIdAsync(roundOrdinal);
            var entryId = await ApiClient.PostCommandAsync<EntryId>(
                Client, "/open-entry",
                new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupId, Competitor(competitorOrdinal)));

            await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));

            // Every metric but flightTime is fixed to a value contributing
            // zero to the raw score (this file's header) — raw == flightTime.
            await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(FlightTimes[competitorOrdinal - 1]));
            await CaptureAsync(entryId, "startHeight", MeasuredValue.Of(0m));
            await CaptureAsync(entryId, "overflySeconds", MeasuredValue.Of(0m));
            await CaptureAsync(entryId, "touchedByCompetitor", MeasuredValue.Of(false));
            await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(100m)); // beyond the last row -> Rest(0)

            // NFR-4: right after each capture, standings must classify exactly the current leaderboard.
            this.snapshots.Add(new StandingsSnapshot(
                this.snapshots.Count + 1,
                roundOrdinal,
                competitorOrdinal,
                await LeaderboardAsync(),
                await StandingsAsync()));
        }
    }

    private CompetitorId Competitor(int ordinal) => this.competitors[ordinal - 1];

    private async Task<CompetitionScoreView> LeaderboardAsync() =>
        await ApiClient.GetAsync<CompetitionScoreView>(Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

    private async Task<TeamStandingsView> StandingsAsync() =>
        await ApiClient.GetAsync<TeamStandingsView>(Client, new Uri($"/competition-team-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

    private async Task<GroupId> ResolveGroupIdAsync(int roundOrdinal)
    {
        var key = (roundOrdinal, 1);
        if (this.groupIds.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var phase = view.Competition.Phases.Single();
        var round = phase.Rounds.Single(r => r.Ordinal == roundOrdinal);
        var group = round.TaskRounds.Single().Groups.Single();

        // One group per round is asserted, as every expected value relies on it.
        group.CompetitorRefs.Should().HaveCount(this.competitors.Count);

        this.groupIds[key] = group.Id;
        return group.Id;
    }

    /// <summary>
    /// The oracle: the classification the leaderboard implies, computed here rather than by
    /// the engine, so correct standings equal it field for field.
    /// </summary>
    private void VerifyDerived(TeamClassificationResult derived, CompetitionScoreView leaderboard, string because)
    {
        derived.Method.Should().Be(TeamClassificationEngine.MethodBestThreeScoreSum, because);
        derived.SourceClassification.Should().Be(TeamClassificationEngine.SourceCompetitionFinalAggregate, because);

        var expected = ExpectedStandings(leaderboard);
        derived.Standings.Should().BeEquivalentTo(expected, o => o.WithStrictOrdering(), because);
    }

    private List<TeamStanding> ExpectedStandings(CompetitionScoreView leaderboard)
    {
        var rows = leaderboard.Scores.ToDictionary(s => s.CompetitorRef);

        var standings = new List<TeamStanding>();

        foreach (var (name, members) in this.teams)
        {
            // A member counts only with a leaderboard score, a placing (not disqualified) and
            // eligibility to contribute.
            var candidates = new List<(CompetitorId Ref, decimal Score, int Placing)>();
            foreach (var (competitorRef, contributes) in members)
            {
                if (!rows.TryGetValue(competitorRef, out var row))
                {
                    continue;
                }

                if (row.Disqualified || row.Placing is not { } placing)
                {
                    continue;
                }

                if (!contributes)
                {
                    continue;
                }

                candidates.Add((competitorRef, row.Score, placing));
            }

            // The three highest scores, ties broken by better placing then competitor id.
            candidates.Sort((a, b) =>
            {
                var c = b.Score.CompareTo(a.Score);
                if (c != 0)
                {
                    return c;
                }

                c = a.Placing.CompareTo(b.Placing);
                if (c != 0)
                {
                    return c;
                }

                return a.Ref.Value.CompareTo(b.Ref.Value);
            });

            var chosen = candidates.Take(3).ToList();
            var chosenRefs = chosen.Select(c => c.Ref).ToHashSet();

            standings.Add(new TeamStanding
            {
                TeamRef = this.teamRefs[name],
                Name = name,
                Total = chosen.Sum(c => c.Score),
                Placing = 0, // assigned below, shared-place convention
                PlacingSum = chosen.Sum(c => c.Placing),
                BestIndividualPlacing = chosen.Count == 0 ? null : chosen.Min(c => c.Placing),
                Contributors = [.. chosen.Select(c => new TeamContributor
                {
                    CompetitorRef = c.Ref,
                    Score = c.Score,
                    Placing = c.Placing,
                })],
                Members = [.. members
                    .OrderBy(m => m.Ref.Value)
                    .Select(m => new TeamMemberContribution
                    {
                        CompetitorRef = m.Ref,
                        State = StateOf(rows, m, chosenRefs),
                    })],
            });
        }

        // Team order: Total desc, PlacingSum asc, BestIndividualPlacing asc (nulls last),
        // then name and id.
        standings.Sort((a, b) =>
        {
            var c = b.Total.CompareTo(a.Total);
            if (c != 0)
            {
                return c;
            }

            c = a.PlacingSum.CompareTo(b.PlacingSum);
            if (c != 0)
            {
                return c;
            }

            c = (a.BestIndividualPlacing, b.BestIndividualPlacing) switch
            {
                (null, null) => 0,
                (null, _) => 1,
                (_, null) => -1,
                var (x, y) => x.Value.CompareTo(y.Value),
            };
            if (c != 0)
            {
                return c;
            }

            c = string.CompareOrdinal(a.Name, b.Name);
            if (c != 0)
            {
                return c;
            }

            return a.TeamRef.Value.CompareTo(b.TeamRef.Value);
        });

        // Shared places: teams equal on every rung share the place, and the
        // next place skips the group size — RankingEngine's own convention.
        var placedStandings = new List<TeamStanding>(standings.Count);
        var place = 1;
        var i = 0;
        while (i < standings.Count)
        {
            var j = i + 1;
            while (j < standings.Count && SameRungs(standings[i], standings[j]))
            {
                j++;
            }

            foreach (var k in Enumerable.Range(i, j - i))
            {
                placedStandings.Add(standings[k] with { Placing = place });
            }

            place += j - i;
            i = j;
        }

        return placedStandings;
    }

    private static TeamContributionState StateOf(
        Dictionary<CompetitorId, CompetitorFinalScoreView> rows,
        (CompetitorId Ref, bool Contributes) member,
        HashSet<CompetitorId> chosen)
    {
        if (!rows.TryGetValue(member.Ref, out var row))
        {
            return TeamContributionState.NoScoreYet;
        }

        if (row.Disqualified)
        {
            return TeamContributionState.Disqualified;
        }

        if (!member.Contributes)
        {
            return TeamContributionState.Ineligible;
        }

        return chosen.Contains(member.Ref)
            ? TeamContributionState.Contributor
            : TeamContributionState.EligibleNotCounting;
    }

    private static bool SameRungs(TeamStanding a, TeamStanding b) =>
        a.Total == b.Total
        && a.PlacingSum == b.PlacingSum
        && a.BestIndividualPlacing.Equals(b.BestIndividualPlacing);

    private static async Task CaptureAsync(EntryId entryId, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, 1, metric, value));
}
