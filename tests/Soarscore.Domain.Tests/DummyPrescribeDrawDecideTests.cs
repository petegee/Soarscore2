using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>PrescribeDraw refuses a malformed dummy and names real competitors and dummies separately.</summary>
public class DummyPrescribeDrawDecideTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 9, 9, 0, 0, TimeSpan.Zero);

    // Seven pilots: group 1 holds six, group 2 the seventh beside the dummies under test.
    private static (Competition Competition, CompetitorId[] Pilots) SevenPilots()
    {
        var definition = SeedF3J.Definition;
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Prescribe Dummy Comp", "Nowhere", new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 10), "1.0.0",
            new AdoptedRules { Definition = definition, SourceClassId = "content-hash-abc123", SourceVersion = definition.Version, AdoptedAt = Now },
            Now));
        foreach (var _ in Enumerable.Range(0, 7))
        {
            competition = competition.Apply(competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now).Value);
        }

        return (competition, [.. competition.Competitors.Select(c => c.Id)]);
    }

    private static Result<PhaseDrawn> Prescribe(Competition competition, PrescribedGroup first, PrescribedGroup second) =>
        competition.PrescribeDraw([new PrescribedRound(null, [first, second])], "CD", Now);

    [Fact]
    public void A_dummy_label_used_twice_in_one_group_is_refused()
    {
        var (competition, pilots) = SevenPilots();

        var result = Prescribe(competition, new PrescribedGroup(pilots[..6]),
            new PrescribedGroup([pilots[6]], [new DummySlot("Dummy A"), new DummySlot("Dummy A")]));

        result.Code.Should().Be("prescribeDraw.dummyLabelRepeated");
    }

    [Fact]
    public void A_dummy_flown_by_a_member_of_its_own_group_is_refused()
    {
        var (competition, pilots) = SevenPilots();

        var result = Prescribe(competition, new PrescribedGroup(pilots[..6]),
            new PrescribedGroup([pilots[6]], [new DummySlot("Dummy A", pilots[6])]));

        result.Code.Should().Be("prescribeDraw.dummyFlyerInGroup");
    }

    [Fact]
    public void A_dummy_flown_by_someone_not_registered_is_refused()
    {
        var (competition, pilots) = SevenPilots();

        var result = Prescribe(competition, new PrescribedGroup(pilots[..6]),
            new PrescribedGroup([pilots[6]], [new DummySlot("Dummy A", CompetitorId.New())]));

        result.Code.Should().Be("prescribeDraw.dummyFlyerNotRegistered");
    }

    [Fact]
    public void A_group_of_dummies_only_is_too_small_and_the_message_counts_real_competitors_and_dummies_separately()
    {
        var (competition, pilots) = SevenPilots();

        var result = Prescribe(competition, new PrescribedGroup(pilots),
            new PrescribedGroup([], [new DummySlot("Dummy A"), new DummySlot("Dummy B")]));

        result.Code.Should().Be("prescribeDraw.groupTooSmall");
        result.Message.Should().Contain("0 real competitor").And.Contain("2 dummy");
    }

    [Fact]
    public void A_group_of_one_real_competitor_and_one_dummy_counts_as_two_flights_and_is_accepted()
    {
        var (competition, pilots) = SevenPilots();

        var result = Prescribe(competition, new PrescribedGroup(pilots[..6]),
            new PrescribedGroup([pilots[6]], [new DummySlot("Dummy A")]));

        result.IsSuccess.Should().BeTrue(result.Code);
    }

    [Fact]
    public void A_too_small_group_is_named_by_its_one_based_position()
    {
        var (competition, pilots) = SevenPilots();

        var result = Prescribe(competition, new PrescribedGroup(pilots),
            new PrescribedGroup([], [new DummySlot("Dummy A"), new DummySlot("Dummy B")]));

        result.Message.Should().Contain("group 2:");
    }
}
