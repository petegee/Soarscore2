using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A dummy flight names a dummy slot of the group, is flown by a pilot outside the group
/// and is never a re-flight.</summary>
public class OpenEntryDummyDecideTests
{
    private static readonly DateTimeOffset At = new(2026, 3, 14, 9, 0, 0, TimeSpan.Zero);

    // Group 1 holds Member beside "Dummy A"; Outsider is registered but not in the group.
    private static (Competition Competition, GroupId Group, CompetitorId Member, CompetitorId Outsider) DrawnWithOneDummy()
    {
        var definition = SeedF3J.Definition;
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Dummy Entry Comp", "Nowhere", new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15), "1.0.0",
            new AdoptedRules { Definition = definition, SourceClassId = "content-hash-abc123", SourceVersion = definition.Version, AdoptedAt = At },
            At));
        var field = ImmutableArray.CreateBuilder<CompetitorId>();
        foreach (var _ in Enumerable.Range(0, 2))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), At);
            competition = competition.Apply(registered.Value);
            field.Add(registered.Value.Competitor.Id);
        }

        var groupId = GroupId.New();
        var group = new Group { Id = groupId, Ordinal = 1, CompetitorRefs = [field[0]], Dummies = [new DummySlot("Dummy A")] };
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "D", Groups = [group] };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        competition = competition.Apply(new PhaseDrawn(0, PhaseType.Preliminary, new Draw { CreatedAt = At, Status = "drawn" }, [round], At));
        competition = competition.Apply(new DrawAccepted(0, At));
        return (competition, groupId, field[0], field[1]);
    }

    [Fact]
    public void A_pilot_outside_the_group_opens_an_Original_entry_on_one_of_its_dummies()
    {
        var (competition, group, _, outsider) = DrawnWithOneDummy();

        var result = competition.OpenEntry(
            EntryId.New(), 0, 1, 1, group, outsider, ReflightRole.Original, At, new OpenEntryOptions(DummyLabel: "Dummy A"));

        result.IsSuccess.Should().BeTrue(result.Code);
        result.Value.DummyLabel.Should().Be("Dummy A");
    }

    [Fact]
    public void A_dummy_label_the_group_does_not_have_is_refused()
    {
        var (competition, group, _, outsider) = DrawnWithOneDummy();

        var result = competition.OpenEntry(
            EntryId.New(), 0, 1, 1, group, outsider, ReflightRole.Original, At, new OpenEntryOptions(DummyLabel: "Dummy B"));

        result.Code.Should().Be("openEntry.dummyNotInGroup");
    }

    [Fact]
    public void A_member_of_the_group_cannot_fly_its_dummy()
    {
        var (competition, group, member, _) = DrawnWithOneDummy();

        var result = competition.OpenEntry(
            EntryId.New(), 0, 1, 1, group, member, ReflightRole.Original, At, new OpenEntryOptions(DummyLabel: "Dummy A"));

        result.Code.Should().Be("openEntry.dummyFlownByGroupMember");
    }

    [Theory]
    [InlineData(ReflightRole.Entitled)]
    [InlineData(ReflightRole.Filler)]
    public void A_dummy_flight_is_never_a_reflight(ReflightRole role)
    {
        var (competition, group, _, outsider) = DrawnWithOneDummy();

        var result = competition.OpenEntry(
            EntryId.New(), 0, 1, 1, group, outsider, role, At, new OpenEntryOptions(DummyLabel: "Dummy A"));

        result.Code.Should().Be("openEntry.dummyNotAReflight");
    }
}
