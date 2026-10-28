// kanban/completed/ui_protect-scoring-team.md WI-2 — the ProtectScoringTeam
// decide. Fixtures are shared with TeamsDecideTests (promoted to internal for
// this file) so both suites drive the same real F3J corpus and decide path.

using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.SeedData;
using Xunit;
using static Soarscore.Domain.Tests.TeamsDecideTests;

namespace Soarscore.Domain.Tests;

public class ProtectScoringTeamDecideTests
{
    private static Competition WithMembers(
        Competition competition, ScoringTeamId teamRef, params CompetitorId[] members)
    {
        foreach (var member in members)
        {
            var assigned = competition.AssignScoringTeamMembership(member, teamRef, true, At);
            assigned.IsSuccess.Should().BeTrue(assigned.Code ?? "membership assigned");
            competition = competition.Apply(assigned.Value);
        }

        return competition;
    }

    private static Competition Withdrawn(Competition competition, CompetitorId competitorRef)
    {
        var withdrawn = competition.WithdrawCompetitor(competitorRef, At);
        withdrawn.IsSuccess.Should().BeTrue(withdrawn.Code ?? "withdrawn");
        return competition.Apply(withdrawn.Value);
    }

    private static Competition Fold(Competition competition, ProtectScoringTeamDecision decision)
    {
        foreach (var @event in decision.Events)
        {
            competition = Competition.Apply(competition, @event);
        }

        return competition;
    }

