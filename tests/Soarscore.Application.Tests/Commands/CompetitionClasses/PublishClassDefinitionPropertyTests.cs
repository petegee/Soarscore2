// Republishing identical content is a safe no-op, across random republish counts and definitions.

using CsCheck;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Common.CompetitionClasses;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

public class PublishClassDefinitionPropertyTests
{
    private static readonly Gen<ClassDefinition> AnyCorpusDefinition =
        Gen.OneOf([.. Corpus.All.Select(c => c.Definition)]);

    [Fact]
    public void Republishing_the_same_definition_any_number_of_times_always_returns_the_same_hash_and_appends_once()
    {
        (from definition in AnyCorpusDefinition from republishCount in Gen.Int[1, 5] select (definition, republishCount))
        .Sample(t =>
        {
            var eventStore = new FakeEventStore();
            var handler = new PublishClassDefinitionHandler(eventStore, new FakeClock(DateTimeOffset.UtcNow), TestActor.CurrentUser);
            var expectedHash = ClassDefinitionHashing.ComputeContentHash(t.definition);

            var results = Enumerable.Range(0, t.republishCount)
                .Select(_ => handler.HandleAsync(new PublishClassDefinition(t.definition), CancellationToken.None).GetAwaiter().GetResult())
                .ToList();

            var streamId = ClassDefinitionStreamId.From(expectedHash);

            return results.TrueForAll(r => r.IsSuccess && r.Value == expectedHash)
                && eventStore.Streams[streamId].Count == 1;
        });
    }
}
