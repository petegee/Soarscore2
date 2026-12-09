using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

public class PhaseDrawDuplicateFieldTests
{
    [Fact]
    public void A_field_listing_one_pilot_twice_still_draws_every_round()
    {
        var repeated = CompetitorId.New();
        ImmutableArray<CompetitorId> field = [repeated, repeated, CompetitorId.New(), CompetitorId.New()];

        var rounds = PhaseDraw.BuildGroups(field, 2, 3);

        rounds.Should().HaveCount(3);
    }
}
