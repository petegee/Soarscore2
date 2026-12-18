// Content hashes are class identities: an accidental change to a seed or to the hashing options must fail here.

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

public class ClassDefinitionHashUnchangedTests
{
    private static readonly IReadOnlyDictionary<string, string> PinnedHashes = new Dictionary<string, string>
    {
        ["10-f3k"] = "e10a77c7cd3e49e0c14390261aff79d02fed010371baf189b6f4432b623616a9",
        ["20-f3b"] = "01956237af8afaebc898d6b8c7144b9964f9f5992ae441a59b80679c45e4e483",
        ["30-f5j"] = "ad4eb9510fd577959e70fefcfead654b5e2ad3aa54c645332844d432b36085c7",
        ["31-f5j-gliderscore"] = "2569f2bef88019fbe2aa3eea593343d5e14805d1005500661aa40f413db6c26c",
        ["40-f5k"] = "6c9092da261075e753449e67d6287ad12cf2d9b9ca1d1aa128a3cb60ac597a5f",
        ["50-f3j"] = "3d4cf6594d60389cdd5d834cdccc0b7d05c6754b84ad03f99dcdace0905b568f",
        ["60-f5l"] = "c13c718b82e2ad6a1dcacb750eef1ff6c0af93d75c41946c051ed9e7c04cb43a",
        ["70-f3f"] = "988cf4d04cfb724f40aa60b1e97360328d36928f8dae90443fb66164c3ab4307",
        ["79-nz-c-premier-duration"] = "8c10ce74cb705f5f7ae758e447df869c8b33d8f509464154f3d4549b7413857e",
        ["80-nz-m-ales200"] = "02deab1455b349c410d09623871410eef9b42221bb210d3eb2b8f7d58d95624a",
        ["81-nz-m-ndc"] = "5cffa01f58d780eb5ada00bc8f796afde0af3b36a827c58462255111e501a42f",
        ["83-nz-n-ales123"] = "e1f88df52397c6e6c7d06009c5f7262957d0d033e2effd2bd291d16006384ecf",
        ["85-nz-p-radian"] = "855a47047437c959b5d6a082634fb04b2912547665fa73cf882b1a6d837463f2",
        ["85b-nz-f3k-ndc"] = "550d44da7ce2b93ed12d1d7f4b32c75c2d19f2a93412838193f5ec76706d08d5",
        ["85c-nz-f5j-ndc"] = "e4a5f7320d492085e18890526556a258b7630b1a2b482059c7e92cec8e6c8d13",
        ["85d-nz-f5k-ndc"] = "862fe7ebb7d5d091987c9e5da6a6120d323c9ca2df51838ac659fe5040e09e7e",
        ["85e-nz-f3k-gliderscore"] = "3bdd4d0b2d8de974a5dad1b73467c482921d16147ccff1af1be5fceb4d5a9138",
        ["85f-nz-q-f5k"] = "0cf0309a4f2eecca84c2484bf17617401ca03e376a33737deb5d09c4f29509c2",
        ["86-nz-x5j"] = "8e4ac66ae885b920cdb3e34c4e62a639b92402d0cb2b1a0b734b4310dd28b5fc",
        ["87-nz-h-thermal-2m"] = "d238218b9f12d3b6c6ced0b228cfd40a2f9a1b0ecedb9c24be0009094f7eaa30",
        ["88-nz-r-eres2m"] = "734f766e3b6ed32b68c603148e7d60fe830482e06790bf8de9e643107dfd2c1e",
        ["89-nz-r-ndc"] = "a2ebff213fad5d0e45dcab524f5025e64b0900d293eb5daed6caf2cde4f4630f",
        ["90-aggregate"] = "637f4a4724a11d6bd5e0cb012e724fcc3e2e2aa53c727e21cfa72d1bb82283e6",
    };

    [Fact]
    public void Every_seed_class_keeps_its_pinned_content_hash()
    {
        var actual = Corpus.All.ToDictionary(c => c.FileName, c => ClassDefinitionHashing.ComputeContentHash(c.Definition));

        actual.Should().BeEquivalentTo(PinnedHashes);
    }

    [Fact]
    public void The_hashing_options_write_a_literal_as_a_number()
    {
        JsonSerializer.Serialize<NumberOrParam>(new NumberOrParam.Literal(0.5m), ClassDefinitionHashing.HashableOptions)
            .Should().Be("0.5");
    }

    [Theory]
    [InlineData("\"599\"")]
    [InlineData("\"0.5\"")]
    public void The_ingestion_options_reject_a_literal_posted_as_a_string(string literal)
    {
        var act = () => JsonSerializer.Deserialize<ValidityRule>("{\"minRounds\":" + literal + "}", ClassDefinitionIngestion.Options);

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void The_ingestion_options_reject_a_working_time_posted_as_a_string()
    {
        var act = () => JsonSerializer.Deserialize<TaskTiming>("{\"kind\":\"Fixed\",\"workingTime\":\"599\"}", ClassDefinitionIngestion.Options);

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void The_ingestion_options_accept_a_working_time_posted_as_a_number()
    {
        var timing = JsonSerializer.Deserialize<TaskTiming>("{\"kind\":\"Fixed\",\"workingTime\":599}", ClassDefinitionIngestion.Options);

        timing!.WorkingTime.Should().Be(new NumberOrParam.Literal(599m));
    }

    [Fact]
    public void The_ingestion_options_accept_a_literal_posted_as_a_number()
    {
        var rule = JsonSerializer.Deserialize<ValidityRule>("{\"minRounds\":599}", ClassDefinitionIngestion.Options);

        rule!.MinRounds.Should().Be(new NumberOrParam.Literal(599m));
    }
}
