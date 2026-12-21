using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>The three ids bind from query strings through <see cref="IParsable{TSelf}"/>: a valid
/// Guid parses to that id, anything else is refused, and the text form is the Guid's.</summary>
public class CompetitionIdParsingTests
{
    private static readonly Guid Sample = new(0x0f8fad5b, 0xd9cb, 0x469f, 0xa1, 0x65, 0x70, 0x86, 0x77, 0x28, 0x95, 0x0e);

    [Fact]
    public void A_valid_guid_parses_to_a_competition_id_that_prints_as_that_guid()
    {
        CompetitionId.TryParse(Sample.ToString(), null, out var id).Should().BeTrue();

        id.Should().Be(new CompetitionId(Sample));
        id.ToString().Should().Be(Sample.ToString());
    }

    [Fact]
    public void A_valid_guid_parses_to_a_competitor_id_that_prints_as_that_guid()
    {
        CompetitorId.TryParse(Sample.ToString(), null, out var id).Should().BeTrue();

        id.Should().Be(new CompetitorId(Sample));
        id.ToString().Should().Be(Sample.ToString());
    }

    [Fact]
    public void A_valid_guid_parses_to_a_group_id_that_prints_as_that_guid()
    {
        GroupId.TryParse(Sample.ToString(), null, out var id).Should().BeTrue();

        id.Should().Be(new GroupId(Sample));
        id.ToString().Should().Be(Sample.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public void Text_that_is_not_a_guid_is_refused_with_the_default_id(string? text)
    {
        CompetitionId.TryParse(text, null, out var competition).Should().BeFalse();
        CompetitorId.TryParse(text, null, out var competitor).Should().BeFalse();
        GroupId.TryParse(text, null, out var group).Should().BeFalse();

        competition.Value.Should().BeEmpty();
        competitor.Value.Should().BeEmpty();
        group.Value.Should().BeEmpty();
    }

    [Fact]
    public void A_group_finds_a_dummy_by_label_and_only_by_that_label()
    {
        var group = new Group
        {
            Id = GroupId.New(),
            Ordinal = 1,
            CompetitorRefs = [CompetitorId.New(), CompetitorId.New()],
            Dummies = [new DummySlot("Dummy A"), new DummySlot("Dummy B")],
        };

        group.HasDummy("Dummy A").Should().BeTrue();
        group.HasDummy("Dummy B").Should().BeTrue();
        group.HasDummy("Dummy C").Should().BeFalse();
    }
}
