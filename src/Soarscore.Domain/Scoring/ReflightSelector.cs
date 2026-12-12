// Collapses a competitor's live entries per task-round and destination to one counting score, per the
// class's ReflightRule: the entitled pilot's re-flight counts even if worse; others take the better.

using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Domain.Scoring;

/// <summary>
/// The selection law and the shape law for reflight scoring. Static, not
/// instantiable — it owns no state, like every other stage in this namespace.
/// </summary>
public static class ReflightSelector
{
    /// <summary>
    /// The scoring key per entry, since one competitor can hold two live entries in a group.
    /// </summary>
    public static string EntryKey(Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return $"{entry.CompetitorRef}|{entry.Id}";
    }

    /// <summary>
    /// Legal live roles: one entry of any role, or one Original plus one reflight-role entry.
    /// </summary>
    public static bool ShapePermits(IReadOnlyList<ReflightRole> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);
        return roles.Count == 1
            || (roles.Count == 2
                && roles.Count(r => r == ReflightRole.Original) == 1
                && roles.Count(r => r != ReflightRole.Original) == 1);
    }

    /// <summary>
    /// An Original counts for its own round; an explicit counts-for must name an earlier round; each
    /// destination holds one entry, or one Original plus one reflight-role entry.
    /// </summary>
    public static bool ShapePermits(int roundOrdinal, IReadOnlyList<(ReflightRole Role, int? CountsFor)> liveEntries)
    {
        ArgumentNullException.ThrowIfNull(liveEntries);

        foreach (var (role, countsFor) in liveEntries)
        {
            if (countsFor is not { } destination)
                continue; // null resolves to the entry's own round — always legal

            if (role == ReflightRole.Original)
            {
                if (destination != roundOrdinal)
                    return false;
            }
            else if (destination < 1 || destination >= roundOrdinal)
            {
                return false;
            }
        }

        return liveEntries
            .GroupBy(e => e.CountsFor ?? roundOrdinal)
            .All(destinationGroup => ShapePermits([.. destinationGroup.Select(e => e.Role)]));
    }

    /// <summary>
    /// One candidate is returned as is; two are collapsed per the class's <see cref="ReflightRule"/>.
    /// A CD ruling applies only where the rulebook is silent: the rulebook always beats the CD.
    /// </summary>
    public static Result<decimal> Select(
        IReadOnlyList<(ReflightRole Role, decimal Score)> candidates,
        ReflightRule rule,
        ReflightSelection? ruledSelection = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(rule);

        if (candidates.Count == 1)
        {
            return Result<decimal>.Success(candidates[0].Score);
        }

        // Shape corruption is the caller's guard's job (ShapePermits); this is
        // the belt-and-braces that keeps the 2-candidate law below total.
        if (candidates.Count != 2)
        {
            return Result<decimal>.Failure(
                "score.reflightShapeUnsupported",
                $"A competitor holds {candidates.Count} live entries for one task-round. "
                + "Expected one, or an Original paired with one reflight role (roles seen: "
                + $"{string.Join(", ", candidates.Select(c => c.Role))}).");
        }

        var isEntitled = candidates.Any(c => c.Role == ReflightRole.Entitled);
        var (_, score) = candidates.First(c => c.Role != ReflightRole.Original);
        var original = candidates.First(c => c.Role == ReflightRole.Original);
        var selection = isEntitled ? rule.EntitledScores : rule.OthersScore;

        // RR1: a ruling fills silences only — where the class speaks, it governs.
        if (selection == ReflightSelection.UndefinedRequiresRuling && ruledSelection is { } ruled)
        {
            selection = ruled;
        }

        return selection switch
        {
            ReflightSelection.Replacement => Result<decimal>.Success(score),
            ReflightSelection.BetterOf => Result<decimal>.Success(Math.Max(original.Score, score)),
            ReflightSelection.NotPermitted => Result<decimal>.Failure(
                "score.reflightNotPermitted",
                "This class permits no re-flights; a reflight-role entry was captured anyway."),
            ReflightSelection.UndefinedRequiresRuling => Result<decimal>.Failure(
                "score.reflightRequiresRuling",
                "This class is silent on which of a competitor's attempts counts when a re-flight "
                + "is flown; a CD ruling is required, and none has been recorded."),
            _ => throw new ArgumentOutOfRangeException(
                nameof(rule), selection, "Unknown ReflightSelection."),
        };
    }
}
