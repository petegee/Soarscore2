using AwesomeAssertions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>The reflight shape law: one entry, or one Original plus one reflight-role entry per destination.</summary>
public class ReflightSelectorShapeTests
{
    private static readonly ReflightRole[] Roles = Enum.GetValues<ReflightRole>();

    private static IEnumerable<ReflightRole[]> RoleListsUpToThree() =>
        Enumerable.Range(0, 4).SelectMany(length =>
            Enumerable.Range(0, (int)Math.Pow(Roles.Length, length)).Select(code =>
                Enumerable.Range(0, length)
                    .Select(position => Roles[code / (int)Math.Pow(Roles.Length, position) % Roles.Length])
                    .ToArray()));

    [Fact]
    public void A_live_role_list_is_legal_only_as_one_entry_or_an_Original_with_one_reflight_role()
    {
        foreach (var roles in RoleListsUpToThree())
        {
            var expected = roles.Length == 1
                || (roles.Length == 2 && roles.Count(r => r == ReflightRole.Original) == 1);

            ReflightSelector.ShapePermits(roles).Should().Be(expected, string.Join(',', roles));
        }
    }

    [Theory]
    [InlineData(ReflightRole.Original, 4, true)]
    [InlineData(ReflightRole.Original, 3, false)]
    [InlineData(ReflightRole.Original, 5, false)]
    public void An_Originals_explicit_counts_for_must_be_its_own_round(ReflightRole role, int countsFor, bool permitted)
    {
        ReflightSelector.ShapePermits(4, [(role, countsFor)]).Should().Be(permitted);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    public void A_reflight_roles_explicit_counts_for_must_name_an_earlier_round_of_the_phase(int countsFor, bool permitted)
    {
        ReflightSelector.ShapePermits(4, [(ReflightRole.Entitled, countsFor)]).Should().Be(permitted);
        ReflightSelector.ShapePermits(4, [(ReflightRole.Filler, countsFor)]).Should().Be(permitted);
    }

    [Fact]
    public void An_Original_and_its_make_up_for_an_earlier_round_are_two_destinations_not_a_pair()
    {
        ReflightSelector.ShapePermits(4, [(ReflightRole.Original, null), (ReflightRole.Entitled, 2)]).Should().BeTrue();
        ReflightSelector.ShapePermits(4, [(ReflightRole.Entitled, 2), (ReflightRole.Filler, 2)]).Should().BeFalse();
    }

    [Fact]
    public void Selecting_from_three_candidates_refuses_with_the_shape_code()
    {
        var rule = new ReflightRule { EntitledScores = ReflightSelection.Replacement, OthersScore = ReflightSelection.BetterOf };

        var result = ReflightSelector.Select(
            [(ReflightRole.Original, 100m), (ReflightRole.Entitled, 90m), (ReflightRole.Filler, 80m)], rule);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("score.reflightShapeUnsupported");
    }
}
