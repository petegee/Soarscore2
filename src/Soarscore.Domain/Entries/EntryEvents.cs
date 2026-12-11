// Event contracts for the Entry aggregate; EntryAnnulled covers F3F.1.5. TaskRound/Competition
// penalties belong to Competition. Payloads reuse Domain value objects.

using System.Text.Json.Serialization;
using Soarscore.Domain.Competitions;

namespace Soarscore.Domain.Entries;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(EntryOpened), "entryOpened")]
[JsonDerivedType(typeof(FlightOpened), "flightOpened")]
[JsonDerivedType(typeof(MeasurementCaptured), "measurementCaptured")]
[JsonDerivedType(typeof(MeasurementAmended), "measurementAmended")]
[JsonDerivedType(typeof(EntryAnnulled), "entryAnnulled")]
[JsonDerivedType(typeof(PenaltyRecorded), "penaltyRecorded")]
public abstract record EntryEvent : IDomainEvent
{
    private protected EntryEvent() { }
}

/// <summary>Opens one competitor's record for one task-round. The counts-for round and its
/// reason are optional; the write side validates them.</summary>
public sealed record EntryOpened(
    EntryId Id,
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId GroupRef,
    CompetitorId CompetitorRef,
    ReflightRole Role,
    DateTimeOffset At,
    int? CountsForRoundOrdinal = null,
    string? Reason = null,
    string? DummyLabel = null) : EntryEvent;

/// <summary>Appends a new, initially empty Flight at the given sequence.</summary>
public sealed record FlightOpened(
    int Sequence,
    DateTimeOffset At) : EntryEvent;

/// <summary>Appends a raw Measurement to the Flight matching <see cref="FlightSequence"/>.</summary>
public sealed record MeasurementCaptured(
    int FlightSequence,
    Measurement Measurement) : EntryEvent;

/// <summary>Appends an Amendment to one Measurement, never overwriting the original.</summary>
public sealed record MeasurementAmended(
    int FlightSequence,
    string Metric,
    Amendment Amendment) : EntryEvent;

/// <summary>A ruling that this Entry does not count.</summary>
public sealed record EntryAnnulled(Annulment Annulment) : EntryEvent;

/// <summary>A Flight/Entry-scoped Penalty.</summary>
public sealed record PenaltyRecorded(Penalty Penalty) : EntryEvent;
