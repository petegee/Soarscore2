using AwesomeAssertions;
using Soarscore.Application.Common.CompetitionClasses;
using Xunit;

namespace Soarscore.Application.Tests;

public class ClassDefinitionStreamIdTests
{
    [Fact]
    public void A_hash_of_exactly_sixteen_bytes_gives_a_stream_id()
    {
        ClassDefinitionStreamId.From("00112233445566778899aabbccddeeff")
            .Should().Be(new Guid(Convert.FromHexString("00112233445566778899aabbccddeeff")));
    }

    [Fact]
    public void A_longer_hash_gives_the_stream_id_of_its_first_sixteen_bytes()
    {
        ClassDefinitionStreamId.From("00112233445566778899aabbccddeeff0102")
            .Should().Be(ClassDefinitionStreamId.From("00112233445566778899aabbccddeeff"));
    }

    [Fact]
    public void A_hash_of_fifteen_bytes_is_refused()
    {
        var from = () => ClassDefinitionStreamId.From("00112233445566778899aabbccddee");

        from.Should().Throw<ArgumentException>();
    }
}
