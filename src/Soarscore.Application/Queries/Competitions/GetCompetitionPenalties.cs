// The competition's penalty list: every recorded penalty on the competition
// stream and on every entry stream, on one timeline by append time. Any
// authenticated caller reads the same list (CommandPolicyTable). Read from the
// streams, as the event log is; no read model holds penalties (LADR-0001 §3).

using System.Collections.Immutable;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using CompetitionPenaltyRecorded = Soarscore.Domain.Competitions.PenaltyRecorded;
using EntryPenaltyRecorded = Soarscore.Domain.Entries.PenaltyRecorded;

namespace Soarscore.Application.Queries.Competitions;

/// <summary>
/// One listed penalty. <see cref="Competitor"/> uses the event log's "Name (#n)" label.
/// <see cref="InfractionType"/> is set on a declared penalty; <see cref="Effect"/> and
/// <see cref="Reason"/> on a discretionary one. <see cref="Amount"/> is set only on a
/// points deduction, and <see cref="FlightSequence"/> only on a Flight-scoped penalty.
/// <see cref="By"/> is the recorder, when one was supplied.
/// </summary>
public sealed record CompetitionPenaltyView(
    string? Competitor,
    PenaltyScope Scope,
    int? FlightSequence,
    string? InfractionType,
    PenaltyEffect? Effect,
    decimal? Amount,
    string? Reason,
    string? By);

/// <summary>GET /competition-penalties: the penalties of one competition, oldest first.</summary>
public readonly record struct GetCompetitionPenalties(CompetitionId Id) : IQuery<IReadOnlyList<CompetitionPenaltyView>>;

public sealed class GetCompetitionPenaltiesHandler(
    IEventStore eventStore,
    IEntryQuery entryQuery,
    IPeopleQuery peopleQuery) : IQueryHandler<GetCompetitionPenalties, IReadOnlyList<CompetitionPenaltyView>>
{
    public async Task<Result<IReadOnlyList<CompetitionPenaltyView>>> HandleAsync(GetCompetitionPenalties query, CancellationToken cancellationToken)
    {
        var competitionRead = await eventStore.ReadStreamAsync(query.Id.Value, 0, cancellationToken);
        if (competitionRead.IsFailure)
        {
            return Result<IReadOnlyList<CompetitionPenaltyView>>.Failure(competitionRead.Code!, competitionRead.Message!, competitionRead.Defects);
        }

        var competitionEvents = competitionRead.Value;
        if (competitionEvents.Count == 0)
        {
            return Result<IReadOnlyList<CompetitionPenaltyView>>.Failure(
                "competition.notFound", $"No competition found with id {query.Id}.");
        }

        var competition = competitionEvents.Aggregate(
            (Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e.Event))!;
        var names = await EventLogNames.LoadAsync(competition, peopleQuery, cancellationToken);

        var rows = new List<PenaltyRow>();
        AddPenalties(rows, competitionEvents, entryCompetitor: null);

        var entries = await entryQuery.FindAsync(query.Id, null, null, null, null, null, cancellationToken: cancellationToken);
        foreach (var entry in entries)
        {
            var entryRead = await eventStore.ReadStreamAsync(entry.Id.Value, 0, cancellationToken);
            if (entryRead.IsFailure)
            {
                return Result<IReadOnlyList<CompetitionPenaltyView>>.Failure(entryRead.Code!, entryRead.Message!, entryRead.Defects);
            }

            AddPenalties(rows, entryRead.Value, entry.CompetitorRef);
        }

        // Ties on append time fall to stream id, then version, so the order is total and stable.
        var listed = rows
            .OrderBy(r => r.Recorded.RecordedAt)
            .ThenBy(r => r.Recorded.StreamId)
            .ThenBy(r => r.Recorded.Version)
            .Select(r => View(r, names))
            .ToImmutableArray();

        return Result<IReadOnlyList<CompetitionPenaltyView>>.Success(listed);
    }

    private sealed record PenaltyRow(RecordedEvent Recorded, Penalty Penalty, CompetitorId? EntryCompetitor);

    // An entry's penalties name no competitor themselves, so the entry's competitor is passed in.
    private static void AddPenalties(List<PenaltyRow> rows, IReadOnlyList<RecordedEvent> stream, CompetitorId? entryCompetitor)
    {
        foreach (var recorded in stream)
        {
            var penalty = recorded.Event switch
            {
                CompetitionPenaltyRecorded e => e.Penalty,
                EntryPenaltyRecorded e => e.Penalty,
                _ => null,
            };
            if (penalty is not null)
            {
                rows.Add(new PenaltyRow(recorded, penalty, entryCompetitor));
            }
        }
    }

    private static CompetitionPenaltyView View(PenaltyRow row, EventLogNames names)
    {
        var penalty = row.Penalty;
        var competitor = penalty.CompetitorRef ?? row.EntryCompetitor;
        return new CompetitionPenaltyView(
            competitor is { } c ? names.Competitor(c) : null,
            penalty.Scope,
            penalty.FlightSequence,
            penalty.InfractionType,
            penalty.Discretionary?.Effect,
            penalty.Discretionary?.Points,
            penalty.Reason,
            penalty.By);
    }
}
