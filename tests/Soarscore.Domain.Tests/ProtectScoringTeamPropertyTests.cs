// kanban/completed/ui_protect-scoring-team.md WI-5 — the named property
// invariants (PT-1 … PT-7) over a competition built through the real decides.
// The scenarios drive the draw-independent surface only: a team, its
// memberships, some withdrawals, some manually defined protection groups
// whose names collide with the derived ones, and (for PT-3's containment half)
// a pre-linked group that already holds a member who is not on the team.
// Refusals (no live members) are outside the quantifier — the properties are
// stated "for any state where a press succeeds", so a scenario whose press is
// refused asserts only that no events were produced.

using System.Collections.Immutable;
using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class ProtectScoringTeamPropertyTests
{
    private static readonly DateTimeOffset At = new(2026, 9, 2, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The one edit that separates the two states PT-2 compares.</summary>
    private enum Transition
    {
        /// <summary>A competitor joins the team.</summary>
        Add,

        /// <summary>A member leaves the team.</summary>
        Clear,

        /// <summary>A member withdraws from the competition.</summary>
        Withdraw,
    }

    private sealed record Scenario(
        int CompetitorCount,
        string TeamName,
        int[] Members,
        int[] Withdrawn,
        string[] ManualGroupNames,
        Transition Transition,
        bool PreLinked);

    // ------------------------------------------------------------- generators

    private static readonly Gen<Scenario> ScenarioGen =
        from competitorCount in Gen.Int[2, 6]
        from teamName in Gen.OneOfConst("Kahu", "Rangi", "kahu", "KAHU")
        from perm in Gen.Shuffle(Enumerable.Range(0, competitorCount).ToArray())
        from withdrawnPerm in Gen.Shuffle(Enumerable.Range(0, competitorCount).ToArray())
        // One competitor is always left out of the team, so the "add" branch of
        // PT-2 has a non-member to add.
        from memberCount in Gen.Int[1, competitorCount - 1]
        from withdrawnCount in Gen.Int[0, memberCount]
        from manualCount in Gen.Int[0, 2]
        from transition in Gen.OneOfConst(Transition.Add, Transition.Clear, Transition.Withdraw)
        from preLinked in Gen.Bool
        select new Scenario(
            competitorCount,
            teamName,
            perm.Take(memberCount).ToArray(),
            perm.Take(memberCount)
                .Where(m => Array.IndexOf(withdrawnPerm, m) < withdrawnCount)
                .ToArray(),
            manualCount switch
            {
                0 => [],
                1 => [$"{teamName} (team)"],
                _ => [$"{teamName} (team)", $"{teamName.ToUpperInvariant()} (TEAM) 2"],
            },
            transition,
            preLinked);

    // ----------------------------------------------------------------- helpers

    private static (Competition Competition, ScoringTeamId TeamRef, CompetitorId[] Competitors) Build(Scenario scenario)
    {
        var competition = TeamsDecideTests.CompetitionAdopting(SeedF3J.Definition, scenario.CompetitorCount);
        var competitors = competition.Competitors.Select(c => c.Id).ToArray();

        var teamRef = ScoringTeamId.New();
        competition = competition.Apply(competition.DefineScoringTeam(teamRef, scenario.TeamName, At).Value);

        foreach (var member in scenario.Members)
        {
            competition = competition.Apply(
                competition.AssignScoringTeamMembership(competitors[member], teamRef, true, At).Value);
        }

        foreach (var withdrawn in scenario.Withdrawn)
        {
            competition = competition.Apply(competition.WithdrawCompetitor(competitors[withdrawn], At).Value);
        }

        foreach (var name in scenario.ManualGroupNames)
        {
            competition = competition.Apply(competition.DefineProtectionGroup(ProtectionGroupId.New(), name, At).Value);
        }

        if (scenario.PreLinked)
        {
            // A group already linked to the team, holding a member who is NOT
            // on the team: the non-virgin case PT-3's containment half is
            // about (the press tops it up; the extra member stays).
            var legacyGroup = ProtectionGroupId.New();
            competition = competition.Apply(new ProtectionGroupDefined(
                new ProtectionGroup { Id = legacyGroup, Name = "Legacy Helpers", ScoringTeamRef = teamRef }, At));
            var outsider = Spare(scenario);
            competition = competition.Apply(new ProtectionGroupMemberAdded(
                new ProtectionGroupMembership { CompetitorRef = competitors[outsider], GroupRef = legacyGroup }, At));
        }

        return (competition, teamRef, competitors);
    }

    /// <summary>The competitor who is on the field but not on the team.</summary>
    private static int Spare(Scenario scenario) =>
        Enumerable.Range(0, scenario.CompetitorCount).First(i => !scenario.Members.Contains(i));

    /// <summary>A live member of the team (not one of the withdrawn ones).</summary>
    private static int LiveMember(Scenario scenario) =>
        scenario.Members.First(i => !scenario.Withdrawn.Contains(i));

    private static Competition Fold(Competition competition, ProtectScoringTeamDecision decision)
    {
        foreach (var @event in decision.Events)
        {
            competition = Competition.Apply(competition, @event)!;
        }

        return competition;
    }

    private static ImmutableArray<CompetitorId> GroupMembers(Competition competition, ProtectionGroupId groupRef) =>
        competition.ProtectionGroupMemberships
            .Where(m => m.GroupRef == groupRef)
            .Select(m => m.CompetitorRef)
            .ToImmutableArray();

    private static ImmutableArray<CompetitorId> LiveTeamMembers(
        Competition competition, ScoringTeamId teamRef) =>
        competition.ScoringTeamMemberships
            .Where(m => m.TeamRef == teamRef)
            .Select(m => m.CompetitorRef)
            .Where(id => competition.Competitors.Any(c => c.Id == id && c.WithdrawnAt is null))
            .ToImmutableArray();

    private static ImmutableArray<CompetitorId> LiveGroupMembers(
        Competition competition, ProtectionGroupId groupRef) =>
        GroupMembers(competition, groupRef)
            .Where(id => competition.Competitors.Any(c => c.Id == id && c.WithdrawnAt is null))
            .ToImmutableArray();

    private static ImmutableArray<Guid> AdvisorySubjectIds(IReadOnlyList<Advisory> advisories) =>
        advisories.Select(a => a.Subjects!.Single().Id).ToImmutableArray();

    private static ImmutableArray<string> AdvisoryCodes(IReadOnlyList<Advisory> advisories) =>
        advisories.Select(a => a.Code).ToImmutableArray();

    // -------------------------------------------------------------- PT-1 … PT-7

    [Fact]
    public void PT1_a_second_press_is_a_no_op_with_the_same_group_and_advisories()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            if (first.IsFailure)
            {
                return;
            }

            var folded = Fold(competition, first.Value);
            var second = folded.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

            second.IsSuccess.Should().BeTrue();
            second.Value.Events.Should().BeEmpty();
            second.Value.GroupRef.Should().Be(first.Value.GroupRef);
            AdvisoryCodes(second.Advisories).Should().Equal(AdvisoryCodes(first.Advisories));
            AdvisorySubjectIds(second.Advisories).Should().Equal(AdvisorySubjectIds(first.Advisories));

            var after = Fold(folded, second.Value);
            after.ProtectionGroups.Should().BeEquivalentTo(folded.ProtectionGroups);
            after.ProtectionGroupMemberships.Should().BeEquivalentTo(folded.ProtectionGroupMemberships);
            after.ScoringTeamMemberships.Should().BeEquivalentTo(folded.ScoringTeamMemberships);
        });
    }

    [Fact]
    public void PT2_a_later_press_only_ever_adds_members()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, competitors) = Build(scenario);
            var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            if (first.IsFailure)
            {
                return;
            }

            var folded = Fold(competition, first.Value);
            var membersAfterFirst = GroupMembers(folded, first.Value.GroupRef);

            // The later state: one edit of the team or of the field.
            var later = scenario.Transition switch
            {
                Transition.Add => folded.Apply(
                    folded.AssignScoringTeamMembership(competitors[Spare(scenario)], teamRef, true, At).Value),
                Transition.Clear => folded.Apply(
                    folded.ClearScoringTeamMembership(competitors[LiveMember(scenario)], At).Value),
                _ => folded.Apply(
                    folded.WithdrawCompetitor(competitors[LiveMember(scenario)], At).Value),
            };

            var second = later.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            if (second.IsFailure)
            {
                // A refusal (no live members) returns no decision, so there is
                // no post-press member set to compare — outside the quantifier.
                return;
            }

            var afterSecond = Fold(later, second.Value);
            var membersAfterSecond = GroupMembers(afterSecond, second.Value.GroupRef);

            // A protection membership is never removed: the group only ever
            // gains, whether the team grew, shrank or lost a member.
            membersAfterSecond.Should().Contain(membersAfterFirst);
            second.Value.Events.Should().NotContain(e => e is ProtectionGroupMemberRemoved);
            first.Value.Events.Should().NotContain(e => e is ProtectionGroupMemberRemoved);
        });
    }

    [Fact]
    public void PT3_a_virgin_group_holds_exactly_the_live_team_members()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            if (press.IsFailure)
            {
                return;
            }

            var folded = Fold(competition, press.Value);
            var liveGroupMembers = LiveGroupMembers(folded, press.Value.GroupRef);
            var liveTeamMembers = LiveTeamMembers(folded, teamRef);

            // Containment always: every live team member is kept apart.
            liveTeamMembers.Should().BeSubsetOf(liveGroupMembers);

            // Equality holds only for a VIRGIN group — one this command
            // created, with no manual edit and no team departure since. A
            // pre-linked group keeps its extra members by design (D1/D6).
            if (!scenario.PreLinked)
            {
                liveGroupMembers.Should().BeEquivalentTo(liveTeamMembers);
            }
        });
    }

    [Fact]
    public void PT4_the_decision_is_invariant_under_permuting_the_input_arrays()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var permuted = competition with
            {
                ScoringTeamMemberships = competition.ScoringTeamMemberships.Reverse().ToImmutableArray(),
                ProtectionGroups = competition.ProtectionGroups.Reverse().ToImmutableArray(),
                ProtectionGroupMemberships = competition.ProtectionGroupMemberships.Reverse().ToImmutableArray(),
                Competitors = competition.Competitors.Reverse().ToImmutableArray(),
            };

            // The minted id is an input to the decide, so both presses use the
            // same one — the decision must be invariant, not merely similar.
            var minted = ProtectionGroupId.New();
            var straight = competition.ProtectScoringTeam(teamRef, minted, At);
            var shuffled = permuted.ProtectScoringTeam(teamRef, minted, At);

            straight.IsSuccess.Should().Be(shuffled.IsSuccess);
            if (straight.IsFailure)
            {
                return;
            }

            straight.Value.GroupRef.Should().Be(shuffled.Value.GroupRef);
            straight.Value.Events.Select(e => e.GetType()).Should().Equal(shuffled.Value.Events.Select(e => e.GetType()));
            straight.Value.Events.OfType<ProtectionGroupDefined>().Select(e => e.Group.Name)
                .Should().Equal(shuffled.Value.Events.OfType<ProtectionGroupDefined>().Select(e => e.Group.Name));
            straight.Value.Events.OfType<ProtectionGroupMemberAdded>().Select(e => e.Membership.CompetitorRef)
                .Should().Equal(shuffled.Value.Events.OfType<ProtectionGroupMemberAdded>().Select(e => e.Membership.CompetitorRef));
            AdvisoryCodes(straight.Advisories).Should().Equal(AdvisoryCodes(shuffled.Advisories));
            AdvisorySubjectIds(straight.Advisories).Should().Equal(AdvisorySubjectIds(shuffled.Advisories));
        });
    }

    [Fact]
    public void PT5_the_derived_name_is_free_and_the_smallest_free_numbered_sibling()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            if (press.IsFailure)
            {
                return;
            }

            var defined = press.Value.Events.OfType<ProtectionGroupDefined>().SingleOrDefault();
            if (defined is null)
            {
                // A pre-linked group is found by the link and keeps its own
                // name — no name is derived on a top-up.
                return;
            }

            var name = defined.Group.Name;
            var baseName = $"{scenario.TeamName} (team)";
            var taken = competition.ProtectionGroups.Select(g => g.Name).ToList();

            if (name.Equals(baseName, StringComparison.OrdinalIgnoreCase))
            {
                // The base was free, so it is the name taken.
                taken.Should().NotContain(x => x.Equals(baseName, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                var suffix = name[(baseName.Length + 1)..];
                suffix.Should().MatchRegex("^[0-9]+$");
                var n = int.Parse(suffix, CultureInfo.InvariantCulture);
                n.Should().BeGreaterThanOrEqualTo(2);

                // The base was taken (case-insensitively) and every smaller
                // numbered sibling was taken too: n is the smallest free one.
                taken.Should().Contain(x => x.Equals(baseName, StringComparison.OrdinalIgnoreCase));
                for (var m = 2; m < n; m++)
                {
                    taken.Should().Contain(x => x.Equals($"{baseName} {m}", StringComparison.OrdinalIgnoreCase));
                }
            }

            // The derived name never collides with a pre-existing group.
            taken.Should().NotContain(x => x.Equals(name, StringComparison.OrdinalIgnoreCase));
        });
    }

    [Fact]
    public void PT6_the_events_are_well_formed()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            if (press.IsFailure)
            {
                return;
            }

            var events = press.Value.Events;
            events.Length.Should().BeLessThanOrEqualTo(1 + LiveTeamMembers(competition, teamRef).Length);

            // No other event kinds: a define (at most one, first) and adds.
            events.Should().OnlyContain(e => e is ProtectionGroupDefined || e is ProtectionGroupMemberAdded);

            var defines = events.OfType<ProtectionGroupDefined>().ToArray();
            defines.Length.Should().BeLessThanOrEqualTo(1);
            if (defines.Length == 1)
            {
                events[0].Should().BeOfType<ProtectionGroupDefined>();
                defines[0].Group.Id.Should().Be(press.Value.GroupRef);
                defines[0].Group.ScoringTeamRef.Should().Be(teamRef);
            }

            var adds = events.OfType<ProtectionGroupMemberAdded>().ToArray();
            adds.Should().OnlyContain(a => a.Membership.GroupRef == press.Value.GroupRef);
            adds.Select(a => a.Membership.CompetitorRef).Should().OnlyHaveUniqueItems();
            adds.Should().OnlyContain(a => competition.Competitors
                .Any(c => c.Id == a.Membership.CompetitorRef && c.WithdrawnAt == null));
        });
    }

    [Fact]
    public void PT7_the_advisories_name_exactly_the_withdrawn_non_members()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            if (press.IsFailure)
            {
                return;
            }

            var folded = Fold(competition, press.Value);
            var groupMembers = GroupMembers(folded, press.Value.GroupRef);
            var expected = competition.ScoringTeamMemberships
                .Where(m => m.TeamRef == teamRef)
                .Select(m => m.CompetitorRef)
                .Where(id => competition.Competitors.Any(c => c.Id == id && c.WithdrawnAt is not null))
                .Where(id => !groupMembers.Contains(id))
                .Select(id => id.Value)
                .OrderBy(id => id)
                .ToImmutableArray();

            AdvisoryCodes(press.Advisories)
                .Should().OnlyContain(c => c == "protectScoringTeam.memberSkippedWithdrawn");
            press.Advisories.Should().OnlyContain(a => a.Subjects!.Count == 1);
            press.Advisories.Should().OnlyContain(a => a.Subjects![0].Kind == "competitor");
            AdvisorySubjectIds(press.Advisories).Should().BeEquivalentTo(expected);
        });
    }
}
