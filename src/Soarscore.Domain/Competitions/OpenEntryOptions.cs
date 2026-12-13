namespace Soarscore.Domain.Competitions;

/// <summary>Make-up round and its basis, and the dummy slot; all absent for an Original entry.</summary>
public sealed record OpenEntryOptions(
    int? CountsForRoundOrdinal = null,
    string? Reason = null,
    string? DummyLabel = null);
