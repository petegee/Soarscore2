// The event-log read surface's two pure helpers — kanban/in-progress
// /competition-event-log-endpoint.md WI-1.
//
// EventName resolves the $kind discriminator every event union already
// declares ([JsonDerivedType] on the four union bases) — the same strings the
// stores use as on-disk aliases (SoarscoreEventTypes.cs's registry tag ==
// JsonDerivedType alias convention). Reflection over those attributes rather
// than a hand-written name table: the contract is the single declaration, so
// a new event type is named here the moment it is authored, with nothing to
// forget.
//
// EventLogSummarise is per-event-kind branching, never class branching — the
// class-specific values a summary cites (task codes, metric names) come from
// event payload data generically, so the core architectural law holds. The
// switch is total over the event contracts and deliberately ends with a
// null-for-unknown fallback: a future event type must degrade to name-only
// (NFR-2's additive-only line) rather than break this read surface, which is
// why the property test pins the fallback, not exhaustiveness.

using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Serialization;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Queries.Competitions;

public static class EventName
{
    private static readonly ConcurrentDictionary<Type, string> Cache = new();

    /// <summary>
    /// The $kind discriminator for one event — declared once on the event
    /// union beside the contract, resolved here by reflection and cached per
    /// concrete type. Throws when a concrete event type somehow escapes its
    /// union's [JsonDerivedType] list: that is a definition-time defect and
    /// naming it as one is correct.
    /// </summary>
    public static string Of(IDomainEvent @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        return Cache.GetOrAdd(@event.GetType(), type =>
            BaseTypesOf(type)
                .SelectMany(baseType => baseType.GetCustomAttributes<JsonDerivedTypeAttribute>())
                .Where(attribute => attribute.DerivedType == type)
                .Select(attribute => attribute.TypeDiscriminator as string)
                .FirstOrDefault(discriminator => discriminator is not null)
            ?? throw new ArgumentException($"Event type {type.Name} carries no [JsonDerivedType] discriminator on any union base.", nameof(type)));
    }

    private static IEnumerable<Type> BaseTypesOf(Type type) =>
        type.BaseType is { } baseType ? BaseTypesOf(baseType).Prepend(baseType) : [];
}

/// <summary>
/// The display vocabulary the summariser renders against — who a CompetitorId
/// is, resolved once by the handler from the competition fold plus the people
/// read model. A missing person degrades to the competitor number, so the log
/// never renders a bare id where a name was available.
/// </summary>
public sealed class EventLogNames(IReadOnlyDictionary<CompetitorId, string> competitors)
{
    public string Competitor(CompetitorId competitorRef) =>
        competitors.GetValueOrDefault(competitorRef, $"competitor {competitorRef.Value}");

    /// <summary>Labels each competitor "Name (#n)", or "competitor #n" when the person has no name on file.</summary>
    internal static async Task<EventLogNames> LoadAsync(Competition competition, IPeopleQuery peopleQuery, CancellationToken cancellationToken)
    {
        var namesByPerson = (await peopleQuery.FindByIdsAsync(
                [.. competition.Competitors.Select(c => c.PersonRef)], cancellationToken))
            .ToDictionary(p => p.Id, p => p.Name);
        return new EventLogNames(competition.Competitors.ToDictionary(
            c => c.Id,
            c => namesByPerson.TryGetValue(c.PersonRef, out var name)
                ? string.Create(CultureInfo.InvariantCulture, $"{name} (#{c.CompetitorNumber})")
                : string.Create(CultureInfo.InvariantCulture, $"competitor #{c.CompetitorNumber}")));
    }
}

