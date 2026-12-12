namespace Soarscore.Application.Tests.Common;

/// <summary>The fake stores' append time: epoch plus one second per index within a stream. Times
/// repeat across streams, so tests needing cross-stream order use a real store.</summary>
internal static class FakeRecordedAt
{
    internal static DateTimeOffset Of(int index) => DateTimeOffset.UnixEpoch.AddSeconds(index);
}
