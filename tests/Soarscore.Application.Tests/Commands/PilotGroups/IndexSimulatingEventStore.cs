// Fakes the unique (Owner, Name) index over live pilot groups: a colliding create or rename is
// refused with the real store's unique-constraint code.

using Soarscore.Application.Auth;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Application.Tests.Commands.PilotGroups;

internal sealed class IndexSimulatingEventStore : IEventStore
{
    private readonly FakeEventStore inner = new();

    /// <summary>Rows folded from the log — the index simulates the store, so it reads the log, not a shadow copy.</summary>
    public async Task<IReadOnlyList<(PersonId Owner, string Name)>> LiveRowsAsync(CancellationToken cancellationToken = default)
    {
        var all = await this.inner.ReadAllAsync(0, int.MaxValue, cancellationToken);
        if (!all.IsSuccess)
        {
            return [];
        }

        var rows = new List<(PersonId Owner, string Name)>();
        foreach (var stream in all.Value.GroupBy(e => e.StreamId))
        {
            if (FoldRow(stream.OrderBy(r => r.Version).Select(r => r.Event)) is { } row)
            {
                rows.Add(row);
            }
        }

        return rows;
    }

    public async Task<Result<long>> AppendAsync(
        Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
    {
        // The row this stream would have after the append. Only another stream's row can collide with it.
        var all = await this.inner.ReadAllAsync(0, int.MaxValue, cancellationToken);
        var prospective = FoldRow(events);
        var otherRows = new List<(PersonId Owner, string Name)>();
        if (all.IsSuccess)
        {
            foreach (var stream in all.Value.GroupBy(e => e.StreamId))
            {
                var current = FoldRow(stream.OrderBy(r => r.Version).Select(r => r.Event));
                if (stream.Key == streamId)
                {
                    prospective = FoldRow(stream.OrderBy(r => r.Version).Select(r => r.Event).Concat(events));
                }
                else if (current is { } live)
                {
                    otherRows.Add(live);
                }
            }
        }

        if (prospective is { } row && otherRows.Contains(row))
        {
            return Result<long>.Failure(
                "eventStore.uniqueConstraintViolation",
                $"A live group named '{row.Name}' already belongs to this owner.");
        }

        return await this.inner.AppendAsync(streamId, expected, actor, events, cancellationToken);
    }

    public Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
        Guid streamId, long fromVersion, CancellationToken cancellationToken = default) =>
        this.inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);

    public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
        IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default) =>
        this.inner.ReadStreamsAsync(streamIds, cancellationToken);

    public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
        long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
        this.inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);

    /// <summary>One stream's live (Owner, Name): follows renames, null after delete or for non-group
    /// streams.</summary>
    private static (PersonId Owner, string Name)? FoldRow(IEnumerable<IDomainEvent> events)
    {
        (PersonId, string)? row = null;
        foreach (var @event in events)
        {
            switch (@event)
            {
                case PilotGroupCreated created:
                    row = (created.Owner, created.Name);
                    break;
                case PilotGroupRenamed renamed when row is not null:
                    row = (row.Value.Item1, renamed.Name);
                    break;
                case PilotGroupDeleted:
                    row = null;
                    break;
            }
        }

        return row is { } live ? (live.Item1, live.Item2) : null;
    }
}
