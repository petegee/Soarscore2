// The optional duration flag must not move published identity: each recorded hash is of a seed
// with its flags cleared.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

public class DurationFlagHashTests
{
    private static readonly ImmutableDictionary<string, string> RecordedHashes = new Dictionary<string, string>
    {
        ["10-f3k"] = "5d7955503845f7491f1636aa1f4e82c6e9d9c83d0cbb56e56176e666188caa44",
        ["20-f3b"] = "668b9c78a5a889430511a00433cd7962e321be27145234bb16288dfb94ca146a",
        ["30-f5j"] = "713c67ffb6e809c69e20eb97792807d5e48278e35b3a871ebba0faa96648ccf6",
        ["31-f5j-gliderscore"] = "fe0702790d656c72124f27accf1bc3c4c8f4e8b8ee9e0a04464d32aa6e6b39d0",
        ["40-f5k"] = "172addae046f53bec2e3d0e6c558062775055331f79adc66dfc7b5ce237df421",
        ["50-f3j"] = "02e136a8d7f8ae0c7a7bfe034d141028e73b96e6c7d83d92d3527c5336cd7036",
        ["60-f5l"] = "6db8f97c065546cd248fa25098037c4669eeb3f835506fee961e0107343c607f",
        ["70-f3f"] = "6954c4277944b09104b60456063cfb604bfdfc3d66b5c1f9638e04032ba4b996",
        ["79-nz-c-premier-duration"] = "63faea4f4d40fb98f090a75407ee787c7d034a5b84fb2c99f100416ec31e7f8c",
        ["80-nz-m-ales200"] = "98dc2a720bd3b8fe4ad02228c622583704a022954ad1d7513547745d2b366216",
        ["81-nz-m-ndc"] = "45b9243a16ba41ba746eb2ce3b2aa19e5eb75a7d83fe0e1415cd5879701a62f2",
        ["83-nz-n-ales123"] = "63afcf7197f211de37491c2d56ae41ada27d83cfe5704589a68d89b71739f93a",
        ["85-nz-p-radian"] = "0166d0356efec77ab1a94027b0b50ff09925f5aae5b4ffd081d6bd4fcec2c42e",
        ["85b-nz-f3k-ndc"] = "d6b2002f773962bb5d9389ccccb33a6d816310a4a40b7367d43d702418d2903e",
        ["85c-nz-f5j-ndc"] = "66f35f805ac2b2ca811d9d0d5b41fb97ee094a16cec1d737586a74c7e62f889f",
        ["85d-nz-f5k-ndc"] = "bfc3caa3127cdca8a61ad1572bd791b5f4df9af1e9797499563bf0912b1189ad",
        ["85e-nz-f3k-gliderscore"] = "9b2f16e7bfe9319b98fd0992e61e6c05e3f844228cede0cfa3c8929763d76428",
        ["85f-nz-q-f5k"] = "afa00feaa4b681e45738886eaaf3d8e0602e4a09794cbe3d43731363890d6521",
        ["86-nz-x5j"] = "6b391151add8a526b77484c2f792275c8cae021de29e021d209e8c30956c4db8",
        ["87-nz-h-thermal-2m"] = "035b9a5355c97b5ba86937a8c70bce8cbcafa0e1e353bbf75ce100d699fcf241",
        ["88-nz-r-eres2m"] = "d780e31cc1abb45844da2d92d77440328116f88ae62a21f9a3e42001b8469e79",
        ["89-nz-r-ndc"] = "3af7540da95c1ae2332e33d02ad9b76997ff55f6e6beb6936b0cf65d6668120d",
        ["90-aggregate"] = "995e09f9dd88189f8ed0d72b479bcde909618974f9b559ddf147828ef59e6ccd",
    }.ToImmutableDictionary();

    [Fact]
    public void Every_seed_with_its_duration_flags_cleared_keeps_its_recorded_content_hash()
    {
        Corpus.All.Select(c => c.FileName).Should().BeEquivalentTo(RecordedHashes.Keys,
            "the recorded set must cover exactly the shipped corpus");

        foreach (var seed in Corpus.All)
        {
            var cleared = seed.Definition with
            {
                Phases =
                [
                    .. seed.Definition.Phases.Select(phase => phase with
                    {
                        Tasks =
                        [
                            .. phase.Tasks.Select(task => task with
                            {
                                Metrics = [.. task.Metrics.Select(m => m with { Duration = null })],
                            }),
                        ],
                    }),
                ],
            };

            ClassDefinitionHashing.ComputeContentHash(cleared).Should().Be(
                RecordedHashes[seed.FileName],
                $"{seed.FileName} without the flag must keep its recorded identity");
        }
    }
}
