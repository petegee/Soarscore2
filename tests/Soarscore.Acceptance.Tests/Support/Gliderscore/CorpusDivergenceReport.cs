// kanban/completed/gs-ledger-modes.md WI-5 — the run-level corpus report:
// one artifact answering "where and how does SoarScore diverge from
// GliderScore", green or red, strict or ledgered. Written after the test run
// walks every active fixture's divergences.json and every parallel-run pair
// ledger. Generated output under TestResults/ — never a docs file, never a
// status document (board rule 7); the write is best-effort because report
// generation must never fail the run it summarises.
//
// The header pins the run identity (store + ledger mode) and the corpus
// snapshot (commit + registry active/skipped sets), and the tail names the
// fixtures with no ledgered divergences and the skipped fixtures, so the
// report distinguishes compared fixtures from never-compared ones. Compared-
// cell totals are referenced (the generated index.md block), never copied.
// Ledger visibility only: per-test outcomes live in the TRX, and a red run
// claims no coverage from this file.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Reqnroll;
using Xunit;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

public static class CorpusDivergenceReport
{
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Report rendering: emits the ledger-mode enum in its documented lowercase spelling — the same 'strict'/'ledgered' tokens the SOARSCORE_GS_LEDGER_MODE values and gs-ledger-modes.md use — into the generated TestResults report; the text is display-only, never compared, parsed or persisted case-sensitively, and no security decision reads it.")]
    public static string Write()
    {
        var mode = GsLedgerModeReader.FromEnvironment();
        var store = Environment.GetEnvironmentVariable("SOARSCORE_TEST_STORE") ?? "postgres";
        var invariant = System.Globalization.CultureInfo.InvariantCulture;

        var lines = new List<string>
        {
            "# SoarScore ↔ GliderScore divergence report",
            "",
            $"Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm}UTC by the gliderscore acceptance run — "
            + $"SOARSCORE_TEST_STORE={store}, {GsLedgerModeReader.EnvironmentVariableName}={mode.ToString().ToLowerInvariant()}.",
            "",
            SnapshotIdentityLine(),
            "",
            "Ledger visibility only: this file lists committed ledger entries, never the run's verdict. "
            + "Which assertions ran, passed, failed or skipped lives in the test results (one TRX per backend "
            + "in CI); a run that did not finish green claims no coverage from this file. Unsupported "
            + "comparisons (grains the harness never runs) appear below as documentary entries; skipped "
            + "fixtures are listed at the end and are never compared.",
            "",
            "Every ledgered, triaged difference between SoarScore and GliderScore across the corpus. "
            + "`pending` entries are actionable debt (strict mode fails them); `permanent` entries are decided "
            + "laws or structural facts (kanban/deferred-decisions.md) — reported, never failed. "
            + "The full reason text lives in the fixture's divergences.json / parallel-run/<seed>.json.",
            "",
        };

        var fixtureEntryTotal = 0;

        lines.Add("## Parity fixtures (replay)");
        lines.Add("");

        foreach (var slug in FixtureLoader.ActiveSlugs())
        {
            var fixture = FixtureLoader.Load(slug);

            if (fixture.Divergences.Count == 0)
            {
                continue;
            }

            var permanent = fixture.Divergences.Count(d => d.Permanent);

            lines.Add($"### {slug} — {fixture.Divergences.Count} "
                + (fixture.Divergences.Count == 1 ? "entry" : "entries") + $", {permanent} permanent");
            lines.Add(
                "grain       | round | group | pilot | kind                  | expectation                    | disposition | reason");
            lines.Add(
                "------------|-------|-------|-------|-----------------------|--------------------------------|-------------|-------");

            foreach (var d in fixture.Divergences
                .OrderBy(d => d.Grain, StringComparer.Ordinal)
                .ThenBy(d => d.Round).ThenBy(d => d.Group).ThenBy(d => d.PilotToken()))
            {
                lines.Add(string.Format(
                    invariant,
                    "{0,-11} | {1,5} | {2,5} | {3,5} | {4,-21} | {5,-30} | {6,-11} | {7}",
                    d.Grain, d.Round?.ToString(invariant) ?? "*", d.Group?.ToString(invariant) ?? "*",
                    d.PilotToken(), RenderKind(d), RenderExpectation(d),
                    d.Disposition ?? "(pending)", d.Reason));
            }

            lines.Add("");
            fixtureEntryTotal += fixture.Divergences.Count;
        }

        var pairEntryTotal = 0;

        lines.Add("## Parallel-run pairs (seed class vs GS on the day)");
        lines.Add("");

        foreach (var slug in FixtureLoader.ActiveSlugs())
        {
            var pairDirectory = Path.Combine(FixtureLoader.ResolveCorpusDirectory(), slug, "parallel-run");

            if (!Directory.Exists(pairDirectory))
            {
                continue;
            }

            foreach (var ledgerPath in Directory.GetFiles(pairDirectory, "*.json").Order())
            {
                var seedSlug = Path.GetFileNameWithoutExtension(ledgerPath);
                var ledger = ParallelRunLedgerLoader.Load(slug, seedSlug);

                if (ledger.TriagedDifferences.Count == 0)
                {
                    continue;
                }

                var permanent = ledger.TriagedDifferences.Count(e => e.Permanent);

                lines.Add($"### {slug} under {seedSlug} — {ledger.TriagedDifferences.Count} "
                    + (ledger.TriagedDifferences.Count == 1 ? "entry" : "entries") + $", {permanent} permanent");
                lines.Add(
                    "kind | grain       | round/group/pilot | cells | disposition | difference | citation");
                lines.Add(
                    "-----|-------------|-------------------|-------|-------------|------------|---------");

                foreach (var e in ledger.TriagedDifferences
                    .OrderBy(e => e.Grain, StringComparer.Ordinal)
                    .ThenBy(e => e.Round).ThenBy(e => e.Group).ThenBy(e => e.PilotToken()))
                {
                    lines.Add($"{e.TriageKind,4} | {e.Grain,-11} | r{e.Round?.ToString(invariant) ?? "*"}/g{e.Group?.ToString(invariant) ?? "*"} "
                        + $"p{e.PilotToken(),-3} | {(e.Cells?.Count ?? 0),5} | {e.Disposition ?? "(pending)",-11} | {e.Difference} | {e.Citation}");

                    // gs_03 — the declared exact set beside the prose: every
                    // declared cell with both pinned values, so the report
                    // answers "which cells, which values" structurally.
                    foreach (var cell in (e.Cells ?? []).OrderBy(c => c.Round).ThenBy(c => c.Group).ThenBy(c => c.PilotNo))
                    {
                        lines.Add($"         |             |   r{cell.Round}/g{cell.Group} p{cell.PilotNo}: "
                            + $"seed-run {cell.Seed?.ToString(invariant) ?? "(none)"} vs GS oracle "
                            + $"{cell.Gs?.ToString(invariant) ?? "(none)"}");
                    }
                }

                lines.Add("");
                pairEntryTotal += ledger.TriagedDifferences.Count;
            }
        }

        lines.Add(
            $"Totals: parity {fixtureEntryTotal} entr"
            + (fixtureEntryTotal == 1 ? "y" : "ies") + $", parallel-run {pairEntryTotal} entr"
            + (pairEntryTotal == 1 ? "y" : "ies") + ".");
        lines.Add("");

        // Compared vs never-compared, explicitly: fixtures with an empty
        // ledger compare exact on every grain when their tests pass (TRX),
        // while skipped registry fixtures never replay at all.
        var exactSlugs = new List<string>();

        foreach (var slug in FixtureLoader.ActiveSlugs())
        {
            if (FixtureLoader.Load(slug).Divergences.Count == 0)
            {
                exactSlugs.Add(slug);
            }
        }

        lines.Add("## Fixtures with no ledgered divergences");
        lines.Add("");
        lines.Add(exactSlugs.Count == 0
            ? "None — every active fixture carries ledgered entries above."
            : string.Join(", ", exactSlugs)
                + " — exact on every compared grain when their tests pass (see the TRX).");
        lines.Add("");

        var skipped = CorpusReplayRegistry.ManifestEntries()
            .Where(e => e.Status == "skipped")
            .Select(e => e.Slug)
            .ToList();

        lines.Add("## Skipped fixtures (never compared)");
        lines.Add("");
        lines.Add(skipped.Count == 0
            ? "None."
            : string.Join(", ", skipped)
                + " — skipped in the registry; no replay runs and no comparison is claimed.");
        lines.Add("");

        var path = PathFor();

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Join(Environment.NewLine, lines) + Environment.NewLine);

