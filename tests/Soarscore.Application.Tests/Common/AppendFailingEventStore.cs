// Reads pass through; every append after the first succeedFirst is refused with the given code,
// so a handler's append-failure path can be proved without a real store.

using Soarscore.Application.Auth;
using Soarscore.Domain;

namespace Soarscore.Application.Tests.Common;

internal sealed class AppendFailingEventStore(
    IEventStore inner, string code = AppendFailingEventStore.DefaultCode, int succeedFirst = 0) : IEventStore
{
    public const string DefaultCode = "eventStore.concurrencyConflict";

    public int AppendCalls { get; private set; }

    public Task<Result<long>> AppendAsync(
        Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
    {
        AppendCalls++;
        if (AppendCalls <= succeedFirst)
        {
            return inner.AppendAsync(streamId, expected, actor, events, cancellationToken);
        }

        return Task.FromResult(Result<long>.Failure(code, "Append refused."));
    }

    public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
        Guid streamId, long fromVersion, CancellationToken cancellationToken = default) =>
        inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);

    public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
        IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default) =>
        inner.ReadStreamsAsync(streamIds, cancellationToken);

    public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
        inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
}
