using System.Collections.Immutable;

namespace Soarscore.Domain.Competitions;

/// <summary>Freezes results for a phase or the whole competition. Reopening appends a further
/// revision; nothing is overwritten.</summary>
public sealed record Finalisation
{
    public required FinalisationScope Scope { get; init; }

    public required int Revision { get; init; }

    public required string By { get; init; }

    public required DateTimeOffset At { get; init; }

    /// <summary>1..*.</summary>
    public required ImmutableArray<DeclaredResult> DeclaredResults { get; init; }

    /// <summary>Team results as declared at finalisation, never re-derived; empty except at competition
    /// scope. Later corrections show as divergence, not edits here.</summary>
    public ImmutableArray<DeclaredTeamResult> DeclaredTeamResults { get; init; } = [];

    /// <summary>The organiser's ruling for finalising below a class minimum; null when none was needed.</summary>
    public string? BelowMinimumReason { get; init; }

    /// <summary>Minima unmet at declaration, one per phase and minimum; empty when all were met.</summary>
    public ImmutableArray<UnmetMinimum> UnmetMinima { get; init; } = [];
}

public enum ValidityMinimum { MinRounds, MinTasks }

/// <summary>A class validity minimum the competition had not reached when it was finalised.</summary>
public sealed record UnmetMinimum
{
    public required int PhaseOrdinal { get; init; }

    public required ValidityMinimum Minimum { get; init; }

    public required decimal Required { get; init; }

    public required int Achieved { get; init; }
}
