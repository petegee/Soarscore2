namespace Soarscore.Domain.Competitions;

/// <summary>
/// The optional part of opening an Entry: the make-up datum (the round whose
/// ladder slot the score counts for, with its entitlement basis) and the dummy
/// slot a dummy flight names. All absent for an ordinary Original entry.
/// </summary>
public sealed record OpenEntryOptions(
    int? CountsForRoundOrdinal = null,
    string? Reason = null,
    string? DummyLabel = null);
