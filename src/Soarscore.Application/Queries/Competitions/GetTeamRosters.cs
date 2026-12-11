// Derived from the folded Competition. Scoring teams and protection groups are separate
// types so one cannot be read as the other; members are ordered by competitor id.

using System.Collections.Immutable;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>One scoring team's roster — members carry their contribution eligibility.</summary>
public sealed record ScoringTeamRosterView(
    ScoringTeamId TeamRef,
    string Name,
    ImmutableArray<ScoringTeamMemberView> Members);

public sealed record ScoringTeamMemberView(CompetitorId CompetitorRef, bool Contributes);

/// <summary>
/// One protection group's roster; bare refs, as protection carries no per-member data.
/// </summary>
public sealed record ProtectionGroupRosterView(
    ProtectionGroupId GroupRef,
    string Name,
    ScoringTeamId? ScoringTeamRef,
    ImmutableArray<CompetitorId> Members);

/// <summary>
/// Scoring teams and protection groups are separate: at most one team per competitor, any
/// number of protection groups.
/// </summary>
public sealed record TeamRostersView(
    ImmutableArray<ScoringTeamRosterView> ScoringTeams,
    ImmutableArray<ProtectionGroupRosterView> ProtectionGroups);

public readonly record struct GetTeamRosters(CompetitionId CompetitionRef) : IQuery<TeamRostersView>;

public sealed class GetTeamRostersHandler(IEventStore eventStore) : IQueryHandler<GetTeamRosters, TeamRostersView>
{
    public async Task<Result<TeamRostersView>> HandleAsync(GetTeamRosters query, CancellationToken cancellationToken)
    {
        var loaded = await CompetitionLoader.LoadAsync(eventStore, query.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<TeamRostersView>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var competition = loaded.Value.Competition;

        var scoringTeams = competition.ScoringTeams
            .Select(team => new ScoringTeamRosterView(
                team.Id,
                team.Name,
                [.. competition.ScoringTeamMemberships
                    .Where(m => m.TeamRef == team.Id)
                    .OrderBy(m => m.CompetitorRef.Value)
                    .Select(m => new ScoringTeamMemberView(m.CompetitorRef, m.Contributes))]))
            .ToImmutableArray();

        var protectionGroups = competition.ProtectionGroups
            .Select(group => new ProtectionGroupRosterView(
                group.Id,
                group.Name,
                group.ScoringTeamRef,
                [.. competition.ProtectionGroupMemberships
                    .Where(m => m.GroupRef == group.Id)
                    .Select(m => m.CompetitorRef)
                    .OrderBy(c => c.Value)]))
            .ToImmutableArray();

        return Result<TeamRostersView>.Success(new TeamRostersView(scoringTeams, protectionGroups));
    }
}
