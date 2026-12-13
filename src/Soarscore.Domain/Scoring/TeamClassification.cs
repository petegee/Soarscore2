// Team standings derived only from the final individual result and memberships. Total is the best
// three aggregates; a withdrawn member whose score and placing stand keeps contributing.

using System.Collections.Immutable;
using Soarscore.Domain.Competitions;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// Why a member is or is not counting toward the team total.
/// </summary>
public enum TeamContributionState
{
    /// <summary>One of the (up to three) members whose scores form the Total.</summary>
    Contributor,

    /// <summary>Eligible (<c>Contributes</c>) with a competition placing, but outside the top three.</summary>
    EligibleNotCounting,

    /// <summary>
    /// Membership says <c>Contributes == false</c> — the defending-champion-style
    /// member who competes alongside their team without contributing to it.
    /// </summary>
    Ineligible,

    /// <summary>The individual classification carries no score for this member yet.</summary>
    NoScoreYet,

    /// <summary>The member's final score is flagged disqualified — no placing, cannot contribute.</summary>
    Disqualified,
}

/// <summary>One counting member: their individual aggregate and competition placing.</summary>
public sealed record TeamContributor
{
    public required CompetitorId CompetitorRef { get; init; }

    public required decimal Score { get; init; }

    public required int Placing { get; init; }
}

/// <summary>Every team member, with the state explaining their (non-)contribution.</summary>
public sealed record TeamMemberContribution
{
    public required CompetitorId CompetitorRef { get; init; }

    public required TeamContributionState State { get; init; }
}

/// <summary>One team's derived standing in the classification.</summary>
public sealed record TeamStanding
{
    public required ScoringTeamId TeamRef { get; init; }

    public required string Name { get; init; }

    /// <summary>Sum of contributor scores; 0 when the team has no contributors.</summary>
    public required decimal Total { get; init; }

    /// <summary>
    /// Shared places as in <see cref="RankingEngine"/>: the next place skips the group size.
    /// </summary>
    public required int Placing { get; init; }

    /// <summary>Sum of contributor placings — the first team tie-break rung; 0 when there are no contributors.</summary>
    public required int PlacingSum { get; init; }

    /// <summary>The best (lowest) contributor placing — the second tie-break rung; null when there are no contributors.</summary>
    public required int? BestIndividualPlacing { get; init; }

    /// <summary>The counting members, best first.</summary>
    public required ImmutableArray<TeamContributor> Contributors { get; init; }

    /// <summary>Every member of the team, ordered by competitor id.</summary>
    public required ImmutableArray<TeamMemberContribution> Members { get; init; }
}

/// <summary>The full derived team classification for a competition.</summary>
public sealed record TeamClassificationResult
{
    /// <summary>
    /// Every defined team, in classification order. Empty when classification
    /// is disabled or never configured — a state, not an error.
    /// </summary>
    public required ImmutableArray<TeamStanding> Standings { get; init; }

    /// <summary>The classification method the standings were computed with (result metadata, paper §Option 2 risk table).</summary>
    public required string Method { get; init; }

    /// <summary>
    /// Which individual classification the standings derive from. Held as data so that other sources
    /// can be added without reshaping the record.
    /// </summary>
    public required string SourceClassification { get; init; }
}

/// <summary>
/// Classifies scoring teams from an already-ranked individual result.
/// </summary>
public static partial class TeamClassificationEngine
{
    /// <summary>The one MVP member of the closed method vocabulary (owner decision 7).</summary>
    public const string MethodBestThreeScoreSum = "bestThreeScoreSum";

    /// <summary>The competition-scope final aggregate — the MVP's only classification source.</summary>
    public const string SourceCompetitionFinalAggregate = "competitionFinalAggregate";

    /// <summary>How many of a team's eligible members count toward the Total (MVP: fixed at three).</summary>
    private const int ContributorCount = 3;

    private readonly record struct Member(CompetitorId Ref, bool Eligible);

    private readonly record struct Candidate(CompetitorId Ref, decimal Score, int Placing);

    /// <summary>
    /// Derive team standings from the ranked individual result; each competitor has at most one
    /// membership, and <paramref name="config"/> is null until first configured.
    /// </summary>
    public static Result<TeamClassificationResult> Classify(
        CompetitionResult individual,
        ImmutableArray<ScoringTeam> teams,
        ImmutableArray<ScoringTeamMembership> memberships,
        TeamClassificationConfiguration? config)
    {
        ArgumentNullException.ThrowIfNull(individual);

        // Disabled or unconfigured gives empty standings, not an error, so the method is not checked.
        if (config is null || !config.Enabled)
        {
            return Result<TeamClassificationResult>.Success(new TeamClassificationResult
            {
                Standings = [],
                Method = config?.Method ?? string.Empty,
                SourceClassification = SourceCompetitionFinalAggregate,
            });
        }

        // Forward-compat guard: a token this build does not know must never be
        // silently misinterpreted as some other policy.
        if (!string.Equals(config.Method, MethodBestThreeScoreSum, StringComparison.Ordinal))
        {
            return Result<TeamClassificationResult>.Failure(
                "teamClassification.unknownMethod",
                $"Team classification method '{config.Method}' is not known to this build; "
                + $"the only supported method is '{MethodBestThreeScoreSum}'.");
        }

        var membersByTeam = GroupMembersByTeam(memberships);

        var standings = new List<TeamStanding>(teams.Length);
        foreach (var team in teams)
        {
            var members = membersByTeam.TryGetValue(team.Id, out var found)
                ? found
                : [];

            standings.Add(BuildTeamStanding(individual, team, members));
        }

        // Total, placing sum, best placing (nulls last), then name and id only to order a shared place.
        standings.Sort(CompareStandings);
        var placed = AssignTeamPlaces(standings);

        return Result<TeamClassificationResult>.Success(new TeamClassificationResult
        {
            Standings = placed,
            Method = config.Method,
            SourceClassification = SourceCompetitionFinalAggregate,
        });
    }

    private static TeamContributionState StateOf(
        CompetitionResult individual, Member member, HashSet<CompetitorId> chosen)
    {
        if (!individual.Scores.TryGetValue(member.Ref.ToString(), out var final))
            return TeamContributionState.NoScoreYet;

        if (final.Disqualified)
            return TeamContributionState.Disqualified;

        if (!member.Eligible)
            return TeamContributionState.Ineligible;

        return chosen.Contains(member.Ref)
            ? TeamContributionState.Contributor
            : TeamContributionState.EligibleNotCounting;
    }

    /// <summary>ASC with nulls last — null means "no contributor placing to compare".</summary>
    private static int CompareBestPlacing(int? a, int? b)
    {
        if (a.HasValue && b.HasValue)
        {
            return a.Value.CompareTo(b.Value);
        }

        if (a.HasValue)
        {
            return -1;
        }

        return b.HasValue ? 1 : 0;
    }

    private static bool SameRungs(TeamStanding a, TeamStanding b) =>
        a.Total == b.Total
        && a.PlacingSum == b.PlacingSum
        && a.BestIndividualPlacing.Equals(b.BestIndividualPlacing);
}
