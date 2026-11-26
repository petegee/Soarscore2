using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// Group kind. The kind comes from the event that created the group, so these
/// tests fold the real event sequence rather than hand-building Groups with a kind.
/// </summary>
public class GroupKindTests
{
    private static readonly DateTimeOffset At = new(2026, 3, 14, 9, 0, 0, TimeSpan.Zero);

    private static readonly CompetitionCreated Created = BuildCreated();

    private static CompetitionCreated BuildCreated()
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = SeedF3K.Definition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SeedF3K.Definition.Version,
            AdoptedAt = At,
        };
        return new CompetitionCreated(
            CompetitionId.New(), "Group Kind Test", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, At);
    }

    /// <summary>
    /// Eight registered competitors and a drawn task-round (task A) with two
    /// drawn groups. The PhaseDrawn event carries groups with no kind set.
    /// </summary>
    private static (IReadOnlyList<CompetitionEvent> Events, ImmutableArray<CompetitorId> Competitors) DrawnEvents()
    {
        var events = new List<CompetitionEvent> { Created };
        var competitors = ImmutableArray.CreateBuilder<CompetitorId>();
        var competition = Competition.Create(Created);

        foreach (var _ in Enumerable.Range(0, 8))
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), At).Value;
            events.Add(registered);
            competition = competition.Apply(registered);
            competitors.Add(registered.Competitor.Id);
        }

        var group1 = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [competitors[0], competitors[1], competitors[2], competitors[3]] };
        var group2 = new Group { Id = GroupId.New(), Ordinal = 2, CompetitorRefs = [competitors[4], competitors[5], competitors[6], competitors[7]] };
        var taskRound = new TaskRound { Ordinal = 1, State = TaskRoundState.Drawn, TaskRef = "A", Groups = [group1, group2] };
        var round = new Round { Ordinal = 1, TaskRounds = [taskRound] };
        var draw = new Draw { CreatedAt = At, Status = "drawn" };
        events.Add(new PhaseDrawn(0, PhaseType.Preliminary, draw, [round], At));

        return (events, competitors.ToImmutable());
    }

    private static Competition Fold(IEnumerable<CompetitionEvent> events)
    {
        Competition? competition = null;
        foreach (var @event in events)
        {
            competition = Competition.Apply(competition, @event);
        }

        return competition!;
    }

    private static ImmutableArray<Group> Groups(Competition competition) =>
        competition.Phases[0].Rounds[0].TaskRounds[0].Groups;

    // ---- Invariant 1: Reflight if and only if appended by ReflightGroupAppended

    [Fact]
    public void Drawn_groups_built_at_the_draw_are_Draw()
    {
        var (events, _) = DrawnEvents();

        Groups(Fold(events)).Select(g => g.Kind).Should().AllBeEquivalentTo(GroupKind.Draw);
    }

    [Fact]
    public void AppendReflightGroup_decides_a_group_of_kind_Reflight()
    {
        var (events, competitors) = DrawnEvents();
        var competition = Fold(events);

        var result = competition.AppendReflightGroup(
            0, 1, 1, [competitors[0], competitors[1], competitors[2], competitors[3]], "Mid-air collision", At);

        result.IsSuccess.Should().BeTrue();
        result.Value.Group.Kind.Should().Be(GroupKind.Reflight);
    }

    [Fact]
    public void A_group_appended_by_ReflightGroupAppended_folds_to_Reflight_even_when_its_payload_group_has_no_kind()
    {
        var (events, competitors) = DrawnEvents();
        var competition = Fold(events);

        // The payload's Group carries the default kind, as a pre-marker event does.
        var appended = new ReflightGroupAppended(
            0, 1, 1,
            new Group { Id = GroupId.New(), Ordinal = 3, CompetitorRefs = [competitors[0], competitors[1], competitors[2], competitors[3]] },
            "Mid-air collision", At);

        var folded = Competition.Apply(competition, appended);

        Groups(folded).Single(g => g.Ordinal == 3).Kind.Should().Be(GroupKind.Reflight);
    }

    // ---- Invariant 2: a drawn group stays Draw whatever is appended later

    [Fact]
    public void Drawn_groups_stay_Draw_after_a_reflight_group_is_appended_to_the_same_task_round()
    {
        var (events, competitors) = DrawnEvents();
        var competition = Fold(events);

        var result = competition.AppendReflightGroup(
            0, 1, 1, [competitors[0], competitors[1], competitors[2], competitors[3]], "Mid-air collision", At);
        var updated = Competition.Apply(competition, result.Value);

        Groups(updated).Where(g => g.Ordinal <= 2).Select(g => g.Kind).Should().AllBeEquivalentTo(GroupKind.Draw);
        Groups(updated).Single(g => g.Ordinal == 3).Kind.Should().Be(GroupKind.Reflight);
    }

    // ---- Invariant 3: appending a reflight group changes no existing group's kind or ordinal

    [Fact]
    public void Appending_a_reflight_group_leaves_every_existing_group_kind_and_ordinal_unchanged()
    {
        var (events, competitors) = DrawnEvents();
        var before = Groups(Fold(events)).Select(g => (g.Id, g.Ordinal, g.Kind)).ToList();

        var competition = Fold(events);
        var result = competition.AppendReflightGroup(
            0, 1, 1, [competitors[0], competitors[1], competitors[2], competitors[3]], "Mid-air collision", At);
        var after = Groups(Competition.Apply(competition, result.Value));

        after.Take(before.Count).Select(g => (g.Id, g.Ordinal, g.Kind)).Should().Equal(before);
    }

    // ---- Invariant 4: the kind survives any number of rebuilds from the stream

    [Fact]
    public void Kinds_read_the_same_after_rebuilding_the_competition_from_its_event_stream()
    {
        var (events, competitors) = DrawnEvents();
        var competition = Fold(events);
        var result = competition.AppendReflightGroup(
            0, 1, 1, [competitors[0], competitors[1], competitors[2], competitors[3]], "Mid-air collision", At);
        var stream = new List<CompetitionEvent>(events) { result.Value };

        var firstRebuild = Groups(Fold(stream)).Select(g => (g.Ordinal, g.Kind)).ToList();
        var secondRebuild = Groups(Fold(stream)).Select(g => (g.Ordinal, g.Kind)).ToList();

        firstRebuild.Should().Equal(
            (1, GroupKind.Draw),
            (2, GroupKind.Draw),
            (3, GroupKind.Reflight));
        secondRebuild.Should().Equal(firstRebuild);
    }
}
