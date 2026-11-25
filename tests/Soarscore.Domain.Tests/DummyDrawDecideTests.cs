using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>The draw event records each dummy and, for a drawn one, the pilot the draw picked.</summary>
public class DummyDrawDecideTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 9, 9, 0, 0, TimeSpan.Zero);

    private static (Competition Competition, ImmutableArray<CompetitorId> Pilots) FivePilotCompetition()
    {
        var definition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Dummy Draw Comp", "Nowhere", new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 10), "1.0.0",
            new AdoptedRules { Definition = definition, SourceClassId = "content-hash-abc123", SourceVersion = definition.Version, AdoptedAt = Now },
            Now));
        var pilots = ImmutableArray.CreateBuilder<CompetitorId>();
        for (var i = 0; i < 5; i++)
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
            pilots.Add(registered.Value.Competitor.Id);
        }

        return (competition, pilots.ToImmutable());
    }

    [Theory]
    [InlineData(DummySetting.Drawn)]
    [InlineData(DummySetting.Open)]
    public void Five_pilots_at_size_two_draw_two_pairs_and_the_odd_pilot_with_one_dummy_recorded_in_the_draw_event(DummySetting setting)
    {
        var (competition, pilots) = FivePilotCompetition();

        var drawn = competition.DrawPhase(1, [], Now, 2, null, new DummyDraw(setting));

        drawn.IsSuccess.Should().BeTrue(drawn.Message);
        var groups = drawn.Value.Rounds.Single().TaskRounds.Single().Groups;
        groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(1, 2, 2);
        var dummy = groups.Single(g => g.CompetitorRefs.Length == 1).Dummies.Should().ContainSingle().Subject;
        dummy.Label.Should().Be("Dummy A");
        if (setting == DummySetting.Drawn)
        {
            pilots.Should().Contain(dummy.Flyer!.Value);
            groups.Single(g => g.CompetitorRefs.Length == 1).CompetitorRefs.Should().NotContain(dummy.Flyer!.Value);
        }
        else
        {
            dummy.Flyer.Should().BeNull("an open dummy waits for the Contest Director");
        }
    }

    [Fact]
    public void A_drawn_dummy_with_no_pilot_outside_the_short_group_draws_with_an_open_slot_and_an_advisory()
    {
        var definition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;
        var competition = Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Dummy Draw Comp", "Nowhere", new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 10), "1.0.0",
            new AdoptedRules { Definition = definition, SourceClassId = "content-hash-abc123", SourceVersion = definition.Version, AdoptedAt = Now },
            Now));
        for (var i = 0; i < 2; i++)
        {
            competition = competition.Apply(competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now).Value);
        }

        var drawn = competition.DrawPhase(1, [], Now, 3, null, new DummyDraw(DummySetting.Drawn));

        drawn.IsSuccess.Should().BeTrue(drawn.Message);
        var group = drawn.Value.Rounds.Single().TaskRounds.Single().Groups.Should().ContainSingle().Subject;
        group.CompetitorRefs.Length.Should().Be(2);
        group.Dummies.Should().ContainSingle().Which.Flyer.Should().BeNull();
        drawn.Value.Warnings.Should().Contain(w => w.Code == "drawPhase.dummyFlyerUnavailable");
    }
}
