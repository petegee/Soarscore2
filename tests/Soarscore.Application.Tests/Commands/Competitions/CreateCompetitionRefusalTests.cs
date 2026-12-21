// CreateCompetition: a class stream that cannot be read, or holds no published definition, is
// classDefinitionNotFound; a refused append surfaces the store's code.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Common.CompetitionClasses;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class CreateCompetitionRefusalTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 6, 9, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private sealed class ReadFailingEventStore(IEventStore inner) : IEventStore
    {
        public Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default) =>
            inner.AppendAsync(streamId, expected, actor, events, cancellationToken);

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
            Guid streamId, long fromVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<IReadOnlyList<RecordedEvent>>.Failure("eventStore.unavailable", "Store unavailable."));

        public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
            IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default) =>
            inner.ReadStreamsAsync(streamIds, cancellationToken);

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
            long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
            inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
    }

    private static CreateCompetition Command(string hash) =>
        new("Nationals", "Taupo", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13), hash);

    private static async Task<(FakeEventStore Store, string Hash)> SeedPublishedAsync()
    {
        var definition = ClassDefinitionFixtures.Minimal();
        var hash = ClassDefinitionHashing.ComputeContentHash(definition);
        var store = new FakeEventStore();
        await store.AppendAsync(
            ClassDefinitionStreamId.From(hash), ExpectedVersion.NoStream, TestActor.Value,
            [new ClassDefinitionPublished(hash, definition, Now)], Ct);
        return (store, hash);
    }

    [Fact]
    public async Task A_class_stream_that_cannot_be_read_fails_classDefinitionNotFound()
    {
        var handler = new CreateCompetitionHandler(new ReadFailingEventStore(new FakeEventStore()), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(Command(new string('0', 64)), Ct);

        (result.IsFailure, result.Code).Should().Be((true, "createCompetition.classDefinitionNotFound"));
    }

    [Fact]
    public async Task A_class_stream_holding_only_a_retirement_fails_classDefinitionNotFound()
    {
        var hash = new string('a', 64);
        var store = new FakeEventStore();
        await store.AppendAsync(
            ClassDefinitionStreamId.From(hash), ExpectedVersion.NoStream, TestActor.Value, [new ClassDefinitionRetired("obsolete", Now)], Ct);
        var handler = new CreateCompetitionHandler(store, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(Command(hash), Ct);

        (result.IsFailure, result.Code).Should().Be((true, "createCompetition.classDefinitionNotFound"));
    }

    [Fact]
    public async Task Creating_surfaces_a_refused_append()
    {
        var (store, hash) = await SeedPublishedAsync();
        var handler = new CreateCompetitionHandler(new AppendFailingEventStore(store), new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(Command(hash), Ct);

        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));
    }
}
