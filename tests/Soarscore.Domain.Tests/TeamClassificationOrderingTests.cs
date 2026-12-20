using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Which three members count, how their states read, and how teams tie: total, placing sum,
/// best placing, then name and id, sharing a place only when every rung is equal.</summary>
public class TeamClassificationOrderingTests
{
    private static ScoringTeamId TeamId(int n) => new(new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, (byte)n));

    private static CompetitorId Comp(int n) => new(new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, (byte)n));

    private static ScoringTeam Team(int id, string name) => new() { Id = TeamId(id), Name = name };

    private static ScoringTeamMembership Member(int competitor, int team, bool contributes = true) =>
        new() { CompetitorRef = Comp(competitor), TeamRef = TeamId(team), Contributes = contributes };

    private static readonly TeamClassificationConfiguration Config = new()
    {
        Enabled = true,
        Method = TeamClassificationEngine.MethodBestThreeScoreSum,
    };

    /// <summary>An individual result with the given score and placing per competitor, not derived by ranking.</summary>
    private static CompetitionResult Individual(params (int Competitor, decimal Score, int Placing)[] rows) => new(
        Scores: rows.ToImmutableDictionary(
            r => Comp(r.Competitor).ToString(),
            r => new FinalCompetitorScore(Comp(r.Competitor).ToString(), r.Score, r.Score, 0m, false)),
        Placings: rows.ToImmutableDictionary(r => Comp(r.Competitor).ToString(), r => r.Placing));

    private static ImmutableArray<TeamStanding> Classify(
        CompetitionResult individual, ScoringTeam[] teams, ScoringTeamMembership[] memberships)
    {
        var result = TeamClassificationEngine.Classify(individual, [.. teams], [.. memberships], Config);
        result.IsSuccess.Should().BeTrue(result.IsSuccess ? string.Empty : result.Code);
        return result.Value.Standings;
    }

    [Fact]
    public void The_three_highest_scores_count_even_when_a_lower_score_holds_a_better_placing()
    {
        var individual = Individual((1, 500m, 4), (2, 400m, 3), (3, 300m, 2), (4, 200m, 1));

        var team = Classify(individual, [Team(1, "Alpha")], [Member(1, 1), Member(2, 1), Member(3, 1), Member(4, 1)]).Single();

        team.Total.Should().Be(1200m);
        team.Contributors.Select(c => c.CompetitorRef).Should().Equal(Comp(1), Comp(2), Comp(3));
        team.Members.Select(m => m.State).Should().Equal(
            TeamContributionState.Contributor, TeamContributionState.Contributor,
            TeamContributionState.Contributor, TeamContributionState.EligibleNotCounting);
    }

    [Fact]
    public void Equal_scores_are_split_by_the_better_placing_before_the_competitor_id()
    {
        var individual = Individual((1, 300m, 2), (2, 300m, 3), (3, 300m, 4), (4, 300m, 1));

        var team = Classify(individual, [Team(1, "Alpha")], [Member(1, 1), Member(2, 1), Member(3, 1), Member(4, 1)]).Single();

        team.Contributors.Select(c => c.CompetitorRef).Should().Equal(Comp(4), Comp(1), Comp(2));
        team.PlacingSum.Should().Be(6);
    }

    [Fact]
    public void Equal_scores_and_placings_are_split_by_competitor_id()
    {
        var individual = Individual((4, 300m, 1), (2, 300m, 1), (3, 300m, 1), (1, 300m, 1));

        var team = Classify(individual, [Team(1, "Alpha")], [Member(4, 1), Member(2, 1), Member(3, 1), Member(1, 1)]).Single();

        team.Contributors.Select(c => c.CompetitorRef).Should().Equal(Comp(1), Comp(2), Comp(3));
    }

    [Fact]
    public void A_competitor_with_two_membership_rows_contributes_if_any_row_says_so()
    {
        var individual = Individual((1, 300m, 1));

        var team = Classify(individual, [Team(1, "Alpha")], [Member(1, 1, contributes: false), Member(1, 1, contributes: true)]).Single();

        team.Members.Single().State.Should().Be(TeamContributionState.Contributor);
        team.Total.Should().Be(300m);
    }

    [Fact]
    public void Members_are_listed_in_competitor_id_order_whatever_order_they_joined()
    {
        var individual = Individual((1, 300m, 1), (2, 200m, 2), (3, 100m, 3));

        var team = Classify(individual, [Team(1, "Alpha")], [Member(3, 1), Member(1, 1), Member(2, 1)]).Single();

        team.Members.Select(m => m.CompetitorRef).Should().Equal(Comp(1), Comp(2), Comp(3));
    }

    [Fact]
    public void Teams_level_on_total_and_placing_sum_are_ordered_by_their_best_individual_placing()
    {
        // Both teams total 600 and sum placings to 6, but Bravo holds the individual placed 1st.
        var individual = Individual((1, 300m, 1), (2, 300m, 5), (3, 300m, 2), (4, 300m, 4));

        var standings = Classify(
            individual,
            [Team(1, "Alpha"), Team(2, "Bravo")],
            [Member(3, 1), Member(4, 1), Member(1, 2), Member(2, 2)]);

        standings.Select(s => s.Name).Should().Equal("Bravo", "Alpha");
        standings.Select(s => s.Placing).Should().Equal(1, 2);
    }

    [Fact]
    public void Teams_equal_on_every_result_rung_share_a_place_ordered_by_name_then_by_id()
    {
        var individual = Individual((1, 300m, 1), (2, 300m, 1), (3, 300m, 1));

        var byName = Classify(individual, [Team(1, "Bravo"), Team(2, "Alpha")], [Member(1, 1), Member(2, 2)]);
        var byId = Classify(individual, [Team(2, "Same"), Team(1, "Same")], [Member(1, 1), Member(2, 2)]);

        byName.Select(s => s.Name).Should().Equal("Alpha", "Bravo");
        byName.Select(s => s.Placing).Should().Equal(1, 1);
        byId.Select(s => s.TeamRef).Should().Equal(TeamId(1), TeamId(2));
    }

    [Fact]
    public void A_shared_place_skips_the_size_of_the_tied_group_wherever_the_group_sits()
    {
        var individual = Individual((1, 900m, 1), (2, 500m, 2), (3, 500m, 2), (4, 100m, 4));

        var standings = Classify(
            individual,
            [Team(1, "A"), Team(2, "B"), Team(3, "C"), Team(4, "D")],
            [Member(1, 1), Member(2, 2), Member(3, 3), Member(4, 4)]);

        standings.Select(s => s.Placing).Should().Equal(1, 2, 2, 4);
    }

    [Fact]
    public void Teams_with_different_totals_never_share_a_place_even_when_their_placing_sum_and_best_placing_are_equal()
    {
        var individual = Individual((1, 500m, 1), (2, 400m, 1));

        var standings = Classify(individual, [Team(1, "A"), Team(2, "B")], [Member(1, 1), Member(2, 2)]);

        standings.Select(s => s.Placing).Should().Equal(1, 2);
    }

    [Fact]
    public void Teams_with_equal_totals_but_different_placing_sums_never_share_a_place_even_when_their_best_placing_is_equal()
    {
        var individual = Individual((1, 500m, 1), (2, 500m, 1), (3, 500m, 1), (4, 500m, 3));

        var standings = Classify(
            individual, [Team(1, "A"), Team(2, "B")], [Member(1, 1), Member(3, 1), Member(2, 2), Member(4, 2)]);

        standings.Select(s => s.Name).Should().Equal("A", "B");
        standings.Select(s => s.Placing).Should().Equal(1, 2);
    }
}
