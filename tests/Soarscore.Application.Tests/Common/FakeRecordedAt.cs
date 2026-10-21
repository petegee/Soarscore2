namespace Soarscore.Application.Tests.Common;

/// <summary>
/// The deterministic append time the per-namespace <c>FakeEventStore</c>
/// doubles stamp on a <c>RecordedEvent</c>: one second per event from the
/// epoch, by index within its own stream. Times therefore repeat across
/// streams — a fake is not a clock; tests that need a real cross-stream order
/// belong against a real store.
/// </summary>
internal static class FakeRecordedAt
{
    internal static DateTimeOffset Of(int index) => DateTimeOffset.UnixEpoch.AddSeconds(index);
}
