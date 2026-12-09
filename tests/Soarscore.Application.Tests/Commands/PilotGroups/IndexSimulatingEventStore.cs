// kanban/completed/rem_pilot-groups-test-coverage-gaps.md WI-1. The fake
// that stands in for the store's (Owner, Name) unique index over live pilot
// groups (WI-6's read-model compound index is the real arbiter; the real
// backend behaviour is proved in Infrastructure). Every append is checked
// against the prospective rows — folded from the log, exactly as the real
// index's trigger would — and a collision, create or rename, is refused with
// the real store's unique-constraint code. The handler-level property
// (PilotGroupUniqueNamePropertyTests) relies on this so each collision
// surfaces where it really does: create through the handler's friendly
// nameTaken pre-read, rename through this index.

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
        // The prospective row: this stream's folded row after these events
        // land. Only a row from ANOTHER stream can collide with it — the
        // stream's own current row is being replaced by the same append.
        // A first append's stream is not in the log yet, so the default is
        // the row the new events alone would mint (a create's whole row).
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

    /// <summary>
    /// Folds one stream's events to its live row: the creation's (Owner, Name),
    /// renamed along, and gone after a delete. Non-group events contribute
    /// nothing — a person stream has no row.
    /// </summary>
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