        return path;
    }

    /// <summary>The corpus snapshot identity: which commit and which
    /// registry set this run's ledgers were read from. Compared-cell totals
    /// are referenced (the generated index.md block), never copied, so this
    /// line cannot drift from the summaries `corpus.py regen --check` gates.
    /// Best-effort like the rest of the report: the hook swallows failures.
    /// </summary>
    private static string SnapshotIdentityLine()
    {
        var sha = Environment.GetEnvironmentVariable("GITHUB_SHA");
        var commit = string.IsNullOrWhiteSpace(sha)
            ? "working tree (no GITHUB_SHA)"
            : $"commit {sha[..Math.Min(12, sha.Length)]}";

        var manifest = CorpusReplayRegistry.ManifestEntries();
        var active = manifest.Where(e => e.Status == "active").Select(e => e.Slug).ToList();
        var skipped = manifest.Where(e => e.Status == "skipped").Select(e => e.Slug).ToList();

        return $"Corpus snapshot: {commit}; corpus-registry.json schema v3 — "
            + $"{active.Count} active ({string.Join(", ", active)}), "
            + $"{skipped.Count} skipped ({string.Join(", ", skipped)}). "
            + "Compared-cell totals per fixture: tests/GliderscoreFixtures/index.md "
            + "(generated oracle-coverage block, `corpus.py regen --check` gated); "
            + "seed coverage: tests/GliderscoreFixtures/parallel-run-mapping.md.";
    }

    /// <summary>gs_03 — the structured kind without throwing: the report is
    /// best-effort visibility, so an unknown token prints instead of
    /// breaking the run (the compare itself fails it loudly).</summary>
    private static string RenderKind(DivergenceEntry entry)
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

    /// <summary>gs_03 — the structured expectation one-liner beside the
    /// prose: pinned ours-vs-expected values for numeric entries, the
    /// documentary scope otherwise, with the evidence reference where one
    /// is declared.</summary>
    private static string RenderExpectation(DivergenceEntry entry)
    {
        var invariant = System.Globalization.CultureInfo.InvariantCulture;

        string expectation;
        try
        {
            expectation = entry.KindNormalized switch
            {
                "numeric" => entry.Ours is { } ours && entry.Expected is { } expected
                    ? $"ours {ours.ToString(invariant)} vs GS {expected.ToString(invariant)}"
                    : "(pins missing)",
                "excludedOracleCell" => "oracle cell never replayed",
                "syntheticSlot" => "our-only slot, no oracle cell",
                "unsupportedComparison" => "team comparison does not run",
                _ => "(unknown kind)",
            };
        }
        catch (InvalidOperationException)
        {
            expectation = "(unknown kind)";
        }

        return entry.Evidence is { } evidence
            ? $"{expectation} [{evidence}]"
            : expectation;
    }

    /// <summary>TestResults/ off the repository root — the same walk-up
    /// FixtureLoader uses, so the path follows the tree, not the runner.</summary>
    private static string PathFor() => Path.Combine(ResultsDirectory(), "gs-divergences.md");

    internal static string ResultsDirectory() =>
        Path.Combine(Directory.GetParent(FixtureLoader.ResolveCorpusDirectory())!.Parent!.FullName, "TestResults");
}

