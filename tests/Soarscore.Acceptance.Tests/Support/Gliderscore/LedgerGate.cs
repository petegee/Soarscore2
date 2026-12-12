// Renders the explanations the steps assert with; the gate policy lives in the steps.
// No store, no HTTP.

using System.Globalization;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

public static class LedgerGate
{
    // --------------------------------------------------------------- parity
    /// <summary>Strict-mode explanation: one line per pending entry from its typed fields,
    /// plus whether the remainder is exact.</summary>
    public static string FixtureDivergenceExplanation(
        GliderscoreFixture fixture, IReadOnlyList<DivergenceEntry> pending, ComparisonReport report)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(pending);
        ArgumentNullException.ThrowIfNull(report);

        var invariant = CultureInfo.InvariantCulture;

        var lines = new List<string>
        {
            $"SOARSCORE DIVERGES FROM GLIDERSCORE on '{fixture.Slug}' — {pending.Count} pending ledgered "
            + "difference(s) in strict mode. A pending divergence is actionable debt: discharge it at source, "
            + "or re-triage it to \"disposition\": \"permanent\" with a citation if it is a decided law or a "
            + "structural fact (gs-ledger-modes.md):",
            "grain       | round | group | pilot | kind                  | expectation                    | disposition | reason",
            "------------|-------|-------|-------|-----------------------|--------------------------------|-------------|-------",
        };

        lines.AddRange(pending
            .OrderBy(d => d.Grain, StringComparer.Ordinal)
            .ThenBy(d => d.Round).ThenBy(d => d.Group).ThenBy(d => d.PilotToken())
            .Select(d => string.Format(
                invariant,
                "{0,-11} | {1,5} | {2,5} | {3,5} | {4,-21} | {5,-30} | {6,-11} | {7}",
                d.Grain, d.Round?.ToString(invariant) ?? "*", d.Group?.ToString(invariant) ?? "*",
                d.PilotToken(), SafeKind(d), Expectation(d), d.Disposition ?? "(pending)", FirstSentence(d.Reason))));

        lines.Add($"full reasons: tests/GliderscoreFixtures/{fixture.Slug}/divergences.json");

        var permanent = fixture.Divergences.Count(d => d.Permanent);
        if (permanent > 0)
        {
            lines.Add(
                $"(the fixture also carries {permanent} permanent divergence(s) — reported, never failed; "
                + "see TestResults/gs-divergences.md)");
        }

        lines.Add(report.AllGrainsExact
            ? $"Every other cell compared exact: raw {report.RawCellsCompared}/{report.OracleCells}, "
                + $"normalised {report.NormalisedCellsCompared}/{report.OracleCells}, ranking "
                + $"{report.RankingPilotsCompared} pilots."
            : $"AND {report.RawMismatches.Count + report.NormalisedMismatches.Count + report.RankingMismatches.Count} "
                + "UNLEDGERED mismatch(es) beyond the ledger — a new divergence, never a ledger edit:"
                + $"{Environment.NewLine}{report.DiffTable()}");

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>A pending entry whose divergence no longer fires is discharged;
    /// it fails in every mode, shown with its expectation.</summary>
    public static string UnwitnessedExplanation(
        GliderscoreFixture fixture, IReadOnlyList<DivergenceEntry> unwitnessed)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(unwitnessed);

        var lines = new List<string>
        {
            $"STALE LEDGER on '{fixture.Slug}' — {unwitnessed.Count} pending ledgered divergence(s) cover NO "
            + "computed mismatch: the divergence they triage no longer fires, so the entry is discharged and "
            + "must be removed from divergences.json, never silently carried (gs-ledger-modes.md WI-2):",
        };

        lines.AddRange(unwitnessed.Select(d =>
            $"  {d.Grain} r{d.Round?.ToString(CultureInfo.InvariantCulture) ?? "*"}/g{d.Group?.ToString(CultureInfo.InvariantCulture) ?? "*"} p{d.PilotToken()} "
            + $"[{SafeKind(d)}; expects {Expectation(d)}]: "
            + FirstSentence(d.Reason)));

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>The scope-break explanation: an unsupported comparison whose method now runs,
    /// or never applied, fails in every mode.</summary>
    public static string ScopeBreakExplanation(
        GliderscoreFixture fixture, IReadOnlyList<string> breaks)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(breaks);