    [Fact]
    public void First_press_defines_one_linked_group_then_adds_every_live_member_in_number_order()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[1], competitors[0]);

        var groupId = ProtectionGroupId.New();
        var result = competition.ProtectScoringTeam(teamRef, groupId, At);

        result.IsSuccess.Should().BeTrue(result.Code ?? "protected");
        result.Value.GroupRef.Should().Be(groupId);
        result.Value.Events.Should().HaveCount(3);

        var defined = result.Value.Events[0].Should().BeOfType<ProtectionGroupDefined>().Which;
        defined.Group.Id.Should().Be(groupId);
        defined.Group.Name.Should().Be("Kahu (team)");
        defined.Group.ScoringTeamRef.Should().Be(teamRef);

        var adds = result.Value.Events.Skip(1)
            .Select(e => e.Should().BeOfType<ProtectionGroupMemberAdded>().Which)
            .ToArray();
        adds.Select(a => a.Membership.CompetitorRef).Should().Equal(competitors[0], competitors[1]);
        adds.Should().OnlyContain(a => a.Membership.GroupRef == groupId);
        result.Advisories.Should().BeEmpty();
    }

    [Fact]
    public void Second_press_is_a_clean_no_op_returning_the_linked_group()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0], competitors[1]);

        var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
        competition = Fold(competition, first.Value);

        var second = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        second.IsSuccess.Should().BeTrue(second.Code ?? "no-op succeeded");
        second.Value.Events.Should().BeEmpty();
        second.Value.GroupRef.Should().Be(first.Value.GroupRef);
        second.Advisories.Should().BeEmpty();
        competition.ProtectionGroups.Should().ContainSingle();
        competition.ProtectionGroupMemberships.Should().HaveCount(2);
    }

    [Fact]
    public void Top_up_adds_only_the_missing_member_and_leaves_the_group_and_name_alone()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0]);

        var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
        competition = Fold(competition, first.Value);

        competition = WithMembers(competition, teamRef, competitors[1]);
        var topUp = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        topUp.IsSuccess.Should().BeTrue(topUp.Code ?? "top-up succeeded");
        topUp.Value.GroupRef.Should().Be(first.Value.GroupRef);
        var add = topUp.Value.Events.Should().ContainSingle()
            .Which.Should().BeOfType<ProtectionGroupMemberAdded>().Which;
        add.Membership.CompetitorRef.Should().Be(competitors[1]);
        add.Membership.GroupRef.Should().Be(first.Value.GroupRef);
        competition.ProtectionGroups.Single().Name.Should().Be("Kahu (team)");
    }

    [Fact]
    public void Clearing_a_team_member_never_removes_the_protection_membership()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0], competitors[1]);

        var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
        competition = Fold(competition, first.Value);

        var cleared = competition.ClearScoringTeamMembership(competitors[1], At);
        cleared.IsSuccess.Should().BeTrue();
        competition = competition.Apply(cleared.Value);

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        press.IsSuccess.Should().BeTrue();
        press.Value.Events.Should().BeEmpty();
        competition.ProtectionGroupMemberships.Should().HaveCount(2);
        competition.ProtectionGroupMemberships.Select(m => m.CompetitorRef)
            .Should().Contain(competitors[1]);
    }

    [Fact]
    public void A_withdrawn_team_member_is_skipped_with_a_subject_bearing_advisory()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0], competitors[1]);

        var withdrawn = Withdrawn(competition, competitors[1]);
        competition = withdrawn;

        var result = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        result.IsSuccess.Should().BeTrue(result.Code ?? "protected");
        result.Value.Events.OfType<ProtectionGroupMemberAdded>()
            .Should().ContainSingle().Which.Membership.CompetitorRef.Should().Be(competitors[0]);
        result.Advisories.Should().ContainSingle();
        var advisory = result.Advisories[0];
        advisory.Code.Should().Be("protectScoringTeam.memberSkippedWithdrawn");
        advisory.Message.Should().Contain("Competitor #2");
        advisory.Subjects.Should().ContainSingle();
        advisory.Subjects![0].Kind.Should().Be("competitor");
        advisory.Subjects[0].Id.Should().Be(competitors[1].Value);
    }

    [Fact]
    public void A_withdrawn_member_already_in_the_group_is_not_advisory_noise()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0], competitors[1]);

        var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
        competition = Fold(competition, first.Value);

        competition = Withdrawn(competition, competitors[1]);

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        press.IsSuccess.Should().BeTrue();
        press.Value.Events.Should().BeEmpty();
        press.Advisories.Should().BeEmpty();
    }

    [Fact]
    public void A_team_with_no_live_members_is_refused_even_when_a_linked_group_exists()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0], competitors[1]);

        var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
        competition = Fold(competition, first.Value);

        competition = Withdrawn(competition, competitors[0]);
        competition = Withdrawn(competition, competitors[1]);

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        press.IsFailure.Should().BeTrue();
        press.Code.Should().Be("protectScoringTeam.noLiveMembers");
        competition.ProtectionGroupMemberships.Should().HaveCount(2);
    }

    [Fact]
    public void An_empty_team_is_refused_with_noLiveMembers()
    {
        var (competition, _) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");

        var result = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("protectScoringTeam.noLiveMembers");
    }

    [Fact]
    public void An_unknown_team_is_refused_with_teamNotFound()
    {
        var (competition, _) = UndrawnF3J();

        var result = competition.ProtectScoringTeam(ScoringTeamId.New(), ProtectionGroupId.New(), At);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("protectScoringTeam.teamNotFound");
    }

    [Fact]
    public void A_drawn_phase_refuses_even_a_would_be_no_op()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        var members = competition.Competitors.Take(2).Select(c => c.Id).ToArray();
        competition = WithMembers(competition, teamRef, members);

        var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
        competition = Fold(competition, first.Value);

        var drawn = competition.DrawPhase(1, [], At);
        drawn.IsSuccess.Should().BeTrue(drawn.Code ?? "drawn");
        competition = competition.Apply(drawn.Value);

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        press.IsFailure.Should().BeTrue();
        press.Code.Should().Be("protectScoringTeam.drawExists");
        competition.ProtectionGroups.Should().ContainSingle();
        competition.ProtectionGroupMemberships.Should().HaveCount(2);
    }

    [Fact]
    public void An_accepted_draw_refuses_and_a_rejected_draw_reopens()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 12);
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competition.Competitors[0].Id);

        var drawn = competition.DrawPhase(1, [], At);
        drawn.IsSuccess.Should().BeTrue();
        competition = competition.Apply(drawn.Value);

        var accepted = competition.AcceptDraw(At);
        accepted.IsSuccess.Should().BeTrue(accepted.Code ?? "accepted");
        competition = competition.Apply(accepted.Value);

        competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At)
            .Code.Should().Be("protectScoringTeam.drawExists");

        var rejected = competition.RejectDraw(false, "A late entrant must be included", At);
        rejected.IsSuccess.Should().BeTrue(rejected.Code ?? "rejected");
        competition = competition.Apply(rejected.Value);

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
        press.IsSuccess.Should().BeTrue(press.Code ?? "reopened");
    }

    [Fact]
    public void The_derived_name_uniquifies_case_insensitively_with_the_smallest_free_integer()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0]);

        (competition, _) = WithProtectionGroup(competition, "kahu (team)");
        (competition, _) = WithProtectionGroup(competition, "KAHU (TEAM) 2");

        var result = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        // Both candidates are taken case-insensitively, so the smallest free
        // integer is 3.
        result.Value.Events[0].Should().BeOfType<ProtectionGroupDefined>()
            .Which.Group.Name.Should().Be("Kahu (team) 3");
    }

    [Fact]
    public void A_base_name_taken_in_another_case_uniquifies_to_two()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0]);

        (competition, _) = WithProtectionGroup(competition, "kahu (team)");

        var result = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        result.Value.Events[0].Should().BeOfType<ProtectionGroupDefined>()
            .Which.Group.Name.Should().Be("Kahu (team) 2");
    }

    [Fact]
    public void A_free_base_name_is_used_even_when_a_numbered_sibling_exists()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0]);

        (competition, _) = WithProtectionGroup(competition, "Kahu (team) 2");

        var result = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        result.Value.Events[0].Should().BeOfType<ProtectionGroupDefined>()
            .Which.Group.Name.Should().Be("Kahu (team)");
    }

    [Fact]
    public void A_manually_defined_group_with_the_derived_name_is_not_adopted()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0]);
        (competition, var manualGroup) = WithProtectionGroup(competition, "Kahu (team)");

        var result = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        result.Value.GroupRef.Should().NotBe(manualGroup);
        var defined = result.Value.Events[0].Should().BeOfType<ProtectionGroupDefined>().Which;
        defined.Group.ScoringTeamRef.Should().Be(teamRef);
        defined.Group.Name.Should().Be("Kahu (team) 2");
    }

    [Fact]
    public void An_existing_linked_group_with_a_non_derived_name_is_found_by_link_and_topped_up()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0], competitors[1]);

        var legacyGroup = ProtectionGroupId.New();
        competition = competition.Apply(new ProtectionGroupDefined(
            new ProtectionGroup
            {
                Id = legacyGroup,
                Name = "Legacy Helpers",
                ScoringTeamRef = teamRef,
            },
            At));
        competition = competition.Apply(new ProtectionGroupMemberAdded(
            new ProtectionGroupMembership { CompetitorRef = competitors[0], GroupRef = legacyGroup }, At));

        competition.ProtectionGroups.Single(g => g.Id == legacyGroup)
            .ScoringTeamRef.Should().Be(teamRef);

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        press.IsSuccess.Should().BeTrue(press.Code ?? "topped up");
        press.Value.GroupRef.Should().Be(legacyGroup);
        press.Value.Events.Should().NotContain(e => e is ProtectionGroupDefined);
        press.Value.Events.Should().ContainSingle().Which.Should().BeOfType<ProtectionGroupMemberAdded>()
            .Which.Membership.CompetitorRef.Should().Be(competitors[1]);
    }

    [Fact]
    public void A_member_of_another_protection_group_is_still_added()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0]);
        (competition, var manualGroup) = WithProtectionGroup(competition);

        var added = competition.AddProtectionGroupMember(competitors[0], manualGroup, At);
        competition = competition.Apply(added.Value);

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        press.IsSuccess.Should().BeTrue();
        competition = Fold(competition, press.Value);
        competition.ProtectionGroupMemberships
            .Where(m => m.CompetitorRef == competitors[0])
            .Should().HaveCount(2);
    }

    [Fact]
    public void Protecting_a_non_first_scoring_team_creates_its_own_linked_group_with_only_its_members()
    {
        var competition = CompetitionAdopting(SeedF3J.Definition, 6);
        var competitors = competition.Competitors.Select(c => c.Id).ToArray();

        (competition, var first) = WithScoringTeam(competition, "Kahu");
        (competition, var second) = WithScoringTeam(competition, "Rangi");
        competition = WithMembers(competition, first, competitors[0], competitors[1]);
        competition = WithMembers(competition, second, competitors[2], competitors[3]);

        var firstPress = competition.ProtectScoringTeam(first, ProtectionGroupId.New(), At);
        firstPress.IsSuccess.Should().BeTrue(firstPress.Code ?? "the first team is protected");
        competition = Fold(competition, firstPress.Value);

        var secondPress = competition.ProtectScoringTeam(second, ProtectionGroupId.New(), At);

        secondPress.IsSuccess.Should().BeTrue(secondPress.Code ?? "the second team is protected");
        secondPress.Value.GroupRef.Should().NotBe(firstPress.Value.GroupRef,
            "protecting team B must not adopt team A's group");

        var folded = Fold(competition, secondPress.Value);
        folded.ProtectionGroups.Should().HaveCount(2);

        var secondGroup = folded.ProtectionGroups.Single(g => g.Id == secondPress.Value.GroupRef);
        secondGroup.Name.Should().Be("Rangi (team)");
        secondGroup.ScoringTeamRef.Should().Be(second);

        folded.ProtectionGroupMemberships
            .Where(m => m.GroupRef == secondGroup.Id)
            .Select(m => m.CompetitorRef)
            .Should().BeEquivalentTo([competitors[2], competitors[3]],
                "team B's group holds team B's members and nobody else's");

        folded.ProtectionGroupMemberships
            .Where(m => m.GroupRef == firstPress.Value.GroupRef)
            .Select(m => m.CompetitorRef)
            .Should().BeEquivalentTo([competitors[0], competitors[1]],
                "team A's group is untouched by team B's press");
    }

    [Fact]
    public void CompetitorNumber_order_diverging_from_Id_order_orders_adds_and_advisories_by_number()
    {
        var (competition, competitors) = CompetitionWithCompetitorNumberOrderDivergingFromIdOrder();

        // Registration order mints the IDs ascending but the numbers descending,
        // so any sort on CompetitorId would come out the other way round.
        competition.Competitors.Select(c => c.CompetitorNumber).Should().Equal(5, 4, 3, 2, 1);

        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(
            competition, teamRef, competitors[0], competitors[1], competitors[2], competitors[3]);
        competition = Withdrawn(competition, competitors[1]);
        competition = Withdrawn(competition, competitors[3]);

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        press.IsSuccess.Should().BeTrue(press.Code ?? "protected");

        // Live members are competitors[0] (#5) and competitors[2] (#3).
        press.Value.Events.OfType<ProtectionGroupMemberAdded>()
            .Select(e => e.Membership.CompetitorRef)
            .Should().Equal(competitors[2], competitors[0]);

        // Withdrawn non-members are competitors[3] (#2) and competitors[1] (#4).
        press.Advisories.Select(a => a.Subjects![0].Id)
            .Should().Equal(competitors[3].Value, competitors[1].Value);
    }

    [Fact]
    public void A_membership_whose_competitor_is_absent_is_ignored_with_no_advisory()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0]);

        // A corrupt stream: the membership names a competitor that was never
        // registered. It must not make the decide throw.
        competition = competition.Apply(new ScoringTeamMembershipAssigned(
            new ScoringTeamMembership
            {
                CompetitorRef = CompetitorId.New(),
                TeamRef = teamRef,
                Contributes = true,
            },
            At));

        var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        press.IsSuccess.Should().BeTrue(press.Code ?? "corrupt membership ignored");
        press.Advisories.Should().BeEmpty();
        press.Value.Events.OfType<ProtectionGroupMemberAdded>()
            .Should().ContainSingle().Which.Membership.CompetitorRef.Should().Be(competitors[0]);
    }

    [Fact]
    public void Advisories_are_ordered_by_competitor_number_and_identical_on_a_no_op()
    {
        var (competition, competitors) = UndrawnF3J();
        (competition, var teamRef) = WithScoringTeam(competition, "Kahu");
        competition = WithMembers(competition, teamRef, competitors[0], competitors[1], competitors[2]);
        competition = Withdrawn(competition, competitors[1]);
        competition = Withdrawn(competition, competitors[2]);

        var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
        first.Advisories.Select(a => a.Subjects![0].Id)
            .Should().Equal(competitors[1].Value, competitors[2].Value);

        competition = Fold(competition, first.Value);
        var second = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

        second.Value.Events.Should().BeEmpty();
        second.Advisories.Select(a => a.Code).Should().Equal(first.Advisories.Select(a => a.Code));
        second.Advisories.Select(a => a.Subjects![0].Id)
            .Should().Equal(first.Advisories.Select(a => a.Subjects![0].Id));
    }

    [Fact]
    public void Every_refusal_returns_no_decision_and_no_events()
    {
        var (competition, _) = UndrawnF3J();

        var result = competition.ProtectScoringTeam(ScoringTeamId.New(), ProtectionGroupId.New(), At);

        result.IsFailure.Should().BeTrue();
        competition.ProtectionGroups.Should().BeEmpty();
        competition.ProtectionGroupMemberships.Should().BeEmpty();
    }
}