/// <summary>The Reqnroll hook — one report per test run, after everything.</summary>
[Binding]
public sealed class CorpusDivergenceReportHook
{
    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Boundary catch in a Reqnroll AfterTestRun hook: the divergence report is visibility, never a gate, and Write() can fail in unrelated ways (file IO, a read-only CI volume, path policy, a registry-load throw) that must not fail the run it summarises; enumerating specific exception types would leave an unlisted one crashing the whole acceptance run, so the hook reports the failure's message to stderr and lets the run continue.")]
    [AfterTestRun]
    public static void AfterTestRun()
    {
        // Best-effort: the report is visibility, not a gate — a write failure
        // (read-only CI volume, path policy) must not fail the run.
        try
        {
            var path = CorpusDivergenceReport.Write();
            Console.WriteLine($"GS divergence report: {path}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"GS divergence report could not be written: {ex.Message}");
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Boundary catch in a Reqnroll AfterTestRun hook: the parallel-run HTML report is visibility, never a gate, and Write() can fail in unrelated ways (file IO, a read-only CI volume, path policy, a faulted replay) that must not fail the run it summarises; the hook reports the failure's message to stderr and lets the run continue.")]
    [AfterTestRun]
    public static void AfterTestRunParallelRunHtml()
    {
        try
        {
            var path = ParallelRunHtmlReport.Write();
            Console.WriteLine($"GS parallel-run HTML report: {path}");
            ComparisonPages.Write(Path.GetDirectoryName(path)!);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"GS parallel-run HTML report could not be written: {ex.Message}");
        }
    }
}

/// <summary>Writes the GS-vs-SS side-by-side comparison pages and the index that
/// links them next to the parallel-run report, by running the same script CI runs.
/// Skipped on CI, whose workflow runs it as its own step.</summary>
internal static class ComparisonPages
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    public static void Write(string resultsDirectory)
    {
        if (Environment.GetEnvironmentVariable("CI") is { Length: > 0 })
        {
            return;
        }

        var repositoryRoot = Directory.GetParent(resultsDirectory)!.FullName;
        var script = Path.Combine(repositoryRoot, "build", "gs-ss-comparison.sh");
        if (!File.Exists(script))
        {
            return;
        }

        using var process = Process.Start(new ProcessStartInfo("bash")
        {
            ArgumentList = { script, resultsDirectory },
            WorkingDirectory = repositoryRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var cancellation = TestContext.Current.CancellationToken;
        var output = process.StandardOutput.ReadToEndAsync(cancellation);
        var errors = process.StandardError.ReadToEndAsync(cancellation);

        if (!process.WaitForExit(Limit))
        {
            process.Kill(entireProcessTree: true);
            Console.Error.WriteLine("GS comparison pages timed out.");
            return;
        }

        Task.WaitAll(output, errors);
        Console.WriteLine(process.ExitCode == 0
            ? $"GS comparison pages: {Path.Combine(resultsDirectory, "gs-index.html")}"
            : $"GS comparison pages failed ({process.ExitCode}): {errors.Result}");
    }
}
