// Adding the optional duration flag to the class model must not move any
// published identity: a definition that declares no duration hashes as it did
// before the flag existed. The hashes below were recorded from the seed
// corpus before any metric carried the flag.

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
        ["10-f3k"] = "d6ab4f46cf9c567165d494da6b4ae6413059b8c4b33453f2aa0f82507037e3eb",
        ["20-f3b"] = "668b9c78a5a889430511a00433cd7962e321be27145234bb16288dfb94ca146a",
        ["30-f5j"] = "713c67ffb6e809c69e20eb97792807d5e48278e35b3a871ebba0faa96648ccf6",
        ["31-f5j-gliderscore"] = "fe0702790d656c72124f27accf1bc3c4c8f4e8b8ee9e0a04464d32aa6e6b39d0",
        ["40-f5k"] = "172addae046f53bec2e3d0e6c558062775055331f79adc66dfc7b5ce237df421",
        ["50-f3j"] = "02e136a8d7f8ae0c7a7bfe034d141028e73b96e6c7d83d92d3527c5336cd7036",
        ["60-f5l"] = "6db8f97c065546cd248fa25098037c4669eeb3f835506fee961e0107343c607f",
        ["70-f3f"] = "6954c4277944b09104b60456063cfb604bfdfc3d66b5c1f9638e04032ba4b996",
        ["79-nz-c-premier-duration"] = "63faea4f4d40fb98f090a75407ee787c7d034a5b84fb2c99f100416ec31e7f8c",
        ["80-nz-m-ales200"] = "61a6c63fc2c1b7ac331b5f7319cc0677a4f8c52a3cbe176c142e63fc2d9454cb",
        ["81-nz-m-ndc"] = "1c4850b4267a34dff7e12ee480a3ff8b5894cb507afb256036edd36ecff76421",
        ["83-nz-n-ales123"] = "132fc67c50c24c2ec531c03340a146c1ef7a1750cdf9118ad52b4f065348b09f",
        ["85-nz-p-radian"] = "4af2bcb0183d4f174c8fb3eb1f9249e79e5c570d2d8b93bdc67dd502cd9a4d7d",
        ["85b-nz-f3k-ndc"] = "bc1aa26aab0caca14cb0b40c2b988266cc3565aa84e809ac2b3dd06b8f9e8e3f",
        ["85c-nz-f5j-ndc"] = "66f35f805ac2b2ca811d9d0d5b41fb97ee094a16cec1d737586a74c7e62f889f",
        ["85d-nz-f5k-ndc"] = "bfc3caa3127cdca8a61ad1572bd791b5f4df9af1e9797499563bf0912b1189ad",
        ["85e-nz-f3k-gliderscore"] = "9b2f16e7bfe9319b98fd0992e61e6c05e3f844228cede0cfa3c8929763d76428",
        ["86-nz-x5j"] = "01eedacb9e654d6ba8d9700515f12c826c997846969826ae3169ac6ada46eefc",
        ["87-nz-h-thermal-2m"] = "56a1a77ad6661a4b006cc9fefadb57509125109b4f9b3a2d6c40393647b5eb7a",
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
                $"{seed.FileName} without the flag must hash as it did before the flag existed");
        }
    }
}
