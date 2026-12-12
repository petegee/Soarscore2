// Team records. A competitor holds at most one scoring team but any number of protection
// groups; the draw never sees scoring teams and scoring never sees protection groups.

using System.Collections.Immutable;

namespace Soarscore.Domain.Competitions;

/// <summary>One scoring team. <see cref="IParsable{TSelf}"/> lets query-string values
/// bind to it.</summary>
public readonly record struct ScoringTeamId(Guid Value) : IParsable<ScoringTeamId>
{
    public static ScoringTeamId New() => new(Guid.CreateVersion7());

    public static ScoringTeamId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(string? s, IFormatProvider? provider, out ScoringTeamId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new ScoringTeamId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString();
}

/// <summary>One protection group. <see cref="IParsable{TSelf}"/> lets query-string values
/// bind to it.</summary>
public readonly record struct ProtectionGroupId(Guid Value) : IParsable<ProtectionGroupId>
{
    public static ProtectionGroupId New() => new(Guid.CreateVersion7());

    public static ProtectionGroupId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(string? s, IFormatProvider? provider, out ProtectionGroupId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new ProtectionGroupId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString();
}

/// <summary>A competition-scoped team for classification, never inferred from club,
/// nationality or other person facts.</summary>
public sealed record ScoringTeam
{
    public required ScoringTeamId Id { get; init; }

    public required string Name { get; init; }
}

/// <summary>Competitors a generated draw keeps out of the same group. Draw-only: never
/// affects scores or classification.</summary>
public sealed record ProtectionGroup
{
    public required ProtectionGroupId Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Provenance only: the team this group was created to protect; null for manual
    /// groups, so deliberately not <see langword="required"/>.</summary>
    public ScoringTeamId? ScoringTeamRef { get; init; }
}

/// <summary>At most one per competitor. <see cref="Contributes"/> is false for a member who
/// competes with the team without counting towards it.</summary>
public sealed record ScoringTeamMembership
{
    public required CompetitorId CompetitorRef { get; init; }

    public required ScoringTeamId TeamRef { get; init; }

    public required bool Contributes { get; init; }
}

/// <summary>
/// Many per competitor (0..* groups) — multi-group membership is allowed and
/// expected (owner decision 3, many-to-many protection groups).
/// </summary>
public sealed record ProtectionGroupMembership
{
    public required CompetitorId CompetitorRef { get; init; }

    public required ProtectionGroupId GroupRef { get; init; }
}

/// <summary><see cref="Method"/> is a closed vocabulary (<c>bestThreeScoreSum</c> only); the
/// engine refuses an unknown token as <c>teamClassification.unknownMethod</c>.</summary>
public sealed record TeamClassificationConfiguration
{
    public required bool Enabled { get; init; }

    public required string Method { get; init; }
}

/// <summary>An unordered competitor pair, canonicalised (A has the smaller Guid) so plain record
/// equality dedups it.</summary>
public sealed record ProtectedPair
{
    public ProtectedPair(CompetitorId first, CompetitorId second)
    {
        (A, B) = first.Value.CompareTo(second.Value) <= 0
            ? (first, second)
            : (second, first);
    }

    public CompetitorId A { get; init; }

    public CompetitorId B { get; init; }

    public void Deconstruct(out CompetitorId a, out CompetitorId b) => (a, b) = (A, B);
}

/// <summary>Events to append, empty for a no-op. <see cref="GroupRef"/> is explicit because a
/// no-op emits no define event to read it from.</summary>
public sealed record ProtectScoringTeamDecision
{
    public required ProtectionGroupId GroupRef { get; init; }

    public required ImmutableArray<CompetitionEvent> Events { get; init; }
}
