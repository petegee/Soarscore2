# Story — Strengthen reconstructed GliderScore result oracles

**Raised:** 2026-10-01 · **Started:** 2026-10-04
**Sequence:** GS 06/13 · Milestone 2: independent result evidence
**Dependencies:** Acquisition can start immediately; consume the richer oracle
contract from `gs_02_complete-result-oracles.md` when incorporating reports.

**Parked:** 2026-10-26 (owner). **Blocked on:** external evidence — no suitable
source was acquirable in-session (see the hunt/acquisition state below). **Unblocks
when:** the evidence named there is acquired; then move back to `in-progress/`.

## What

Seek independently observed GS result reports for the seven fixtures whose final
ladders are reconstructed, and promote each oracle only after a verified match
to the corresponding source snapshot.

## Why it matters

Independent reconstruction checks consistency with our interpretation of GS.
An actual GS report provides stronger evidence of its report-time behaviour,
particularly drops, penalties, make-up aggregation and ties.

## Acquisition checklist

- [ ] `jerilderie-2010` — first priority: two drops, penalty and make-up flight.
- [ ] `f5j-hawkes-bay-trials` — destination-round aggregation.
- [ ] `f3k-june-2020` — catalogue scoring and cancelled/re-drawn rows.
- [ ] `f3k-southern-fling` — retirement and historical row population.
- [ ] `f5j-christchurch-2019` — partial scored window with later placeholders.
- [ ] `f5j-nz-south-island` — extreme-height and zeroed-cell aggregation.
- [ ] `ales-sample-comp` — sample totals and shared zero-score placings.

Each item may be delivered independently. Record requested report, acquisition
route, source/version/window evidence and disposition in the fixture provenance
or this story while open; move blocked acquisition work to the appropriate lane.

## Before starting

- Read each fixture's provenance/ladder notes and GS 02's evidence availability
  contract. Confirm this list against current oracle provenance.
- Prefer supplied reports or a faithfully reproduced report from the corresponding
  GS source snapshot/version. A rescore by a different release/configuration is
  not automatically the same oracle; record and investigate the difference.
- Observe existing source/redaction and live-acquisition permission requirements
  in `tests/GliderscoreFixtures/{extract,webmine}/README.md`.
- Requirements: trustworthy results (`docs/users.md`), deterministic scoring
  (NFR-1/2). Historical reports do not overrule official seed rules; use `fai-rules`
  if interpreting a rules difference. No production or rulebook change is implied.

## Per-report delivery

1. Obtain the report with competition identity, included rounds, configuration and
   product-version evidence where available. Preserve the original artifact/hash
   according to the corpus's existing data handling conventions.
2. Transcribe totals, places, penalties and discard information actually displayed.
   Verify pilot/team mapping and do a second independent transcription/check.
3. Compare the report to the existing reconstruction and current replay; triage
   every disagreement before changing expectations or provenance labels.
4. Populate the GS 02 oracle fields and record unavailable fields honestly.
5. Validate the fixture, run affected comparisons on both stores and regenerate
   coverage summaries via GS 04 when available.

## Acceptance criteria

- [x] Every target has an explicit acquisition outcome and evidence location.
  (2026-10-04 table below; NZ five transferred to `kanban/blocked/gs_06b_result-report-followup-acquisition.md`.)
- [ ] Every acquired report is tied to the source snapshot and scored window.
- [ ] Every promoted oracle is independently transcription-checked and reconciled.
- [x] Unobtainable reports retain reconstructed provenance and a visible evidence
  gap; a Python ladder's output is never relabelled as a GS report.
  (2026-10-04: all seven `source` fields verified still `reconstructed-ladder`.)
- [ ] Remaining acquisition dependencies are explicit blocked/follow-up work, so
  completing an engineering tranche never implies all seven reports were obtained.

## Completion

Close only when every target is either delivered or explicitly transferred to
tracked follow-up acquisition work with its reason. This story does not block
GS 01–05 or the seed witnesses.

## Acquisition pass 2026-10-04 (in-session, no fixture changes)

Route attempted per target, in order: (a) fixture provenance/ladder notes for
existing transcript evidence, (b) in-tree artifact sweep for report-like files,
(c) public organizer/MFNZ pages via web search/fetch. gliderscore.com was NOT
touched (webmine courtesy-email gate unticked). No Python ladder output was
relabelled: every oracle below retains its `reconstructed-ladder` source.

