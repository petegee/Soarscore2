// No GetEntry query exists, so Thens read the raw stream and fold it with Entry.Apply.
// EntryLoader is internal to Application, hence the inline copy.

using Soarscore.Application;
using Soarscore.Domain.Entries;

namespace Soarscore.Acceptance.Tests.Support;

public static class EntryReader
{
    public static async Task<Entry> LoadAsync(IEventStore eventStore, EntryId id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(eventStore);
        var read = await eventStore.ReadStreamAsync(id.Value, 0, cancellationToken);
        if (read.IsFailure)
        {
            throw new InvalidOperationException($"Could not read Entry stream {id}: {read.Code} {read.Message}");
        }

        return read.Value.Select(r => r.Event).Aggregate((Entry?)null, (current, e) => Entry.Apply(current, (EntryEvent)e))!;
    }
}