        var lines = new List<string>
        {
            $"STALE DOCUMENTARY LEDGER on '{fixture.Slug}' — {breaks.Count} unsupported-comparison entr(ies) "
            + "no longer describe the run: the team comparison they excuse now runs, or the declared method "
            + "never applied. Remove or re-triage the entry, never silently carry it "
            + "(gs_03_exact-divergence-contracts.md):",
        };

        lines.AddRange(breaks.Select(b => $"  {b}"));

        return string.Join(Environment.NewLine, lines);
    }

    // ---------------------------------------------------------- parallel run
    /// <summary>Strict-mode explanation for pending parallel-run differences: discharge the
    /// seed class or triage to permanent with its citation.</summary>
    public static string PairDivergenceExplanation(IReadOnlyList<ParallelRunDifferenceEntry> pending)
    {
        ArgumentNullException.ThrowIfNull(pending);

        var lines = new List<string>
        {
            $"PARALLEL RUN DIVERGES FROM GLIDERSCORE — {pending.Count} pending triaged difference(s) in strict "
            + "mode. A pending split is actionable debt: fix the seed class and discharge the entry, or re-triage "
            + "it to \"disposition\": \"permanent\" with its citation (gs-ledger-modes.md):",
            "kind | grain       | round/group/pilot | cells | disposition | difference | citation",
            "-----|-------------|-------------------|-------|-------------|------------|---------",
        };

        lines.AddRange(pending
            .OrderBy(e => e.Grain, StringComparer.Ordinal)
            .ThenBy(e => e.Round).ThenBy(e => e.Group).ThenBy(e => e.PilotToken())
            .Select(e => $"{e.TriageKind,4} | {e.Grain,-11} | r{e.Round?.ToString(CultureInfo.InvariantCulture) ?? "*"}/g{e.Group?.ToString(CultureInfo.InvariantCulture) ?? "*"} "
                + $"p{e.PilotToken(),-3} | {(e.Cells?.Count ?? 0),5} | {e.Disposition ?? "(pending)",-11} | {FirstSentence(e.Difference)} | "
                + FirstSentence(e.Citation)));

        return string.Join(Environment.NewLine, lines);
    }

    // -------------------------------------------------------------- plumbing
    /// <summary>The kind without throwing: ledgers may be mid-migration, so an unknown
    /// token prints.</summary>
    private static string SafeKind(DivergenceEntry entry)
    {
        try
        {
            return entry.KindNormalized;
        }
        catch (InvalidOperationException)
        {
            return $"unknown-kind:{entry.Kind}";
        }
    }

    /// <summary>The structured expectation: pinned values for numeric entries, else the
    /// documentary scope, plus any evidence.</summary>
    private static string Expectation(DivergenceEntry entry)
    {
        var invariant = CultureInfo.InvariantCulture;
        var expectation = entry.KindNormalized switch
        {
            "numeric" => entry.Ours is { } ours && entry.Expected is { } expected
                ? $"ours {ours.ToString(invariant)} vs GS {expected.ToString(invariant)}"
                : "(pins missing)",
            "excludedOracleCell" => "oracle cell never replayed",
            "syntheticSlot" => "our-only slot, no oracle cell",
            "unsupportedComparison" => "team comparison does not run",
            _ => "(unknown kind)",
        };

        return entry.Evidence is { } evidence
            ? $"{expectation} [{evidence}]"
            : expectation;
    }

    /// <summary>The first sentence of a long reason — the one-glance form;
    /// the corpus report and the JSON carry the full text.</summary>
    private static string FirstSentence(string text)
    {
        var cut = text.IndexOf(". ", StringComparison.Ordinal);
        var sentence = cut < 0 ? text : text[..(cut + 1)];

        return sentence.Length <= 160 ? sentence : sentence[..157] + "...";
    }
}
