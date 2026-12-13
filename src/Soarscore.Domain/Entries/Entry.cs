// One competitor's record for one task-round, its own aggregate to avoid scorer-write contention.
// Working time is a scoring input, never a capture gate (F3K.7: early launches score zero).

using System.Collections.Immutable;
using System.Globalization;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;

namespace Soarscore.Domain.Entries;

/// <summary><see cref="IParsable{TSelf}"/> lets Minimal API <c>[AsParameters]</c> records
/// bind this straight from the query string.</summary>
public readonly record struct EntryId(Guid Value) : IParsable<EntryId>
{
    public static EntryId New() => new(Guid.CreateVersion7());

    public static EntryId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(string? s, IFormatProvider? provider, out EntryId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new EntryId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString();
}

/// <summary>A ruling that an attempt does not count, e.g. after F3F.1.5's provisional
/// re-flight. An annulled Entry has no result and is skipped at flight selection.</summary>
public sealed record Annulment
{
    public required string Reason { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>A correction recorded, never overwriting. Each restates the effective instrument,
/// so the latest amendment is authoritative.</summary>
public sealed record Amendment
{
    public required MeasuredValue NewValue { get; init; }

    /// <summary>Instrument after this amendment, null for a distance. Never defaulted, so
    /// clearing and retaining are distinct.</summary>
    public string? Instrument { get; init; }

    public required string Reason { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }
}

/// <summary>One raw observation, number or flag, corrected only by Amendments; ScoringService
/// resolves the effective value.</summary>
public sealed record Measurement
{
    /// <summary>Matched against MetricDefinition.Name / ScoreTerm.MetricRef in the adopted class.</summary>
    public required string Metric { get; init; }

    public required MeasuredValue Value { get; init; }

    /// <summary>Instrument read on, or null for a distance. A reading must be an exact member of
    /// its scale, never rounded; a distance keeps the metric's precision.</summary>
    public string? Instrument { get; init; }

    public required DateTimeOffset CapturedAt { get; init; }

    public ImmutableArray<Amendment> Amendments { get; init; } = [];

    /// <summary>The latest amendment's instrument, else the capture's; last appended wins
    /// whatever the At ordering.</summary>
    public string? EffectiveInstrument => Amendments.IsEmpty ? Instrument : Amendments[^1].Instrument;
}

/// <summary>
/// One attempt within the task-round's working time. Carries no launch timestamp:
/// see <see cref="Entry.OpenFlight"/> for why the rules never want one.
/// </summary>
public sealed record Flight
{
    /// <summary>Feeds the <c>flight.sequence</c> intrinsic in scoring.</summary>
    public required int Sequence { get; init; }

    public required ImmutableArray<Measurement> Measurements { get; init; }
}

/// <summary><c>Entitled</c>'s new attempt is official even if worse; a <c>Filler</c> keeps the
/// better of two. Discriminated by role, not class.</summary>
public enum ReflightRole { Original, Entitled, Filler }

/// <summary>One competitor's flying record for one task-round. Refers to the Competitor by
/// id only; changes to it still go through Competition.</summary>
public sealed partial record Entry
{
    public required EntryId Id { get; init; }

    /// <summary>The Competition this Entry belongs to.</summary>
    public required CompetitionId CompetitionRef { get; init; }

    /// <summary>The Phase.Ordinal of the task-round this Entry was opened against.</summary>
    public required int PhaseOrdinal { get; init; }

    /// <summary>The Round.Ordinal of the task-round this Entry was opened against.</summary>
    public required int RoundOrdinal { get; init; }

    /// <summary>The TaskRound.Ordinal this Entry was opened against.</summary>
    public required int TaskRoundOrdinal { get; init; }

    /// <summary>The Group this Entry belongs to, inside the Competition aggregate.</summary>
    public required GroupId GroupRef { get; init; }

    /// <summary>The Competitor registration this Entry was flown by, inside the Competition aggregate.</summary>
    public required CompetitorId CompetitorRef { get; init; }

    public required ReflightRole Role { get; init; }

    /// <summary>Round the score counts for; null means its own. Normalisation still happens
    /// within the group that hosted the flight.</summary>
    public int? CountsForRoundOrdinal { get; init; }

    /// <summary>Required exactly when <see cref="CountsForRoundOrdinal"/> is set; audit-only.</summary>
    public string? Reason { get; init; }

    /// <summary>Set when this entry is a group's dummy flight: the dummy's label, with <see cref="CompetitorRef"/> the pilot who flew it.</summary>
    public string? DummyLabel { get; init; }

    /// <summary>A ruling that this Entry does not count: it has no result.</summary>
    public Annulment? Annulment { get; init; }

    public required ImmutableArray<Flight> Flights { get; init; }

    /// <summary>Flight/Entry-scoped penalties; TaskRound/Competition-scoped ones live on Competition instead.</summary>
    public ImmutableArray<Penalty> Penalties { get; init; } = [];

    /// <summary>The creation event. Every stream begins with exactly one of these.</summary>
    public static Entry Create(EntryOpened @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return new()
        {
            Id = @event.Id,
            CompetitionRef = @event.CompetitionRef,
            PhaseOrdinal = @event.PhaseOrdinal,
            RoundOrdinal = @event.RoundOrdinal,
            TaskRoundOrdinal = @event.TaskRoundOrdinal,
            GroupRef = @event.GroupRef,
            CompetitorRef = @event.CompetitorRef,
            Role = @event.Role,
            CountsForRoundOrdinal = @event.CountsForRoundOrdinal,
            Reason = @event.Reason,
            DummyLabel = @event.DummyLabel,
            Annulment = null,
            Flights = [],
            Penalties = [],
        };
    }

    /// <summary>Inserts a new, initially empty Flight at the event's sequence.</summary>
    public Entry Apply(FlightOpened @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        var flight = new Flight
        {
            Sequence = @event.Sequence,
            Measurements = [],
        };

        // Flights stays ascending by Sequence, so positional selection means launch order under
        // any capture order.
        var index = 0;
        while (index < Flights.Length && Flights[index].Sequence < @event.Sequence)
        {
            index++;
        }

        return this with { Flights = Flights.Insert(index, flight) };
    }

    /// <summary>Appends a raw Measurement to the Flight matching <see cref="MeasurementCaptured.FlightSequence"/>.</summary>
    public Entry Apply(MeasurementCaptured @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with
        {
            Flights = ReplaceFlight(
                Flights,
                @event.FlightSequence,
                flight => flight with { Measurements = flight.Measurements.Add(@event.Measurement) }),
        };
    }

    /// <summary>Appends an Amendment to the Measurement matching <see cref="MeasurementAmended.Metric"/> within the matching Flight.</summary>
    public Entry Apply(MeasurementAmended @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with
        {
            Flights = ReplaceFlight(
                Flights,
                @event.FlightSequence,
                flight => flight with
                {
                    Measurements = ReplaceMeasurement(
                        flight.Measurements,
                        @event.Metric,
                        measurement => measurement with { Amendments = measurement.Amendments.Add(@event.Amendment) }),
                }),
        };
    }

    /// <summary>Records a ruling that this Entry does not count.</summary>
    public Entry Apply(EntryAnnulled @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { Annulment = @event.Annulment };
    }

    /// <summary>Appends a Flight/Entry-scoped Penalty.</summary>
    public Entry Apply(PenaltyRecorded @event)
    {
        ArgumentNullException.ThrowIfNull(@event);

        return this with { Penalties = Penalties.Add(@event.Penalty) };
    }

    // Sequence is a launch label: any order and gaps are fine, duplicates and non-positives are not.
    // No launch timestamp: launch timing is a class metric (F3K.7, F3K.11.3).
    public Result<FlightOpened> OpenFlight(int sequence, int? maxLaunches, DateTimeOffset at)
    {
        if (Annulment is not null)
        {
            return Result<FlightOpened>.Failure(
                "entry.annulled", "This Entry has been annulled and cannot record further flights.");
        }

        if (sequence < 1)
        {
            return Result<FlightOpened>.Failure(
                "openFlight.sequenceNotPositive",
                string.Create(CultureInfo.InvariantCulture, $"Flight sequence must be a positive launch number; got {sequence}."));
        }

        if (Flights.Any(f => f.Sequence == sequence))
        {
            return Result<FlightOpened>.Failure(
                "openFlight.duplicateSequence", string.Create(CultureInfo.InvariantCulture, $"Launch {sequence} has already been opened."));
        }

        if (maxLaunches is { } max && Flights.Length >= max)
        {
            return Result<FlightOpened>.Failure(
                "openFlight.maxLaunchesExceeded", string.Create(CultureInfo.InvariantCulture, $"This task allows at most {max} launches."));
        }

        return Result<FlightOpened>.Success(new FlightOpened(sequence, at));
    }

    // Metrics and instruments arrive resolved. A reading must be an exact member of its tape's
    // set, never rounded; without an instrument it is a distance in the metric's unit.
    public Result<MeasurementCaptured> CaptureMeasurement(
        int flightSequence,
        string metric,
        MeasuredValue value,
        DateTimeOffset capturedAt,
        ImmutableArray<MetricDefinition> metrics,
        string? instrument = null,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (Annulment is not null)
        {
            return Result<MeasurementCaptured>.Failure(
                "entry.annulled", "This Entry has been annulled and cannot record further measurements.");
        }

        var flight = Flights.FirstOrDefault(f => f.Sequence == flightSequence);
        if (flight is null)
        {
            return Result<MeasurementCaptured>.Failure(
                "captureMeasurement.flightNotFound", string.Create(CultureInfo.InvariantCulture, $"No flight with sequence {flightSequence} has been opened."));
        }

        var metricDefinition = metrics.FirstOrDefault(m => m.Name == metric);
        if (metricDefinition is null)
        {
            return Result<MeasurementCaptured>.Failure(
                "captureMeasurement.metricNotDeclared", $"'{metric}' is not a metric declared by this task.");
        }

        if (value.Kind != metricDefinition.Kind)
        {
            return Result<MeasurementCaptured>.Failure(
                "captureMeasurement.kindMismatch",
                $"'{metric}' is a {metricDefinition.Kind} metric; the captured value is a {value.Kind}.");
        }

        // A second value is a correction (MeasurementAmended), which keeps the log append-only.
        if (flight.Measurements.Any(m => m.Metric == metric))
        {
            return Result<MeasurementCaptured>.Failure(
                "captureMeasurement.alreadyCaptured",
                string.Create(CultureInfo.InvariantCulture, $"'{metric}' was already captured for flight {flightSequence}. ") +
                "Correcting a captured value is MeasurementAmended's job, not a second capture.");
        }

        // Exact scale membership; an undeclared instrument, or one bound to another metric, is refused.
        if (instrument is not null)
        {
            if (ResolveInstrument(instrument, metric, declaredInstruments, "captureMeasurement") is { } defect)
            {
                return Result<MeasurementCaptured>.Failure(defect.Code, defect.Message);
            }

            var scale = declaredInstruments.First(d => d.Instrument == instrument).Scale;
            if (value.Number is not { } reading || !scale.ContainsReading(reading))
            {
                return Result<MeasurementCaptured>.Failure(
                    "captureMeasurement.readingNotOnScale",
                    $"'{value.Number?.ToString(CultureInfo.InvariantCulture) ?? "no reading"}' is not a mark on instrument '{instrument}' — " +
                    "a reading is an exact member of the named tape's reading set.");
            }

            var read = new Measurement
            {
                Metric = metric,
                Value = value,
                Instrument = instrument,
                CapturedAt = capturedAt,
            };

            return Result<MeasurementCaptured>.Success(new MeasurementCaptured(flightSequence, read));
        }

        // The stored value is the raw observation at the metric's precision; flags have none.
        var storedValue = metricDefinition.Precision is { } precision && value.Number is { } number
            ? value with { Number = RoundingSupport.ApplyRounding(number, precision) }
            : value;

        var measurement = new Measurement
        {
            Metric = metric,
            Value = storedValue,
            CapturedAt = capturedAt,
        };

        return Result<MeasurementCaptured>.Success(new MeasurementCaptured(flightSequence, measurement));
    }

    // Reason and By are validated here as they are a substantive record of a correction.
    // Anyone may correct: it is recorded, not refused.
    public Result<MeasurementAmended> AmendMeasurement(
        int flightSequence,
        string metric,
        MeasuredValue newValue,
        string reason,
        string by,
        DateTimeOffset at,
        ImmutableArray<MetricDefinition> metrics,
        string? instrument = null,
        ImmutableArray<DeclaredInstrument> declaredInstruments = default)
    {
        ArgumentNullException.ThrowIfNull(newValue);

        if (Annulment is not null)
        {
            return Result<MeasurementAmended>.Failure(
                "entry.annulled", "This Entry has been annulled and cannot record further measurements.");
        }

        var flight = Flights.FirstOrDefault(f => f.Sequence == flightSequence);
        if (flight is null)
        {
            return Result<MeasurementAmended>.Failure(
                "amendMeasurement.flightNotFound", string.Create(CultureInfo.InvariantCulture, $"No flight with sequence {flightSequence} has been opened."));
        }

        var measurement = flight.Measurements.FirstOrDefault(m => m.Metric == metric);
        if (measurement is null)
        {
            return Result<MeasurementAmended>.Failure(
                "amendMeasurement.notCaptured",
                string.Create(CultureInfo.InvariantCulture, $"'{metric}' has not been captured for flight {flightSequence}; there is nothing to amend. ") +
                "A first value is a capture, not an amendment.");
        }

        var metricDefinition = metrics.FirstOrDefault(m => m.Name == metric);
        if (metricDefinition is null)
        {
            return Result<MeasurementAmended>.Failure(
                "amendMeasurement.metricNotDeclared", $"'{metric}' is not a metric declared by this task.");
        }

        if (newValue.Kind != metricDefinition.Kind)
        {
            return Result<MeasurementAmended>.Failure(
                "amendMeasurement.kindMismatch",
                $"'{metric}' is a {metricDefinition.Kind} metric; the amended value is a {newValue.Kind}.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<MeasurementAmended>.Failure(
                "amendMeasurement.reasonRequired",
                "A reason is required — it is the recorded justification for the correction, not an audit breadcrumb.");
        }

        if (string.IsNullOrWhiteSpace(by))
        {
            return Result<MeasurementAmended>.Failure(
                "amendMeasurement.byRequired", "By is required — a self-declared corrector's name, not an authorisation claim.");
        }

        // Instrument is the one after this amendment, restated by the handler when unchanged.
        if (instrument is not null)
        {
            return AmendWithInstrument(
                flightSequence, metric, newValue, reason, by, at, instrument, declaredInstruments);
        }

        return AmendWithoutInstrument(
            flightSequence, metric, newValue, reason, by, at, metricDefinition);
    }

    /// <summary>Named instrument must be declared and bound to this metric; null when sound.
    /// Reading membership stays with the caller.</summary>
    private static Defect? ResolveInstrument(
        string instrument, string metric, ImmutableArray<DeclaredInstrument> declaredInstruments, string codePrefix)
    {
        var binding = declaredInstruments.FirstOrDefault(d => d.Instrument == instrument);
        if (binding is null)
        {
            return new Defect(
                $"{codePrefix}.instrumentNotDeclared",
                "$.instrument",
                $"Instrument '{instrument}' is not declared by this competition — " +
                "a measurement names a declared instrument or none, never an arbitrary one.");
        }

        if (binding.Metric != metric)
        {
            return new Defect(
                $"{codePrefix}.instrumentMetricMismatch",
                "$.instrument",
                $"Instrument '{instrument}' is declared for metric '{binding.Metric}', not '{metric}'.");
        }

        return null;
    }

    // No task-round state gate: the ordinary case is a protest after the round looked finished.
    // Re-annulment overwrites, as a jury may revise a ruling.
    public static Result<EntryAnnulled> AnnulEntry(string reason, string by, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<EntryAnnulled>.Failure(
                "annulEntry.reasonRequired",
                "A reason is required — it is the recorded ruling, not an audit breadcrumb.");
        }

        if (string.IsNullOrWhiteSpace(by))
        {
            return Result<EntryAnnulled>.Failure(
                "annulEntry.byRequired", "By is required — a self-declared jury name, not an authorisation claim.");
        }

        return Result<EntryAnnulled>.Success(new EntryAnnulled(new Annulment
        {
            Reason = reason,
            By = by,
            At = at,
        }));
    }

    // Refuse an undeclared infraction type here, or PenaltyEngine would silently skip it and the
    // CD would think a penalty applied.
    public Result<PenaltyRecorded> RecordPenalty(
        Penalty penalty, ImmutableArray<PenaltyDefinition> penaltyDefinitions)
    {
        ArgumentNullException.ThrowIfNull(penalty);

        if (Annulment is not null)
        {
            return Result<PenaltyRecorded>.Failure(
                "entry.annulled", "This Entry has been annulled and cannot record a penalty.");
        }

        if (penalty.Scope is not (PenaltyScope.Flight or PenaltyScope.Entry))
        {
            return Result<PenaltyRecorded>.Failure(
                "recordPenalty.wrongScope",
                $"A penalty recorded against an Entry must be Flight or Entry scoped; got {penalty.Scope}.");
        }

        if (penalty.CompetitorRef is not null || penalty.TaskRound is not null)
        {
            return Result<PenaltyRecorded>.Failure(
                "recordPenalty.subjectNotAllowed",
                "The Entry is its own subject and coordinate; an Entry-scoped penalty must not carry a CompetitorRef or a TaskRound.");
        }

        // A discretionary penalty is decided at competition or task-round scope only, and
        // a declared penalty carries no reason. Both are checked before the infraction type.
        if (penalty.Discretionary is not null)
        {
            return Result<PenaltyRecorded>.Failure(
                "recordPenalty.discretionaryScopeNotAllowed",
                "A discretionary penalty is recorded at competition or task-round scope, not against an Entry.");
        }

        if (penalty.Reason is not null)
        {
            return Result<PenaltyRecorded>.Failure(
                "recordPenalty.reasonNotAllowed",
                "A declared penalty carries no reason; the reason belongs to a discretionary penalty.");
        }

        if (!penaltyDefinitions.Any(d => d.InfractionType == penalty.InfractionType))
        {
            return Result<PenaltyRecorded>.Failure(
                "recordPenalty.infractionTypeNotDeclared",
                $"'{penalty.InfractionType}' is not an infraction type declared by the adopted class definition.");
        }

        // Scope gate before the By check: a forbidden scope is reported first. First match wins,
        // as in PenaltyEngine.
        if (penaltyDefinitions.FirstOrDefault(d => d.InfractionType == penalty.InfractionType)
            is { } definition && definition.PermittedScopes is { } permitted
            && !permitted.Contains(penalty.Scope))
        {
            return Result<PenaltyRecorded>.Failure(
                "recordPenalty.scopeNotAllowed",
                $"'{penalty.InfractionType}' declares permitted scopes "
                + $"[{string.Join(", ", permitted)}]; {penalty.Scope} is not one of them.");
        }

        // A Flight penalty must name its launch sequence and an Entry penalty must not. It is a
        // label, not a temporal gate.
        if (penalty.Scope == PenaltyScope.Flight)
        {
            if (penalty.FlightSequence is not { } seq || seq < 1)
            {
                return Result<PenaltyRecorded>.Failure(
                    "recordPenalty.flightSequenceRequired",
                    "A Flight-scoped penalty must have a FlightSequence ≥ 1 — the launch sequence it was observed on.");
            }

            if (!Flights.Any(f => f.Sequence == seq))
            {
                return Result<PenaltyRecorded>.Failure(
                    "recordPenalty.flightNotOpened",
                    string.Create(CultureInfo.InvariantCulture, $"No flight with sequence {seq} has been opened on this Entry."));
            }
        }
        else if (penalty.FlightSequence is not null) // Scope == Entry
        {
            return Result<PenaltyRecorded>.Failure(
                "recordPenalty.flightSequenceForbidden",
                "An Entry-scoped penalty must not carry a FlightSequence — it is not attached to any attempt.");
        }

        if (penalty.By is not null && string.IsNullOrWhiteSpace(penalty.By))
        {
            return Result<PenaltyRecorded>.Failure(
                "recordPenalty.byBlank",
                "By, when supplied, must not be blank — an absent By is fine, a blank one is a typo.");
        }

        return Result<PenaltyRecorded>.Success(new PenaltyRecorded(penalty));
    }

    /// <summary>Finds the Flight matching <paramref name="sequence"/> and replaces it via <paramref name="update"/>.</summary>
    private static ImmutableArray<Flight> ReplaceFlight(
        ImmutableArray<Flight> flights,
        int sequence,
        Func<Flight, Flight> update) =>
        [.. flights.Select(flight => flight.Sequence == sequence ? update(flight) : flight)];

    /// <summary>Finds the Measurement matching <paramref name="metric"/> and replaces it via <paramref name="update"/>.</summary>
    private static ImmutableArray<Measurement> ReplaceMeasurement(
        ImmutableArray<Measurement> measurements,
        string metric,
        Func<Measurement, Measurement> update) =>
        [.. measurements.Select(measurement => measurement.Metric == metric ? update(measurement) : measurement)];

    /// <summary>Generic replay over the closed event union; Marten calls the typed overloads.</summary>
    public static Entry Apply(Entry? current, EntryEvent @event) =>
        @event switch
        {
            EntryOpened opened => Create(opened),
            FlightOpened e => Require(current, e).Apply(e),
            MeasurementCaptured e => Require(current, e).Apply(e),
            MeasurementAmended e => Require(current, e).Apply(e),
            EntryAnnulled e => Require(current, e).Apply(e),
            PenaltyRecorded e => Require(current, e).Apply(e),
            _ => throw new ArgumentException($"Unknown EntryEvent subtype: {@event.GetType().Name}", nameof(@event)),
        };

    private static Entry Require(Entry? current, EntryEvent @event) =>
        current ?? throw new ArgumentException(
            $"{@event.GetType().Name} folded with no current Entry — every stream must begin with EntryOpened.", nameof(@event));
}