| target | identity evidence | route / disposition |
|---|---|---|
| `jerilderie-2010` | CompNo 4 "Jerilderie 2010", DurGeneral, CompDate 2010-06-12; all 63 pilots ZZ-prefixed shipped test names (provenance PII re-check) | UNOBTAINABLE IN PRINCIPLE — the scored data set is GliderScore's shipped sample DB, not the real 2010 event. A real-world "Jerilderie 2010" report would describe different pilots and must never be conflated with this oracle. No follow-up; reconstructed provenance retained with visible gap. |
| `ales-sample-comp` | CompNo 17 "ALES sample comp", DurALES, CompDate 2020-01-01; shipped ZZ test set (provenance); `CustomReportsData` extract table empty (0 rows) | UNOBTAINABLE IN PRINCIPLE — synthetic shipped sample, no event, no report exists. No follow-up; reconstructed provenance retained with visible gap. |
| `f5j-hawkes-bay-trials` | CompNo 135 "F5J Hawkes Bay and Team Trials", F5J, CompDate null, 18 pilots, R1–R10 scored of 16 drawn | BLOCKED → transferred to `kanban/blocked/gs_06b_result-report-followup-acquisition.md`. One public lead found but unusable in-session: a public Facebook post ("F5J Hawkes Bay and Team Trials", 16 pilots, top-4 totals only, "full results are on Glider score online") — wrong pilot count (16 vs 18, likely a different running), totals-only (no rounds/config/version evidence), and the full report sits behind the gated gliderscore.com. Triaged, not conflated. |
| `f3k-june-2020` | CompNo 54 "2020 June F3K", Levin NZ, CompID `4364bbfcbe3`, CompDate null | BLOCKED → transferred to `kanban/blocked/gs_06b_result-report-followup-acquisition.md`. No public GS report found (web search: Levin F3K June 2020 — only unrelated 2025 NI-series posts). CompID is a public-catalogue key for post-gate webmine fetch. |
| `f3k-southern-fling` | CompNo 17 "Southern Fling", F3K, CompDate null | BLOCKED → transferred to `kanban/blocked/gs_06b_result-report-followup-acquisition.md`. No public GS report found (only an MFNZ note that "this year's Southern Fling has been cancelled", Sept 2023 — different year, narrative only). |
| `f5j-christchurch-2019` | CompNo 45 "2019 F5J Christchurch", Lincoln, CompDate '' | BLOCKED → transferred to `kanban/blocked/gs_06b_result-report-followup-acquisition.md`. No public GS report found (Christchurch/SI searches return full-scale gliding or unrelated years). MFNZ Soaring pages carry narrative summaries with top-3 names only (verified on 2021/2022 archive), never per-round GS report tables. |
| `f5j-nz-south-island` | CompNo 121 "NZ South Island F5J", Lincoln NZ, CompDate null | BLOCKED → transferred to `kanban/blocked/gs_06b_result-report-followup-acquisition.md`. No public GS report found (only an NZRCSG entries-so-far thread for a different SI F5J running). Same MFNZ narrative-only pattern as above. |

Second independent transcription check: not applicable — zero reports acquired,
so there was nothing to transcribe and no disagreement to triage. GS 02 oracle
fields (`preDropTotals`/`penalties`/`discards`/`scoredWindow`/`lifecycle`/
`fieldAvailability`) are untouched on all seven fixtures; `expected-result.json`
`source` remains `reconstructed-ladder` everywhere (verified via registry +
per-file read, 2026-10-04).

Verification 2026-10-04: `validate.py --index` whole-corpus gate green,
`validate.py --self-test` green, `corpus.py regen --check` green (no drift —
no fixture changed). No comparison runs were affected (zero oracle changes);
strict both-store comparisons from GS 02 stand unmodified.

Acceptance state: boxes 1 (`explicit acquisition outcome and evidence location`
— this table) and 4 (`unobtainable reports retain reconstructed provenance and
a visible evidence gap`) hold. Boxes 2, 3, 5 remain open pending the blocked
follow-up. Story stays In-Progress.