public static class EventLogSummariser
{
    /// <summary>
    /// One short human-readable line per event, or null where a summary adds
    /// nothing beyond the event name. Unknown event kinds summarise to null —
    /// name-only, the graceful-degradation rule.
    /// </summary>
    public static string? Summarise(IDomainEvent @event, EventLogNames names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return @event switch
        {
            // Competition stream — setup.
            CompetitionCreated e => string.Create(CultureInfo.InvariantCulture, $"Created \"{e.Name}\" at {e.Location}, {e.StartDate:yyyy-MM-dd} to {e.EndDate:yyyy-MM-dd}"),
            CompetitorRegistered e => $"{names.Competitor(e.Competitor.Id)} registered into the field",
            CompetitorWithdrawn e => $"{names.Competitor(e.CompetitorRef)} withdrawn from the field",
            PhaseDrawn e => string.Create(CultureInfo.InvariantCulture, $"Phase {e.PhaseOrdinal} drawn: {e.Rounds.Length} round(s)")
                + (e.PrescribedBy is null ? "" : $", prescribed by {e.PrescribedBy}")
                + (e.Warnings is { Count: > 0 } ? $", {e.Warnings.Count} warning(s) recorded" : ""),
            DrawAccepted e => string.Create(CultureInfo.InvariantCulture, $"Phase {e.PhaseOrdinal} draw accepted"),
            DrawRejected e => string.Create(CultureInfo.InvariantCulture, $"Phase {e.PhaseOrdinal} draw rejected: {e.Reason}"),
            ParameterBound e => $"Parameter \"{e.Binding.ParameterName}\" bound to {Value(e.Binding.BoundValue)} by {e.Binding.By}"
                + (e.Binding.PhaseOrdinal is null ? "" : string.Create(CultureInfo.InvariantCulture, $" (phase {e.Binding.PhaseOrdinal}, round {e.Binding.RoundOrdinal})")),
            InstrumentsDeclared e => $"{e.Declaration.Instruments.Length} instrument(s) declared by {e.Declaration.By}",
            InstrumentDeclarationCorrected e => $"Instrument declaration corrected by {e.Correction.By}: {e.Correction.Reason}",
            RulesAmended => "Rules amended retroactively",

            // Competition stream — task-round lifecycle.
            TaskRoundCompleted e => string.Create(CultureInfo.InvariantCulture, $"Task-round {e.PhaseOrdinal}.{e.RoundOrdinal}.{e.TaskRoundOrdinal} completed"),
            TaskRoundAnnulled e => string.Create(CultureInfo.InvariantCulture, $"Task-round {e.PhaseOrdinal}.{e.RoundOrdinal}.{e.TaskRoundOrdinal} annulled: {e.Reason}"),
            TaskRoundReopened e => string.Create(CultureInfo.InvariantCulture, $"Task-round {e.PhaseOrdinal}.{e.RoundOrdinal}.{e.TaskRoundOrdinal} reopened: {e.Reason}"),
            Finalised e => string.Create(CultureInfo.InvariantCulture, $"{e.Finalisation.Scope} finalised (revision {e.Finalisation.Revision}) by {e.Finalisation.By}"),

            // Competition stream — field and group operations.
            GroupSpotsAssigned e => string.Create(CultureInfo.InvariantCulture, $"Field spots assigned for task-round {e.PhaseOrdinal}.{e.RoundOrdinal}.{e.TaskRoundOrdinal} ({e.Spots.Length} assigned)"),
            ReflightGroupAppended e => string.Create(CultureInfo.InvariantCulture, $"Reflight group appended to task-round {e.PhaseOrdinal}.{e.RoundOrdinal}.{e.TaskRoundOrdinal}: {e.Reason}"),
            ReflightRulingRecorded e => string.Create(CultureInfo.InvariantCulture, $"Reflight ruling for {names.Competitor(e.Ruling.CompetitorRef)} in task-round {e.Ruling.TaskRound.PhaseOrdinal}.{e.Ruling.TaskRound.RoundOrdinal}.{e.Ruling.TaskRound.TaskRoundOrdinal}: {e.Ruling.Selection} — {e.Ruling.Reason}"),
            TieBreakOutcomeRecorded e => $"Tie-break outcome recorded ({e.Outcome.Directive}): {e.Outcome.Reason}",
            Soarscore.Domain.Competitions.PenaltyRecorded e => $"Penalty recorded ({e.Penalty.Scope})"
                + (e.Penalty.CompetitorRef is { } against ? $" against {names.Competitor(against)}" : "")
                + $": {PenaltyLabel(e.Penalty)}",

            // Competition stream — teams.
            ScoringTeamDefined e => $"Scoring team \"{e.Team.Name}\" defined",
            ScoringTeamMembershipAssigned e => $"{names.Competitor(e.Membership.CompetitorRef)} assigned to scoring team {e.Membership.TeamRef.Value}"
                + (e.Membership.Contributes ? "" : " (non-contributing)"),
            ScoringTeamMembershipCleared e => $"Scoring-team membership cleared for {names.Competitor(e.CompetitorRef)}",
            ProtectionGroupDefined e => $"Protection group \"{e.Group.Name}\" defined",
            ProtectionGroupMemberAdded e => $"{names.Competitor(e.Membership.CompetitorRef)} added to protection group {e.Membership.GroupRef.Value}",
            ProtectionGroupMemberRemoved e => $"{names.Competitor(e.CompetitorRef)} removed from protection group {e.GroupRef.Value}",
            TeamClassificationConfigured e => $"Team classification {(e.Configuration.Enabled ? "enabled" : "disabled")} (method: {e.Configuration.Method})",
            BackToBackPolicyConfigured e => $"Back-to-back flying {(e.AllowBackToBacks ? "allowed" : "prevented")}",

            // Entry streams.
            EntryOpened e => string.Create(CultureInfo.InvariantCulture, $"{names.Competitor(e.CompetitorRef)} entered task-round {e.PhaseOrdinal}.{e.RoundOrdinal}.{e.TaskRoundOrdinal}")
                + (e.DummyLabel is { } dummy ? $" as {dummy}" : "")
                + (e.CountsForRoundOrdinal is { } countsFor ? string.Create(CultureInfo.InvariantCulture, $" (counts for round {countsFor}: {e.Reason})") : ""),
            FlightOpened e => string.Create(CultureInfo.InvariantCulture, $"Flight {e.Sequence} opened"),
            MeasurementCaptured e => string.Create(CultureInfo.InvariantCulture, $"Flight {e.FlightSequence}: {e.Measurement.Metric} = {Value(e.Measurement.Value)}")
                + (e.Measurement.Instrument is { } instrument ? $" (on {instrument})" : ""),
            MeasurementAmended e => string.Create(CultureInfo.InvariantCulture, $"Flight {e.FlightSequence}: {e.Metric} amended to {Value(e.Amendment.NewValue)} — {e.Amendment.Reason}"),
            EntryAnnulled e => $"Entry annulled by {e.Annulment.By}: {e.Annulment.Reason}",
            Soarscore.Domain.Entries.PenaltyRecorded e => $"Penalty recorded ({e.Penalty.Scope}): {e.Penalty.InfractionType}",

            // Person stream — authority and identity changes. Deliberately no
            // contact values or identity subjects in the summary line.
            PersonRegistered e => $"Person \"{e.Name}\" registered",
            PersonRenamed e => $"Renamed to \"{e.Name}\"",
            ContactDetailsChanged => "Contact details changed",
            ClubAffiliationChanged e => e.Club is null ? "Club affiliation cleared" : "Club affiliation changed",
            RoleGranted e => $"Role {e.Role} granted",
            RoleRevoked e => $"Role {e.Role} revoked",
            IdentityLinked e => $"Identity linked via {e.Provider}",

            // Class-definition stream.
            ClassDefinitionPublished e => $"Class definition \"{e.Definition.Name}\" published",
            ClassDefinitionRetired e => $"Class definition retired: {e.Reason}",

            // Unknown kinds summarise to nothing — name-only, never an error.
            _ => null,
        };
    }

    // A discretionary penalty names no infraction: its effect, amount and reason stand in.
    private static string PenaltyLabel(Penalty penalty)
    {
        if (penalty.Discretionary is not { } effect)
        {
            return penalty.InfractionType + (penalty.FlightSequence is { } flight ? string.Create(CultureInfo.InvariantCulture, $", flight {flight}") : string.Empty);
        }

        var amount = effect.Points is { } points
            ? " " + points.ToString("0.############", CultureInfo.InvariantCulture)
            : string.Empty;
        return string.Create(CultureInfo.InvariantCulture, $"discretionary {effect.Effect}{amount} — {penalty.Reason}");
    }

    private static string Value(MeasuredValue value) => value.Kind switch
    {
        MeasuredKind.Number => value.Number?.ToString(CultureInfo.InvariantCulture) ?? "?",
        MeasuredKind.Flag => value.Flag?.ToString(CultureInfo.InvariantCulture) ?? "?",
        _ => "?",
    };
}
