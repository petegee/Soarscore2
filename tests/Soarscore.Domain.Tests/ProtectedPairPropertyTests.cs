using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary><see cref="ProtectedPair"/> is unordered: it holds the two given ids, smaller Guid
/// first, whichever way round they are given.</summary>
public class ProtectedPairPropertyTests
{
    private static readonly Gen<CompetitorId> Id = Gen.Guid.Select(g => new CompetitorId(g));

    // Two independent Guids almost never match, so equal ids get their own branch.
    private static readonly Gen<(CompetitorId X, CompetitorId Y)> Ids = Gen.OneOf(
        Id.Select(Id),
        Id.Select(id => (id, id)));

    [Fact]
    public void ProtectedPair_holds_the_two_given_ids_with_the_smaller_in_A()
    {
        Ids.Sample(ids =>
        {
            var pair = new ProtectedPair(ids.X, ids.Y);

            new[] { pair.A, pair.B }.Should().BeEquivalentTo([ids.X, ids.Y]);
            pair.A.Value.CompareTo(pair.B.Value).Should().BeLessThanOrEqualTo(0);
        });
    }

    [Fact]
    public void ProtectedPair_is_equal_whichever_way_round_the_ids_are_given()
    {
        Ids.Sample(ids => new ProtectedPair(ids.X, ids.Y).Should().Be(new ProtectedPair(ids.Y, ids.X)));
    }
}
