// `entry_index` holds the coordinate only (scores are never projected). No unique index: a
// re-flight gives a competitor two Entries in one task-round.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;

namespace Soarscore.Application.Queries.Entries;

/// <summary>
/// Non-authoritative row for one Entry; the stream fold is authoritative.
/// </summary>
public sealed record EntrySummary(
    EntryId Id,
    CompetitionId CompetitionRef,
    int PhaseOrdinal,
    int RoundOrdinal,
    int TaskRoundOrdinal,
    GroupId GroupRef,
    CompetitorId CompetitorRef,
    ReflightRole Role);
