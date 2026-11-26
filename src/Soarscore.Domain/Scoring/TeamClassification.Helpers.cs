using System.Collections.Immutable;
using Soarscore.Domain.Competitions;

namespace Soarscore.Domain.Scoring;

public static partial class TeamClassificationEngine
{
    // Eligibility: Contributes is the defending-champion switch. The decide
    // functions and fold guarantee at most one membership per competitor, so
    // grouping is purely defensive, with OR so no input order can leak into the
    // outcome.
    private static Dictionary<ScoringTeamId, List<Member>> GroupMembersByTeam(
        ImmutableArray<ScoringTeamMembership> memberships) =>
        memberships
            .GroupBy(m => m.TeamRef)
            .ToDictionary(
                g => g.Key,
                g => g
                    .GroupBy(m => m.CompetitorRef)
                    .Select(c => new Member(c.Key, Eligible: c.Any(m => m.Contributes)))
                    .ToList());

    // The up-to-three contributors: the highest aggregate scores among eligible
    // members holding a competition placing, refined on ties by the better
    // competition placing then competitor id, so no input order can decide.
    private static List<Candidate> SelectContributors(
        CompetitionResult individual, List<Member> members)
    {
        var candidates = new List<Candidate>();
        foreach (var member in members)
        {
            var refString = member.Ref.ToString();
            if (!individual.Scores.TryGetValue(refString, out var final))
                continue;
            if (final.Disqualified)
                continue;
            if (!member.Eligible)
                continue;
            if (!individual.Placings.TryGetValue(refString, out var placing))
                continue;
            candidates.Add(new Candidate(member.Ref, final.Score, placing));
        }

        candidates.Sort((a, b) =>
        {
            var c = b.Score.CompareTo(a.Score);
            if (c != 0)
                return c;
            c = a.Placing.CompareTo(b.Placing);
            if (c != 0)
                return c;
            return a.Ref.Value.CompareTo(b.Ref.Value);
        });

        return [.. candidates.Take(ContributorCount)];
    }

    // One team's standing: its contributors, member states, and totals, with
    // Placing left at 0 to be assigned after the field is ordered.
    private static TeamStanding BuildTeamStanding(
        CompetitionResult individual, ScoringTeam team, List<Member> members)
    {
        var chosen = SelectContributors(individual, members);

        var contributorStates = chosen
            .Select(c => new TeamContributor
            {
                CompetitorRef = c.Ref,
                Score = c.Score,
                Placing = c.Placing,
            })
            .ToImmutableArray();

        var chosenRefs = chosen.Select(c => c.Ref).ToHashSet();

        var memberStates = members
            .OrderBy(m => m.Ref.Value)
            .Select(m => new TeamMemberContribution
            {
                CompetitorRef = m.Ref,
                State = StateOf(individual, m, chosenRefs),
            })
            .ToImmutableArray();

        return new TeamStanding
        {
            TeamRef = team.Id,
            Name = team.Name,
            Total = chosen.Sum(c => c.Score),
            Placing = 0, // assigned below, shared-place convention
            PlacingSum = chosen.Sum(c => c.Placing),
            BestIndividualPlacing = chosen.Count == 0 ? null : chosen.Min(c => c.Placing),
            Contributors = contributorStates,
            Members = memberStates,
        };
    }

    private static int CompareStandings(TeamStanding a, TeamStanding b)
    {
        var c = b.Total.CompareTo(a.Total);
        if (c != 0)
            return c;
        c = a.PlacingSum.CompareTo(b.PlacingSum);
        if (c != 0)
            return c;
        c = CompareBestPlacing(a.BestIndividualPlacing, b.BestIndividualPlacing);
        if (c != 0)
            return c;
        c = string.CompareOrdinal(a.Name, b.Name);
        if (c != 0)
            return c;
        return a.TeamRef.Value.CompareTo(b.TeamRef.Value);
    }

    // Shared-place convention identical to RankingEngine: teams equal on every
    // rung share the place, and the next place skips the group size.
    private static ImmutableArray<TeamStanding> AssignTeamPlaces(List<TeamStanding> standings)
    {
        var placed = ImmutableArray.CreateBuilder<TeamStanding>(standings.Count);
        var place = 1;
        var i = 0;
        while (i < standings.Count)
        {
            var j = i + 1;
            while (j < standings.Count && SameRungs(standings[i], standings[j]))
                j++;

            foreach (var standing in standings.GetRange(i, j - i))
                placed.Add(standing with { Placing = place });

            place += j - i;
            i = j;
        }

        return placed.MoveToImmutable();
    }
}
