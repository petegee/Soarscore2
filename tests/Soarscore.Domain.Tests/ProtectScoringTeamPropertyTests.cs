// kanban/completed/rem_protect-scoring-team-test-coverage-gaps.md — the named
// property invariants of the ProtectScoringTeam decide, over a competition
// built through the real decides.
//
// The generators are built to reach the cases the 2026-10-27 retrospective
// found missing, and each one is listed in the generator comment below:
// 2-16 competitors, competitor numbers deliberately out of step with
// registration (ID) order, one or more scoring teams, a withdrawn member
// already inside the linked group, a team member who also sits in another
// protection group, colliding group names, and drawn/unknown/empty-team states
// for the refusal branch.
//
// No property returns early on a refusal it did not expect: the first-press
// properties generate at least one live member, so success is asserted
// outright; PT2 and PT8 derive the expected branch from the state and assert
// both the outcome and the refusal code. A silently refused scenario can no
// longer satisfy any of them.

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

    private const string WithdrawnSkipped = "protectScoringTeam.memberSkippedWithdrawn";
    private const string DrawExists = "protectScoringTeam.drawExists";
    private const string TeamNotFound = "protectScoringTeam.teamNotFound";
    private const string NoLiveMembers = "protectScoringTeam.noLiveMembers";

    private static readonly string[] TeamNamePool = ["Kahu", "Rangi", "Tui"];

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

    /// <summary>
    /// One single-team state. <paramref name="NumberOrder"/> holds each
    /// competitor's number in registration order, so number order and ID order
    /// routinely disagree (A3). <see cref="Members"/>, <see cref="Withdrawn"/>
    /// and <see cref="Spare"/> are indexes into that registration order.
    /// </summary>
    private sealed record Scenario(
        int[] NumberOrder,
        string TeamName,
        int[] Members,
        int[] Withdrawn,
        string[] ManualGroupNames,
        Transition Transition,
        bool PreLinked,
        bool WithdrawnInGroup,
        bool MemberInOtherGroup)
    {
        public int CompetitorCount => NumberOrder.Length;

        /// <summary>The BDD/A5 branch is only buildable when a member withdrew.</summary>
        public bool HasWithdrawnMemberInGroup => WithdrawnInGroup && Withdrawn.Length > 0;
    }

    /// <summary>
    /// A state with two or three scoring teams; <see cref="Pressed"/> is always
    /// a non-first team. <see cref="TeamOf"/> is the team index per competitor,
    /// or -1 for a competitor on no team.
    /// </summary>
    private sealed record MultiTeamScenario(
        int[] NumberOrder,
        string[] TeamNames,
        int[] TeamOf,
        int[] Withdrawn,
        int Pressed,
        bool PressedLinked,
        bool OtherLinked);

    // ------------------------------------------------------------- generators

    /// <summary>
    /// Numbers 1..count in an order that is never ascending, so sorting by
    /// number and sorting by ID (registration order) always disagree somewhere.
    /// </summary>
    private static Gen<int[]> ShuffledNumbers(int count) =>
        Gen.Shuffle(Enumerable.Range(1, count).ToArray())
            .Where(numbers => !numbers.SequenceEqual(numbers.Order()));

    /// <summary>
    /// Single-team states. Always leaves one competitor off the team (so the
    /// "add" transition has someone to add) and at least one team member live
    /// (so the first press must succeed).
    /// </summary>
    private static readonly Gen<Scenario> ScenarioGen =
        from competitorCount in Gen.Int[2, 16]
        from numbers in ShuffledNumbers(competitorCount)
        from teamName in Gen.OneOfConst("Kahu", "Rangi", "kahu", "KAHU")
        from perm in Gen.Shuffle(Enumerable.Range(0, competitorCount).ToArray())
        from withdrawnPerm in Gen.Shuffle(Enumerable.Range(0, competitorCount).ToArray())
        from memberCount in Gen.Int[1, competitorCount - 1]
        from withdrawnCount in Gen.Int[0, memberCount - 1]
        from manualCount in Gen.Int[0, 2]
        from transition in Gen.OneOfConst(Transition.Add, Transition.Clear, Transition.Withdraw)
        from preLinked in Gen.Bool
        from withdrawnInGroup in Gen.Bool
        from memberInOtherGroup in Gen.Bool
        select new Scenario(
            numbers,
            teamName,
            [.. perm.Take(memberCount)],
            [.. perm.Take(memberCount).Where(m => Array.IndexOf(withdrawnPerm, m) < withdrawnCount)],
            manualCount switch
            {
                0 => [],
                1 => [$"{teamName} (team)"],
                _ => [$"{teamName} (team)", $"{teamName.ToUpperInvariant()} (TEAM) 2"],
            },
            transition,
            preLinked,
            withdrawnInGroup,
            memberInOtherGroup);

    /// <summary>
    /// Two or three teams. The pressed team always owns <c>order[0]</c>, which
    /// is never withdrawn, so its press must succeed; the other teams own at
    /// least one competitor each. <see cref="MultiTeamScenario.OtherLinked"/>
    /// gives a DIFFERENT team a linked group, so "adopt any linked group" has
    /// something wrong to adopt.
    /// </summary>
    private static readonly Gen<MultiTeamScenario> MultiTeamScenarioGen =
        from competitorCount in Gen.Int[4, 16]
        from numbers in ShuffledNumbers(competitorCount)
        from teamCount in Gen.Int[2, 3]
        from order in Gen.Shuffle(Enumerable.Range(0, competitorCount).ToArray())
        from pressedCount in Gen.Int[1, competitorCount - (teamCount - 1)]
        from withdrawnCount in Gen.Int[0, competitorCount - 2]
        from pressedLinked in Gen.Bool
        from otherLinked in Gen.Bool
        select MultiTeam(
            numbers, teamCount, order, pressedCount, withdrawnCount, pressedLinked, otherLinked);

    private static MultiTeamScenario MultiTeam(
        int[] numbers,
        int teamCount,
        int[] order,
        int pressedCount,
        int withdrawnCount,
        bool pressedLinked,
        bool otherLinked)
    {
        var pressed = teamCount - 1;
        var teamOf = new int[order.Length];
        Array.Fill(teamOf, -1);

        foreach (var i in Enumerable.Range(0, pressedCount))
        {
            teamOf[order[i]] = pressed;
        }

        foreach (var i in Enumerable.Range(pressedCount, order.Length - pressedCount))
        {
            teamOf[order[i]] = (i - pressedCount) % (teamCount - 1);
        }

        return new MultiTeamScenario(
            numbers,
            [.. TeamNamePool.Take(teamCount)],
            teamOf,
            [.. order.Skip(1).Take(withdrawnCount)],
            pressed,
            pressedLinked,
            otherLinked);
    }

    /// <summary>
    /// Refusal states: twelve registered competitors, a varying team (empty,
    /// partly or wholly withdrawn), an optional unknown team, and an optional
    /// drawn phase. The expectation is derived from the built state, never
    /// from the generator's intent.
    /// </summary>
    private static readonly Gen<(int Members, int Withdrawn, bool Drawn, bool UnknownTeam)> RefusalScenarioGen =
        from members in Gen.Int[0, 6]
        from withdrawn in Gen.Int[0, members]
        from drawn in Gen.Bool
        from unknownTeam in Gen.Bool
        select (members, withdrawn, drawn, unknownTeam);

    // ----------------------------------------------------------------- helpers

    private static (Competition Competition, ScoringTeamId TeamRef, CompetitorId[] Competitors) Build(Scenario scenario)
    {
        var (competition, competitorArray) = TeamsDecideTests.CompetitionAdoptingWithNumbers(
            SeedF3J.Definition, scenario.NumberOrder);
        var competitors = competitorArray.ToArray();

        var teamRef = ScoringTeamId.New();
        competition = competition.Apply(competition.DefineScoringTeam(teamRef, scenario.TeamName, At).Value);

        foreach (var member in scenario.Members)
        {
            competition = competition.Apply(
                competition.AssignScoringTeamMembership(competitors[member], teamRef, true, At).Value);
        }

        // A team member who also sits in an unrelated protection group:
        // many-to-many membership is allowed (PT12).
        if (scenario.MemberInOtherGroup)
        {
            var otherGroup = ProtectionGroupId.New();
            competition = competition.Apply(
                competition.DefineProtectionGroup(otherGroup, "National squad", At).Value);
            competition = competition.Apply(
                competition.AddProtectionGroupMember(competitors[LiveMember(scenario)], otherGroup, At).Value);
        }

        foreach (var withdrawn in scenario.Withdrawn)
        {
            competition = competition.Apply(competition.WithdrawCompetitor(competitors[withdrawn], At).Value);
        }

        foreach (var name in scenario.ManualGroupNames)
        {
            competition = competition.Apply(
                competition.DefineProtectionGroup(ProtectionGroupId.New(), name, At).Value);
        }

        if (scenario.PreLinked || scenario.HasWithdrawnMemberInGroup)
        {
            // A group already linked to the team. The non-virgin case PT3's
            // containment half is about (the press tops it up; the extra
            // member stays).
            var linked = ProtectionGroupId.New();
            competition = competition.Apply(new ProtectionGroupDefined(
                new ProtectionGroup { Id = linked, Name = "Legacy Helpers", ScoringTeamRef = teamRef }, At));

            if (scenario.PreLinked)
            {
                var outsider = Spare(scenario);
                competition = competition.Apply(new ProtectionGroupMemberAdded(
                    new ProtectionGroupMembership { CompetitorRef = competitors[outsider], GroupRef = linked }, At));
            }

            if (scenario.HasWithdrawnMemberInGroup)
            {
                competition = competition.Apply(new ProtectionGroupMemberAdded(
                    new ProtectionGroupMembership
                    {
                        CompetitorRef = competitors[scenario.Withdrawn[0]],
                        GroupRef = linked,
                    },
                    At));
            }
        }

        return (competition, teamRef, competitors);
    }

    private static (Competition Competition, ScoringTeamId[] TeamRefs) BuildMultiTeam(MultiTeamScenario scenario)
    {
        var (competition, competitorArray) = TeamsDecideTests.CompetitionAdoptingWithNumbers(
            SeedF3J.Definition, scenario.NumberOrder);
        var competitors = competitorArray.ToArray();

        var teamRefs = new ScoringTeamId[scenario.TeamNames.Length];
        foreach (var team in Enumerable.Range(0, teamRefs.Length))
        {
            teamRefs[team] = ScoringTeamId.New();
            competition = competition.Apply(
                competition.DefineScoringTeam(teamRefs[team], scenario.TeamNames[team], At).Value);
        }

        foreach (var i in Enumerable.Range(0, competitors.Length))
        {
            if (scenario.TeamOf[i] < 0)
            {
                continue;
            }

            competition = competition.Apply(competition.AssignScoringTeamMembership(
                competitors[i], teamRefs[scenario.TeamOf[i]], true, At).Value);
        }

        foreach (var withdrawn in scenario.Withdrawn)
        {
            competition = competition.Apply(competition.WithdrawCompetitor(competitors[withdrawn], At).Value);
        }

        if (scenario.OtherLinked)
        {
            // A linked group on a team this press is NOT for.
            var otherGroup = ProtectionGroupId.New();
            competition = competition.Apply(new ProtectionGroupDefined(
                new ProtectionGroup
                {
                    Id = otherGroup,
                    Name = $"{scenario.TeamNames[0]} (team)",
                    ScoringTeamRef = teamRefs[0],
                },
                At));

            var snapshot = competition;
            var member = snapshot.Competitors
                .FirstOrDefault(c => TeamMemberIds(snapshot, teamRefs[0]).Contains(c.Id) && c.WithdrawnAt is null);
            if (member is not null)
            {
                competition = competition.Apply(new ProtectionGroupMemberAdded(
                    new ProtectionGroupMembership { CompetitorRef = member.Id, GroupRef = otherGroup }, At));
            }
        }

        if (scenario.PressedLinked)
        {
            var linked = ProtectionGroupId.New();
            competition = competition.Apply(new ProtectionGroupDefined(
                new ProtectionGroup
                {
                    Id = linked,
                    Name = "Legacy Helpers",
                    ScoringTeamRef = teamRefs[scenario.Pressed],
                },
                At));
        }

        return (competition, teamRefs);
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
            competition = Competition.Apply(competition, @event);
        }

        return competition;
    }

    private static ImmutableArray<CompetitorId> TeamMemberIds(Competition competition, ScoringTeamId teamRef) =>
        [.. competition.ScoringTeamMemberships
            .Where(m => m.TeamRef == teamRef)
            .Select(m => m.CompetitorRef)];

    private static ImmutableArray<CompetitorId> GroupMembers(Competition competition, ProtectionGroupId groupRef) =>
        [.. competition.ProtectionGroupMemberships
            .Where(m => m.GroupRef == groupRef)
            .Select(m => m.CompetitorRef)];

    private static ImmutableArray<CompetitorId> LiveTeamMembers(
        Competition competition, ScoringTeamId teamRef) =>
        [.. TeamMemberIds(competition, teamRef)
            .Where(id => competition.Competitors.Any(c => c.Id == id && c.WithdrawnAt is null))];

    private static ImmutableArray<CompetitorId> LiveGroupMembers(
        Competition competition, ProtectionGroupId groupRef) =>
        [.. GroupMembers(competition, groupRef)
            .Where(id => competition.Competitors.Any(c => c.Id == id && c.WithdrawnAt is null))];

    private static ImmutableArray<Guid> AdvisorySubjectIds(IReadOnlyList<Advisory> advisories) =>
        [.. advisories.Select(a => a.Subjects!.Single().Id)];

    private static ImmutableArray<string> AdvisoryCodes(IReadOnlyList<Advisory> advisories) =>
        [.. advisories.Select(a => a.Code)];

    private static int NumberOf(Competition competition, CompetitorId competitorRef) =>
        competition.Competitors.Single(c => c.Id == competitorRef).CompetitorNumber;

    private static ImmutableArray<int> NumbersOf(Competition competition, IEnumerable<CompetitorId> competitorRefs) =>
        [.. competitorRefs.Select(id => NumberOf(competition, id))];

    /// <summary>A refusal carries no decision at all, so it can name no event.</summary>
    private static void RefusalCarriesNoEvents<T>(Result<T> refusal, string expectedCode)
    {
        refusal.IsFailure.Should().BeTrue($"the press must be refused with {expectedCode}");
        refusal.Code.Should().Be(expectedCode);
        refusal.Advisories.Should().BeEmpty("a refusal reports nothing it did");
    }

    /// <summary>
    /// The decide's refusal precedence, once the draw exists is ruled out:
    /// an unknown team refuses as teamNotFound, otherwise noLiveMembers.
    /// </summary>
    private static string ExpectedRefusalCode((int Members, int Withdrawn, bool Drawn, bool UnknownTeam) scenario) =>
        scenario.UnknownTeam ? TeamNotFound : NoLiveMembers;

    // ------------------------------------------------------ PT-1 … PT-12

    [Fact]
    public void PT1_a_second_press_is_a_no_op_with_the_same_group_and_advisories()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            first.IsSuccess.Should().BeTrue(first.Code ?? "a team with a live member must be protectable");

            var folded = Fold(competition, first.Value);
            var second = folded.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);

            second.IsSuccess.Should().BeTrue(second.Code ?? "a second press must succeed");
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
    public void PT2_a_later_press_only_ever_adds_members_and_refuses_only_when_no_live_member_is_left()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, competitors) = Build(scenario);
            var first = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            first.IsSuccess.Should().BeTrue(first.Code ?? "a team with a live member must be protectable");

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

            // The branch is derived, then asserted: the only way the later
            // press may be refused is an empty live roster.
            var liveAfterEdit = LiveTeamMembers(later, teamRef);
            if (liveAfterEdit.IsEmpty)
            {
                RefusalCarriesNoEvents(second, NoLiveMembers);
                return;
            }

            second.IsSuccess.Should().BeTrue(second.Code ?? "a team with a live member must stay protectable");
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
            press.IsSuccess.Should().BeTrue(press.Code ?? "a team with a live member must be protectable");

            var folded = Fold(competition, press.Value);
            var liveGroupMembers = LiveGroupMembers(folded, press.Value.GroupRef);
            var liveTeamMembers = LiveTeamMembers(folded, teamRef);

            // Containment always: every live team member is kept apart.
            liveTeamMembers.Should().BeSubsetOf(liveGroupMembers);

            // Equality holds only for a VIRGIN group — one this command
            // created, with no manual edit and no team departure since. A
            // pre-linked group keeps its extra members by design (D1/D6).
            if (!scenario.PreLinked && !scenario.HasWithdrawnMemberInGroup)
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
                ScoringTeamMemberships = [.. competition.ScoringTeamMemberships.Reverse()],
                ProtectionGroups = [.. competition.ProtectionGroups.Reverse()],
                ProtectionGroupMemberships = [.. competition.ProtectionGroupMemberships.Reverse()],
                Competitors = [.. competition.Competitors.Reverse()],
            };

            // The minted id is an input to the decide, so both presses use the
            // same one — the decision must be invariant, not merely similar.
            var minted = ProtectionGroupId.New();
            var straight = competition.ProtectScoringTeam(teamRef, minted, At);
            var shuffled = permuted.ProtectScoringTeam(teamRef, minted, At);

            straight.IsSuccess.Should().BeTrue(straight.Code ?? "a team with a live member must be protectable");
            shuffled.IsSuccess.Should().BeTrue(shuffled.Code ?? "a team with a live member must be protectable");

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
            press.IsSuccess.Should().BeTrue(press.Code ?? "a team with a live member must be protectable");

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
                foreach (var m in Enumerable.Range(2, n - 2))
                {
                    var sibling = $"{baseName} {m}";
                    taken.Should().Contain(x => x.Equals(sibling, StringComparison.OrdinalIgnoreCase));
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
            press.IsSuccess.Should().BeTrue(press.Code ?? "a team with a live member must be protectable");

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
    public void PT7_the_advisories_name_exactly_the_withdrawn_non_members_in_number_order()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            press.IsSuccess.Should().BeTrue(press.Code ?? "a team with a live member must be protectable");

            var folded = Fold(competition, press.Value);
            var groupMembers = GroupMembers(folded, press.Value.GroupRef);
            var expected = competition.ScoringTeamMemberships
                .Where(m => m.TeamRef == teamRef)
                .Select(m => m.CompetitorRef)
                .Where(id => competition.Competitors.Any(c => c.Id == id && c.WithdrawnAt is not null)
                    && !groupMembers.Contains(id))
                .OrderBy(id => NumberOf(competition, id))
                .ToArray();

            AdvisoryCodes(press.Advisories).Should().OnlyContain(c => c == WithdrawnSkipped);
            press.Advisories.Should().OnlyContain(a => a.Subjects!.Count == 1);
            press.Advisories.Should().OnlyContain(a => a.Subjects![0].Kind == "competitor");

            // Exact, in order — not merely the same set (PT10 pins the order
            // independently; here the set and its number order are one claim).
            AdvisorySubjectIds(press.Advisories).Should().Equal([.. expected.Select(id => id.Value)]);
        });
    }

    /// <summary>
    /// PT-Refusal-Classification: success exactly when the team exists, has a
    /// live member and no phase is drawn; otherwise the decide's own code
    /// precedence — drawExists, then teamNotFound, then noLiveMembers.
    /// </summary>
    [Fact]
    public void PT8_the_outcome_is_success_only_for_a_live_team_with_no_draw_and_otherwise_names_the_refusal()
    {
        RefusalScenarioGen.Sample(scenario =>
        {
            var competition = TeamsDecideTests.CompetitionAdopting(SeedF3J.Definition, 12);
            var competitors = competition.Competitors.Select(c => c.Id).ToArray();

            var teamRef = ScoringTeamId.New();
            competition = competition.Apply(competition.DefineScoringTeam(teamRef, "Kahu", At).Value);

            foreach (var member in competitors.Take(scenario.Members))
            {
                competition = competition.Apply(
                    competition.AssignScoringTeamMembership(member, teamRef, true, At).Value);
            }

            foreach (var withdrawn in competitors.Take(scenario.Withdrawn))
            {
                competition = competition.Apply(competition.WithdrawCompetitor(withdrawn, At).Value);
            }

            if (scenario.Drawn)
            {
                var drawn = competition.DrawPhase(1, [], At);
                drawn.IsSuccess.Should().BeTrue(drawn.Code ?? "twelve F3J competitors can be drawn");
                competition = competition.Apply(drawn.Value);
            }

            var pressedTeam = scenario.UnknownTeam ? ScoringTeamId.New() : teamRef;
            var press = competition.ProtectScoringTeam(pressedTeam, ProtectionGroupId.New(), At);

            var live = LiveTeamMembers(competition, teamRef).Length;
            var expectedSuccess = !scenario.UnknownTeam && live > 0 && competition.Phases.IsEmpty;

            press.IsSuccess.Should().Be(expectedSuccess,
                $"team exists: {!scenario.UnknownTeam}, live members: {live}, drawn: {!competition.Phases.IsEmpty}");

            if (expectedSuccess)
            {
                // A success carries a decision the caller can append, with the
                // group the handler will return.
                press.Value.GroupRef.Should().NotBe(default(ProtectionGroupId));
                return;
            }

            var expectedCode = !competition.Phases.IsEmpty
                ? DrawExists
                : ExpectedRefusalCode(scenario);

            RefusalCarriesNoEvents(press, expectedCode);
        });
    }

    /// <summary>
    /// PT-CrossTeam-Isolation: protecting team T touches only the group linked
    /// to T, and puts in it only T's live members — never another team's, never
    /// by adopting another team's group.
    /// </summary>
    [Fact]
    public void PT9_protecting_one_team_touches_only_that_teams_linked_group_and_only_its_live_members()
    {
        MultiTeamScenarioGen.Sample(scenario =>
        {
            var (competition, teamRefs) = BuildMultiTeam(scenario);
            var pressedRef = teamRefs[scenario.Pressed];
            var livePressed = LiveTeamMembers(competition, pressedRef);

            var press = competition.ProtectScoringTeam(pressedRef, ProtectionGroupId.New(), At);
            press.IsSuccess.Should().BeTrue(press.Code ?? "the pressed team always keeps a live member");

            var folded = Fold(competition, press.Value);

            // Exactly one group is linked to the pressed team, and it is the one
            // the decision named. A press that adopted another team's group
            // leaves the pressed team with none.
            var linkedToPressed = folded.ProtectionGroups.Where(g => g.ScoringTeamRef == pressedRef).ToArray();
            linkedToPressed.Should().ContainSingle();
            linkedToPressed[0].Id.Should().Be(press.Value.GroupRef);

            var groupMembers = LiveGroupMembers(folded, press.Value.GroupRef);
            livePressed.Should().BeSubsetOf(groupMembers);
            if (!scenario.PressedLinked)
            {
                groupMembers.Should().BeEquivalentTo(livePressed);
                press.Value.Events.OfType<ProtectionGroupDefined>().Should().ContainSingle()
                    .Which.Group.ScoringTeamRef.Should().Be(pressedRef);
            }

            // No other team's linked group gained, lost or changed anything.
            foreach (var team in Enumerable.Range(0, teamRefs.Length))
            {
                if (team == scenario.Pressed)
                {
                    continue;
                }

                var otherTeamRef = teamRefs[team];
                foreach (var otherGroup in competition.ProtectionGroups
                             .Where(g => g.ScoringTeamRef == otherTeamRef))
                {
                    GroupMembers(folded, otherGroup.Id)
                        .Should().BeEquivalentTo(GroupMembers(competition, otherGroup.Id));
                }
            }

            // Every added membership is the pressed team's group and one of the
            // pressed team's live members — never another team's member.
            var adds = press.Value.Events.OfType<ProtectionGroupMemberAdded>().ToArray();
            adds.Should().OnlyContain(a => a.Membership.GroupRef == press.Value.GroupRef);
            adds.Select(a => a.Membership.CompetitorRef).Should().OnlyContain(id => livePressed.Contains(id));
        });
    }

    /// <summary>
    /// PT-Ordering-By-CompetitorNumber: adds and advisories follow the
    /// competitor number, which the fixture deliberately puts out of step with
    /// registration (and so ID) order.
    /// </summary>
    [Fact]
    public void PT10_adds_and_advisories_follow_competitor_number_not_id_order()
    {
        ScenarioGen.Sample(scenario =>
        {
            var (competition, teamRef, _) = Build(scenario);
            var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            press.IsSuccess.Should().BeTrue(press.Code ?? "a team with a live member must be protectable");

            NumbersOf(competition, press.Value.Events.OfType<ProtectionGroupMemberAdded>()
                    .Select(e => e.Membership.CompetitorRef))
                .Should().BeInAscendingOrder("added members are ordered by competitor number");

            NumbersOf(competition, press.Advisories.Select(a => new CompetitorId(a.Subjects!.Single().Id)))
                .Should().BeInAscendingOrder("advisories are ordered by competitor number");
        });
    }

    /// <summary>
    /// PT-WithdrawnAlreadyInGroup-NoAdvisoryNoise: a withdrawn member already
    /// in the linked group is neither re-added nor reported.
    /// </summary>
    [Fact]
    public void PT11_a_withdrawn_member_already_in_the_group_adds_no_event_and_no_advisory()
    {
        ScenarioGen.Where(s => s.HasWithdrawnMemberInGroup).Sample(scenario =>
        {
            var (competition, teamRef, competitors) = Build(scenario);
            var withdrawnMember = competitors[scenario.Withdrawn[0]];

            var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            press.IsSuccess.Should().BeTrue(press.Code ?? "a team with a live member must be protectable");

            AdvisorySubjectIds(press.Advisories).Should().NotContain(withdrawnMember.Value);
            press.Value.Events.OfType<ProtectionGroupMemberAdded>()
                .Select(e => e.Membership.CompetitorRef)
                .Should().NotContain(withdrawnMember);
        });
    }

    /// <summary>
    /// PT-MemberInOtherProtectionGroup-StillAdded: membership is many-to-many,
    /// so a team member kept apart by another group is still kept apart by the
    /// team's own group.
    /// </summary>
    [Fact]
    public void PT12_a_team_member_already_in_another_protection_group_is_still_added()
    {
        ScenarioGen.Where(s => s.MemberInOtherGroup).Sample(scenario =>
        {
            var (competition, teamRef, competitors) = Build(scenario);
            var shared = competitors[LiveMember(scenario)];

            var press = competition.ProtectScoringTeam(teamRef, ProtectionGroupId.New(), At);
            press.IsSuccess.Should().BeTrue(press.Code ?? "a team with a live member must be protectable");

            var folded = Fold(competition, press.Value);
            folded.ProtectionGroupMemberships
                .Where(m => m.CompetitorRef == shared)
                .Should().HaveCount(2, "the other group's membership survives alongside the team's");
            folded.ProtectionGroupMemberships
                .Should().Contain(new ProtectionGroupMembership { CompetitorRef = shared, GroupRef = press.Value.GroupRef });
        });
    }
}
