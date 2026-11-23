// The run-level HTML report of every GliderScore parallel run replayed in this
// test process: per pair, how much was compared, every difference with its
// triage status, untriaged and stale entries, and the pairs that were
// registered but never run. Generated under TestResults/ after the run, green
// or red; the write is best-effort because report generation must never fail
// the run it summarises.

using System.Globalization;
using System.Net;
using System.Text;

namespace Soarscore.Acceptance.Tests.Support.Gliderscore;

public static class ParallelRunHtmlReport
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Write()
    {
        var path = Path.Combine(CorpusDivergenceReport.ResultsDirectory(), "gs-parallel-run.html");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Render(GliderscoreRuns.ParallelRunsStarted()), new UTF8Encoding(false));

        return path;
    }

    internal static string Render(IReadOnlyList<(string Slug, string Seed, Task<ParallelRun> Run)> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);

        var store = Environment.GetEnvironmentVariable("SOARSCORE_TEST_STORE") ?? "postgres";
        var html = new StringBuilder();

        html.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">")
            .Append("<title>GS vs SS parallel run</title><style>").Append(Css).Append("</style></head><body>");

        html.Append("<h1>GliderScore vs Soarscore — parallel run</h1>");
        html.Append(Invariant, $"<p class=\"meta\">Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC · store <code>{Enc(store)}</code> · "
            + $"ledger mode <code>{Enc(GsLedgerModeReader.FromEnvironment().ToString())}</code>. ");
        html.Append("Covers the pairs replayed in this test run; a filtered run lists the rest under “not run”. "
            + "“GS” is the GliderScore oracle, “SS” is the seed class replayed through Soarscore.</p>");

        var rows = runs.Select(Describe).ToList();

        AppendOverview(html, rows);

        foreach (var row in rows)
        {
            AppendPair(html, row);
        }

        AppendNotRun(html, runs);
        AppendUnregistered(html);

        html.Append("</body></html>");

        return html.ToString();
    }

    private sealed record PairRow(
        string Slug,
        string Seed,
        string Status,
        string StatusClass,
        ParallelRun? Run,
        string? Error);

    private static PairRow Describe((string Slug, string Seed, Task<ParallelRun> Run) entry)
    {
        var task = entry.Run;

        if (task.IsFaulted)
        {
            var error = task.Exception!.GetBaseException();

            return new PairRow(entry.Slug, entry.Seed, "ERROR", "bad", null, $"{error.GetType().Name}: {error.Message}");
        }

        if (!task.IsCompletedSuccessfully)
        {
            return new PairRow(entry.Slug, entry.Seed, "UNFINISHED", "bad", null, "The replay had not finished when the run ended.");
        }

        var run = task.Result;
        var report = run.Report;

        var (status, css) = report.Verdict switch
        {
            ParallelRunVerdict.Exact => ("EXACT", "ok"),
            ParallelRunVerdict.MatchesTriagedSet => ("TRIAGED", "warn"),
            _ => ("MISMATCH", "bad"),
        };

        return new PairRow(entry.Slug, entry.Seed, status, css, run, null);
    }

    private static void AppendOverview(StringBuilder html, List<PairRow> rows)
    {
        var count = rows.Count;

        html.Append("<h2>Overview</h2>");

        if (count == 0)
        {
            html.Append("<p class=\"bad\">No parallel-run pair was replayed in this test run.</p>");

            return;
        }

        html.Append(Invariant, $"<p>{count} pair(s): "
            + $"<span class=\"ok\">{rows.Count(r => r.Status == "EXACT")} exact</span>, "
            + $"<span class=\"warn\">{rows.Count(r => r.Status == "TRIAGED")} differ only as triaged</span>, "
            + $"<span class=\"bad\">{rows.Count(r => r.StatusClass == "bad")} need attention</span>.</p>");

        html.Append("<table><thead><tr><th>Fixture</th><th>Seed class</th><th>Status</th>"
            + "<th class=\"n\">Raw cells</th><th class=\"n\">Normalised cells</th><th class=\"n\">Pilots ranked</th>"
            + "<th class=\"n\">Differences</th><th class=\"n\">Untriaged</th><th class=\"n\">Stale</th>"
            + "<th class=\"n\">Not compared</th></tr></thead><tbody>");

        foreach (var row in rows)
        {
            var anchor = Anchor(row.Slug, row.Seed);

            html.Append(Invariant, $"<tr><td><a href=\"#{anchor}\">{Enc(row.Slug)}</a></td><td>{Enc(row.Seed)}</td>"
                + $"<td class=\"{row.StatusClass}\"><b>{row.Status}</b></td>");

            if (row.Run is { } run)
            {
                var r = run.Report;
                var notCompared = Math.Max(0, r.OracleCells - r.RawCellsCompared)
                    + Math.Max(0, r.OracleCells - r.NormalisedCellsCompared);

                html.Append(Invariant, $"<td class=\"n\">{r.RawCellsCompared}/{r.OracleCells}</td>"
                    + $"<td class=\"n\">{r.NormalisedCellsCompared}/{r.OracleCells}</td>"
                    + $"<td class=\"n\">{r.RankingPilotsCompared}</td>"
                    + $"<td class=\"n\">{r.ComputedDifferences.Count}</td>"
                    + $"<td class=\"n {Flag(r.UntriagedDifferences.Count)}\">{r.UntriagedDifferences.Count}</td>"
                    + $"<td class=\"n {Flag(r.MissingDifferences.Count)}\">{r.MissingDifferences.Count}</td>"
                    + $"<td class=\"n {Flag(notCompared)}\">{notCompared}</td>");
            }
            else
            {
                html.Append("<td colspan=\"7\">").Append(Enc(row.Error ?? string.Empty)).Append("</td>");
            }

            html.Append("</tr>");
        }

        html.Append("</tbody></table>");
    }

    private static void AppendPair(StringBuilder html, PairRow row)
    {
        html.Append(Invariant, $"<section id=\"{Anchor(row.Slug, row.Seed)}\"><h2>{Enc(row.Slug)} <small>under {Enc(row.Seed)}</small> "
            + $"<span class=\"badge {row.StatusClass}\">{row.Status}</span></h2>");

        if (row.Run is not { } run)
        {
            html.Append("<p class=\"bad\">").Append(Enc(row.Error ?? string.Empty)).Append("</p></section>");

            return;
        }

        var report = run.Report;
        var ledger = run.Ledger;
        var registryMode = CorpusReplayRegistry.ManifestEntries()
            .FirstOrDefault(e => e.Slug == row.Slug)?.Modes
            .FirstOrDefault(m => m.Mode == "parallel-run" && m.Seed == row.Seed);

        html.Append(Invariant, $"<p class=\"meta\">Seed class <b>{Enc(ledger.SeedClass.Name)}</b> {Enc(ledger.SeedClass.Version)} · "
            + $"{ledger.TriagedDifferences.Count} triaged ledger entries · {run.PhaseDrawnWarnings} PhaseDrawn warning(s)"
            + $"{(report.IsMultiTask ? " · multi-task rounds" : string.Empty)}</p>");

        AppendGrains(html, report, registryMode);
        AppendDifferences(html, run);
        AppendStale(html, report);
        AppendProvenanceBreaks(html, report);
        AppendLedger(html, ledger);

        html.Append("</section>");
    }

    private static void AppendGrains(StringBuilder html, ParallelRunReport report, CorpusManifestMode? mode)
    {
        html.Append("<h3>Coverage by grain</h3><table><thead><tr><th>Grain</th><th class=\"n\">Compared</th>"
            + "<th class=\"n\">GS has</th><th class=\"n\">Not compared</th><th class=\"n\">Differences</th>"
            + "<th class=\"n\">Untriaged</th><th>Registry expects</th></tr></thead><tbody>");

        (string Grain, int Compared, int Available)[] grains =
        [
            ("raw", report.RawCellsCompared, report.OracleCells),
            ("normalised", report.NormalisedCellsCompared, report.OracleCells),
            ("ranking", report.RankingPilotsCompared, report.RankingPilotsCompared),
            ("teams", report.TeamStandingsCompared, report.OracleTeamStandings),
        ];

        foreach (var (grain, compared, available) in grains)
        {
            var differences = report.ComputedDifferences.Count(d => d.Grain == grain);
            var untriaged = report.UntriagedDifferences.Count(d => d.Grain == grain);
            var gap = Math.Max(0, available - compared);
            var expectation = mode?.Expect.GetValueOrDefault(grain) ?? "—";

            html.Append(Invariant, $"<tr><td>{grain}</td><td class=\"n\">{compared}</td><td class=\"n\">{available}</td>"
                + $"<td class=\"n {Flag(gap)}\">{gap}</td><td class=\"n\">{differences}</td>"
                + $"<td class=\"n {Flag(untriaged)}\">{untriaged}</td><td>{Enc(expectation)}</td></tr>");
        }

        html.Append("</tbody></table>");
    }

    private static void AppendDifferences(StringBuilder html, ParallelRun run)
    {
        var report = run.Report;

        html.Append(Invariant, $"<h3>Differences ({report.ComputedDifferences.Count})</h3>");

        if (report.ComputedDifferences.Count == 0)
        {
            html.Append("<p class=\"ok\">None — GS and SS agree on every compared cell and placing.</p>");

            return;
        }

        html.Append("<table class=\"diff\"><thead><tr><th>Grain</th><th>Task</th><th>Round</th><th>Group</th><th>Pilot</th>"
            + "<th class=\"n\">SS</th><th class=\"n\">GS</th><th class=\"n\">Delta</th><th>Triage</th><th>Detail</th></tr></thead><tbody>");

        foreach (var m in report.ComputedDifferences
            .OrderBy(m => m.Grain, StringComparer.Ordinal)
            .ThenBy(m => m.TaskNo).ThenBy(m => m.RoundNo).ThenBy(m => m.GroupNo)
            .ThenBy(m => m.ReFlightNo).ThenBy(m => m.PilotNo))
        {
            var entry = run.Ledger.TriagedDifferences.FirstOrDefault(e => e.Covers(m));
            var triage = entry is null
                ? "<span class=\"bad\"><b>UNTRIAGED</b></span>"
                : string.Create(Invariant, $"kind {entry.TriageKind}, {Enc(entry.Disposition ?? "pending")}, {Enc(entry.Citation)}");

            html.Append(Invariant, $"<tr class=\"{(entry is null ? "bad-row" : string.Empty)}\"><td>{Enc(m.Grain)}</td>"
                + $"<td>{Enc(ParallelRunReport.TaskLabel(m.TaskNo, m.ReFlightNo).Trim())}</td>"
                + $"<td>{m.RoundNo}</td><td>{m.GroupNo}</td><td>{m.PilotNo}</td>"
                + $"<td class=\"n\">{Num(m.Ours)}</td><td class=\"n\">{Num(m.Expected)}</td><td class=\"n\">{Enc(m.Delta)}</td>"
                + $"<td>{triage}</td><td>{Enc(m.Detail)}</td></tr>");
        }

        html.Append("</tbody></table>");
    }

    private static void AppendStale(StringBuilder html, ParallelRunReport report)
    {
        if (report.MissingDifferences.Count == 0)
        {
            return;
        }

        html.Append(Invariant, $"<h3 class=\"bad\">Stale ledger cells ({report.MissingDifferences.Count})</h3>");
        html.Append("<p>The ledger declares these differences but the run no longer produces them.</p><ul>");

        foreach (var m in report.MissingDifferences)
        {
            html.Append(Invariant, $"<li>{Enc(m.Grain)} {Enc(ParallelRunReport.TaskLabel(m.Cell.Task, m.Cell.ReFlight))}"
                + $"r{m.Cell.Round}/g{m.Cell.Group} p{m.Cell.PilotNo}: SS {Num(m.Cell.Seed)} vs GS {Num(m.Cell.Gs)} — "
                + $"{Enc(m.EntryDifference)}</li>");
        }

        html.Append("</ul>");
    }

    private static void AppendProvenanceBreaks(StringBuilder html, ParallelRunReport report)
    {
        if (report.ProvenanceBreaks.Count == 0)
        {
            return;
        }

        html.Append(Invariant, $"<h3 class=\"bad\">Provenance breaks ({report.ProvenanceBreaks.Count})</h3><ul>");

        foreach (var line in report.ProvenanceBreaks)
        {
            html.Append("<li>").Append(Enc(line)).Append("</li>");
        }

        html.Append("</ul>");
    }

    private static void AppendLedger(StringBuilder html, ParallelRunLedger ledger)
    {
        if (ledger.TriagedDifferences.Count == 0)
        {
            return;
        }

        html.Append(Invariant, $"<details><summary>Triaged ledger entries ({ledger.TriagedDifferences.Count})</summary>");
        html.Append("<table><thead><tr><th>Kind</th><th>Grain</th><th>Disposition</th><th class=\"n\">Cells</th>"
            + "<th>Difference</th><th>Citation</th></tr></thead><tbody>");

        foreach (var e in ledger.TriagedDifferences.OrderBy(e => e.Grain, StringComparer.Ordinal))
        {
            html.Append(Invariant, $"<tr><td>{e.TriageKind}</td><td>{Enc(e.Grain)}</td><td>{Enc(e.Disposition ?? "pending")}</td>"
                + $"<td class=\"n\">{e.Cells?.Count ?? 0}</td><td>{Enc(e.Difference)}</td><td>{Enc(e.Citation)}</td></tr>");
        }

        html.Append("</tbody></table></details>");
    }

    private static void AppendNotRun(
        StringBuilder html, IReadOnlyList<(string Slug, string Seed, Task<ParallelRun> Run)> runs)
    {
        var ran = runs.Select(r => (r.Slug, r.Seed)).ToHashSet();
        var notRun = CorpusReplayRegistry.ManifestEntries()
            .Where(e => e.Status == "active")
            .SelectMany(e => e.Modes
                .Where(m => m.Mode == "parallel-run" && m.Seed is not null)
                .Select(m => (e.Slug, Seed: m.Seed!)))
            .Where(pair => !ran.Contains(pair))
            .ToList();

        html.Append("<h2>Registered but not run</h2>");

        if (notRun.Count == 0)
        {
            html.Append("<p class=\"ok\">Every active parallel-run pair was replayed.</p>");

            return;
        }

        html.Append("<p class=\"warn\">These pairs are in the corpus registry but were not replayed in this test run, "
            + "so nothing is claimed about them.</p><ul>");

        foreach (var (slug, seed) in notRun)
        {
            html.Append("<li>").Append(Enc(slug)).Append(" under ").Append(Enc(seed)).Append("</li>");
        }

        html.Append("</ul>");
    }

    /// <summary>Every ledger file on disk that no active registry entry declares: such a pair is never
    /// replayed, so the report names it rather than letting it go missing.</summary>
    internal static IReadOnlyList<(string Slug, string Seed)> UnregisteredLedgers()
    {
        var registered = CorpusReplayRegistry.ManifestEntries()
            .SelectMany(e => e.Modes
                .Where(m => m.Mode == "parallel-run" && m.Seed is not null)
                .Select(m => (e.Slug, Seed: m.Seed!)))
            .ToHashSet();
        var corpus = FixtureLoader.ResolveCorpusDirectory();

        return
        [
            .. Directory.GetDirectories(corpus)
                .SelectMany(dir => Directory.Exists(Path.Combine(dir, "parallel-run"))
                    ? Directory.GetFiles(Path.Combine(dir, "parallel-run"), "*.json")
                        .Select(file => (Slug: Path.GetFileName(dir), Seed: Path.GetFileNameWithoutExtension(file)))
                    : [])
                .Where(pair => !registered.Contains(pair))
                .Order(),
        ];
    }

    private static void AppendUnregistered(StringBuilder html)
    {
        var unregistered = UnregisteredLedgers();

        if (unregistered.Count == 0)
        {
            return;
        }

        html.Append("<h2 class=\"bad\">Ledgers the registry does not run</h2>");
        html.Append("<p>These parallel-run ledgers exist in the corpus but no active registry entry declares them, "
            + "so they are never replayed or compared.</p><ul>");

        foreach (var (slug, seed) in unregistered)
        {
            html.Append("<li>").Append(Enc(slug)).Append(" under ").Append(Enc(seed)).Append("</li>");
        }

        html.Append("</ul>");
    }

    private static string Enc(string value) => WebUtility.HtmlEncode(value);

    private static string Num(decimal? value) => value is { } v ? v.ToString(Invariant) : "(none)";

    private static string Flag(int count) => count > 0 ? "bad" : string.Empty;

    private static string Anchor(string slug, string seed) => $"pair-{slug}-{seed}";

    private const string Css =
        ":root{--bg:#fff;--fg:#1d2330;--mut:#5b6475;--line:#d9dde5;--ok:#1a7f37;--warn:#9a6700;--bad:#cf222e;--badbg:#ffebe9;--card:#f6f8fa}"
        + "@media(prefers-color-scheme:dark){:root{--bg:#0f141b;--fg:#e6e9ef;--mut:#9aa4b5;--line:#2c3441;--ok:#56d364;--warn:#e3b341;--bad:#ff7b72;--badbg:#3b1f22;--card:#161c26}}"
        + "body{background:var(--bg);color:var(--fg);font:14px/1.45 system-ui,sans-serif;margin:0 auto;padding:16px;max-width:1200px}"
        + "h1{font-size:22px}h2{font-size:18px;margin-top:32px;border-bottom:1px solid var(--line);padding-bottom:4px}h2 small{color:var(--mut);font-weight:400}"
        + "h3{font-size:15px;margin:20px 0 6px}.meta{color:var(--mut)}"
        + "table{border-collapse:collapse;width:100%;margin:8px 0;font-size:13px}th,td{border:1px solid var(--line);padding:4px 8px;text-align:left;vertical-align:top}"
        + "th{background:var(--card)}.n{text-align:right;font-variant-numeric:tabular-nums}"
        + ".ok{color:var(--ok)}.warn{color:var(--warn)}.bad{color:var(--bad)}.bad-row{background:var(--badbg)}"
        + ".badge{font-size:12px;border:1px solid currentColor;border-radius:10px;padding:1px 8px;vertical-align:middle}"
        + "details{margin:12px 0}summary{cursor:pointer}code{background:var(--card);padding:0 4px;border-radius:3px}"
        + "a{color:inherit}@media(max-width:700px){table{display:block;overflow-x:auto}}";
}
