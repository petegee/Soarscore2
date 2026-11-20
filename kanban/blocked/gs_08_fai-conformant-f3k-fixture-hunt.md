# Story — Source an FAI-conformant F3K fixture (seed-definition parallel-run witness)

**Started:** 2026-10-03 · **Refined:** 2026-10-01
**Sequence:** GS 08/13 · Milestone 3: targeted seed witnesses
**Dependencies:** Semantic investigation/acquisition can start independently.
Replay uses GS 02 complete-result and GS 03 exact-difference contracts, plus
GS 04 registry/coverage tooling when available.
**Renamed from:** `fai-conformant-f3k-fixture-hunt.md` (originally raised 2026-08-29).

**Parked:** 2026-10-26 (owner). **Blocked on:** external evidence — no suitable
source was acquirable in-session (see the hunt/acquisition state below). **Unblocks
when:** the evidence named there is acquired; then move back to `in-progress/`.

## Current delivery contract

The original discovery and acquisition proposal below are retained as context.
Their ten-fixture count, absence of any seed runs and unbuilt NDC seed are
historical observations, not current prerequisites. Re-check current seed and
fixture data before acting on any catalogue/working-window claim.

1. Establish whether GS can encode the chosen current FAI or NZ NDC task
   semantics, using its source/manual/configuration evidence. Renaming historical
   letters is insufficient: verify flight selection, targets, precision, working
   windows, discard policy and recorded metric observability.
2. Choose and justify one target seed. Consult `docs/rules/f3k.md` (F3K.10–11)
   or the applicable NZ NDC source via `fai-rules`, keeping the rulebooks separate.
3. Acquire one real competition with enough independent configuration, raw input
   and result evidence to exercise that seed. Follow existing acquisition and
   redaction conventions. If GS cannot supply it, propose the alternative source
   before changing this story's real-data deliverable; synthetic evidence must
   remain explicitly synthetic and is not completion of the real-event witness.
4. Curate provenance and expected results, declare snapshot/field availability,
   then run the actual shipped seed through public commands and queries.
5. Compare all available grains with exact expectations. Classify representation,
   evidence and rule/configuration differences before declaring a seed defect;
   the older blanket 'any ledger entry is a bug' expectation is superseded.

## Acceptance criteria

- [ ] Task compatibility is evidenced beyond code-name resemblance.
- [ ] A real competition, selected seed and source snapshot are unambiguously linked.
- [ ] Raw/normalised cells and all available total/discard/place/population fields
  are compared; unavailable evidence is visible.
- [ ] The seed remains rulebook-authored; no fixture-specific arithmetic is added
  to production code and no source inputs are tuned to the expected result.
- [ ] Differences, if any, satisfy GS 03's exact contract and evidence requirements.
- [ ] Fixture validation and strict GliderScore scenarios pass on both stores;
  corpus/seed coverage records the new witness.

## Requirements and verification

Supports NFR-1/2's shipped class-data promise, NFR-4's snapshot/absence semantics
and `docs/users.md`'s raw-metric capture and trustworthy results. No domain concept
or rulebook change is authorised. Use a real-data acceptance witness and existing
comparator negative checks; add focused arithmetic properties only where discovery
exposes an untested rule boundary, stating the invariant in the refined plan.

## Hunt state (2026-10-03 — no suitable source acquirable in-session; pair left unrunnable)

**Chosen target seed: `tools/Soarscore.SeedData/json/85b-nz-f3k-ndc.json`** (NZ F3K
NDC, built per `kanban/completed/nz-f3k-ndc-seed-class.md`). Justification:

- Narrow, fully-determined match surface: catalogue B/D/G/H + raw-sum total +
  0.1 s truncated timing, verified verbatim this session against the NZMAA
  source text (`fai-rule.sh show NZ.2.2` = frame: teams N/A per (a), B/D/G/H +
  raw-sum total per (b); `show NZ.2.3` = task bodies B/D/G/H per (b)–(e) with
  worked examples 140 s and 569 s, timing 0.1 s truncated per (a)). Task
  compatibility is therefore statable as rule citations, not code-name
  resemblance. (Numbering note: the NDC seed story cites these as `NZ.0.2` /
  `NZ.0.2.1`; the current source-docs extraction numbers them `NZ.2.2` /
  `NZ.2.3` with identical content — citation mapping only, no rule change.)
- No normalisation and no drop-worst in the frame, so the replay needs only raw
  flight times plus event totals — exactly what a filled NDC scoresheet holds
  (sheet formula reference per `ndc-sheet-findings.md` F3K §: B 2×MIN(240),
  D 2×MIN(300), G 5×MIN(120), H MIN(60)+MIN(120)+MIN(180)+MIN(240), total
  B+D+G+H raw, ceiling 2280). No group-draw evidence is load-bearing.
- Real completed events identified with pilot names and event totals (see route
  A below). The FAI alternative is rejected for now (see findings 2–3).

**Findings (all evidence in-tree or public-web; `gliderscore.com` untouched —
webmine permission gate still unticked, `webmine/README.md:15`):**

1. **NZ-master sweep (offline, `gliderscore/NZContests.mdb` → `F3KTaskByRound`):
   all 33 F3K comps use GS variant codes — none conformant.** Every schedule
   contains sub-numbered variants (`A(2)`, `B(1)`/`B(2)`, `C(1)`, `D(1)`,
   `E(1)`), `X`, or `M`. Nearest misses for the NDC catalogue: comp 116 (8×
   `C(1)` only) and comps 141/150/162/170 (6 rounds but `A(2)`-led). For
   `10-f3k` the variants refuse at G1 (`prescribeDraw.taskNotInCatalogue`);
   for `85b` every schedule names tasks outside B/D/G/H. Corpus mapping rows
   (`parallel-run-mapping.md:105-107`) already record the three curated ones
   as refused; the other 30 fail the same gate by inspection of the table.
2. **GS cannot express FAI F3K arithmetic (source evidence, not resemblance).**
   `kanban/completed/resolve-gliderscore-scoring-arithmetic.md` (F3K §,
   `CalcRawScoreF3K`, `Scoring_MOD.vb:1467–1887`): seven mmss slots summed per
   GS's own per-code Select Case — `D` is a 30 s +15 s ladder, `H` sorts and
   clamps 240/180/120/60, no working-time windows, violations `MsgBox` to
   zero, timing decimals display-only (full-Double math, no 0.1 s truncate),
   drop config not stored in this source (index.md "Still open": D6 proper
   unwitnessable from this source). Plain letters exist in the GS catalogue but carry GS
   semantics — the 2026-08-29 by-code diff stands: only K coincides. A
   plain-letter GS comp would therefore be a *witness* pair, never a
   near-twin — and no such comp exists in either in-tree source anyway.
3. **FAI-true route identified but blocked: 2025 F3K World Championship,
   Tarp/GER.** `f3k2025.fun` records running/detailed flight scores on
   `gliderscore.com` Online Scores ("WCh Tarp Seniors" + Juniors) with signed
   overall-results PDFs beside them. Reaching it needs (a) the webmine
   courtesy-email permission, then (b) catalogue-mine the CompIDs, fetch +
   triage task schedules, and (c) ideally a full `.mdb` export from the
   organisers (`mail@f3k2025.fun`). Secondary route, pending (a).
4. **NDC published results are event totals only — insufficient alone.**
   `mfnz.org/members-pilots/ndc` publishes yearly workbooks; 2025 final
   (`NDC_Final_Results2025.xlsx`, Soaring sheet) lists four real completed F3K
   NDC events — Jan-25-401 (Knox 1592.8, McMillan 1556.9), Mar-25-409
   (McMillan 1510.9, Knox 1357, Ashwell 1243), Jun-25-420 (7 pilots, Hawkes
   Bay: Botherway 1961.8 … Knox 1093.8), Nov-25-437 (Knox 1490, McMillan
   1268) — but at event-total granularity only. A replay needs the underlying
   per-flight times (filled `Soaring_NDC_Scoresheet_v3.xlsm` workbooks or the
   submission records behind the Google-Form intake).

**Acquisition route A (primary — NDC filled scoresheet, human outreach):**
ask the MFNZ Recording Officer (Allan Knox, named on the NDC page — also an
F3K NDC pilot in the results above) and/or Hawkes Bay club contacts for the
filled F3K scoresheet behind one listed event. Best target: **Jun-25-420**
(7 pilots incl. Botherway/Warner/Moloney/Hiscock/Campbell/McMillan/Knox) —
the only listed event clearing the seed's `MinPerGroup = 5` draw shape in a
single group, so no binding contortion. Bindings to declare from the sheet at
acquisition time: `workingTime.B`/`maxFlight.B` variant (sheet hardwires
10-min/240 s; `NZ.2.3(b)` allows the 420/180 large-field reduction) and the
H rank-by-hand-check vs `RankByMetric` automation (`ndc-sheet-findings.md`
process difference 1). Redaction follows the server-DB precedent
(`f5k-fixture-from-server-db.md` WI-1 tooling, PII redaction on).

**Acquisition route B (secondary — WCh Tarp via permission-gated webmine):**
as finding 3. Yields a `10-f3k` witness at best (GS-computed cells vs FAI
seed cells will differ by construction — finding 2), so it serves the FAI
seed, not the chosen NDC one.

**Mapping status (honest):** no registry pair added; `parallel-run-mapping.md`
Seed coverage for `85b-nz-f3k-ndc.json` stays `uncovered (refused rows only)`
and `10-f3k.json` stays `uncovered (refused rows only)` — the refused rows
name curated fixtures, and this hunt adds triaged-but-unacquired real-world
candidates, not pairs. No synthetic fixture authored: per the current
contract, synthetic stays synthetic and is not completion. No production,
seed, or rulebook file touched.

## Hunt state addendum (2026-10-03 — public-artifact triage; no outreach sent, nothing committed)

Artifacts downloaded to `/tmp/opencode/gs08/` (kept out of the repo).
`gliderscore.com` untouched — webmine permission gate still unticked
(`webmine/README.md:15`). Public organizer/MFNZ pages only.

**Granularity verdicts (replay needs per-flight times for `85b` /
per-round + per-flight for `10-f3k` — none of these suffice):**

| Artifact | Content | Verdict |
|---|---|---|
| `WCh-Seniors.pdf` (3 pp, ~75 pilots, signed: Contest Director Ulrich Freitag; Jury Papadopoulos/Fricke/Wakkerman) | Columns Rank/ctry/Name/FAI-ID/FO Score/Score — event totals (+ fly-off) only; zero Round/Task/Flight mentions | Totals only — NOT replay-sufficient for `10-f3k` |
| `WCh-Juniors.pdf` (1 p, 30 pilots, same signatories) | Same columns, same grain | Totals only — NOT replay-sufficient |
| `WCh-Team-Seniors.pdf` (2 pp) | Team totals + member event totals | Totals only — NOT replay-sufficient |
| `WCh-Team-Junior.pdf` (1 p) | Team totals + member event totals | Totals only — NOT replay-sufficient |
| `NDC_Final_Results2025.xlsx` (Soaring sheet, place/name/club/event/place/name/club/score) | Confirms the four 2025 F3K events at event-total grain | Totals only — NOT replay-sufficient alone; still needs the filled `.xlsm` behind one event |
| `NDC_Results_to_15-Sept2026Rev1.xlsx` (Sheet1: place/name/club/event/score; Sheet2/3 empty) | 2026 F3K rows at event-total grain (see candidate table) | Totals only — NOT replay-sufficient alone |

**Route-A candidate table (event totals as published; filled
`Soaring_NDC_Scoresheet_v3.xlsm` still required for every row):**

| Event | Pilots (totals) | Standing |
|---|---|---|
| Jun-25-420 | 7: Botherway 1961.8, Moloney 1850.2, Hiscock 1835.7, Warner 1737, Campbell 1503.4, McMillan 1157.3, Knox 1093.8 | PRIMARY — only event clearing seed `MinPerGroup = 5` |
| Mar-25-409 | 3: McMillan 1510.9, Knox 1357, Ashwell 1243 | Fallback |
| Jan-25-401 | 2: Knox 1592.8, McMillan 1556.9 | Fallback |
| Nov-25-437 | 2: Knox 1490, McMillan 1268 | Fallback |
| Jun-420 (2026 book) | 2: Knox 1370.8, McMillan 1351 | NEW fallback (below group minimum) |
| Mar-409 (2026 book) | 3: McMillan 1403.9, Knox 1265, Ashwell 1119 | NEW fallback (below group minimum) |
| Jan-401 (2026 book) | 1: Knox 1091 | NEW — single pilot, last resort only |

No 2026 event displaces Jun-25-420 as primary: all are smaller.

**Draft outreach (send-ready, NOT sent — each < 200 words; full texts in
`/tmp/opencode/gs08/draft_A_mfnz.txt`, `draft_B1_webmine.txt`,
`draft_B2_tarp.txt`):**

- (A) To MFNZ `admin@mfnz.org` / NDC contact form, attn Recording Officer
  Allan Knox: asks for the filled `Soaring_NDC_Scoresheet_v3.xlsm`
  workbook behind Jun-25-420 (names its 7 pilots/totals) plus any 2026 F3K
  sheets behind Jan-401 / Mar-409 / Jun-420; states SoarScore open-source
  scoring research, offers redaction, research-only use.
- (B1) Courtesy email to `gerry.carter(at)gliderscore.com` per the webmine
  safety contract: asks blessing for occasional read-only public-comp
  downloads (one comp/invocation, ≥2 s spacing, audit log,
  `DeleteDownloadFile` cleanup); first intended use is catalogue-mining
  the CompIDs for "[WCh Tarp Seniors — exact catalogue name TBC]" and
  "[WCh Tarp Juniors — exact catalogue name TBC]" — placeholders where
  unknown.
- (B2) To `mail@f3k2025.fun`: requests full `.mdb` export for "WCh Tarp
  Seniors" (CompID `[___]`) and "WCh Tarp Juniors" (CompID `[___]`);
  explains the signed PDFs carry event totals only; research-only,
  redaction offered, credit promised.

Next actions (all need a human): send A; on reply bind
`workingTime.B`/`maxFlight.B` variant + H rank check from the sheet, then
acquire. Send B1 first, and only after blessing: catalogue-mine CompIDs,
fetch + triage, then send B2 with exact CompIDs filled in.

## Original discovery and acquisition proposal (2026-08-29)

**Original discovery:** 2026-08-29 (seed-vs-corpus conformance
analysis: swapping seed `10-f3k.json` in for a fixture-authored definition
fails at `/prescribe-draw` with `prescribeDraw.taskNotInCatalogue` on
`A(2)`, and the by-code definition diff shows zero arithmetically identical
tasks except K)

## What

Get a real completed F3K competition into the golden corpus whose scoring
configuration actually matches a rulebook the seed encodes — the FAI F3K
catalogue (A–N per `F3K.11`, working-time windows, drop-worst from round 6)
or the NZ NDC format (B/D/G/H raw sum, `NZ.0.2.1`) — so the replay harness
can run it under the **seed definition** (`tools/Soarscore.SeedData/json/10-f3k.json`,
or the NDC class from `kanban/completed/nz-f3k-ndc-seed-class.md`) and compare
against GS at the usual three grains.

This is the missing witness for the theory the corpus otherwise proves only
half of: *engine equivalence* is cell-exact for all ten fixtures, but always
under per-fixture authored definitions (harness story D2); *seed-definition
portability* — "run Soarscore's seed data in parallel against GS and get
the same results" — has never been exercised against a single real export.

## Why it matters

Every corpus F3K fixture (f3k-sample-comp, f3k-june-2020,
f3k-southern-fling) uses GliderScore's own task catalogue — codes like
`A(2)`, `B(1)`, `C(1)`, `X`, "Ladder (Not FAI)" — with slot-sum arithmetic,
no working-time windows and no drops. None of that is expressible by the
seed F3K definition, and the rulebooks say it shouldn't be: NZMAA S5 §3.8.1
nominates FAI §5.7 for F3K outright. The divergence between seed and
fixtures is *club GS configuration*, not the rulebook — but the corpus
currently proves nothing about what happens when a comp **is** configured
to the rulebook. That cell of the matrix is empty.

## Before starting

- **What counts as conformant:** schedule drawn from the FAI A–N catalogue
  with FAI arithmetic; working-time windows configured; drop-worst per FAI
  (fires from 6 rounds). An NDC fixture instead needs the seed class from
  `nz-f3k-ndc-seed-class.md` first — dependency, not blocker for an FAI one.
- **First question to answer — can GliderScore express FAI F3K at all?** GS's
  F3K task table looks like a historical catalogue with per-comp slot
  semantics (`D` = "Ladder (Not FAI)", seven slots; sub-numbered variants).
  Verify whether GS can configure FAI letters with FAI arithmetic and
  working windows, from the GS UI/manual/source before hunting exports —
  if it cannot, the hunt moves to another scoring system's export, or the
  corpus gains a synthetic-but-rulebook-faithful fixture whose
  `provenance.json` says so loudly (see NZ fixtures' deviation blocks for
  the disclosure style).
- **Expectation to state up front:** on a conformant fixture the seed
  definition should replay cell-exact with an *empty* divergence ledger —
  any ledger entry is a seed-definition bug to fix in `SeedF3K.cs`, not an
  accepted difference.
- **Diff tooling:** the session's by-code definition diff (seed vs
  `class-definition.json`, matched on task codes not array position) is a
  candidate committed helper — optional scope, propose before building.
- **Corpus discipline:** new fixture follows the existing entry protocol —
  `index.md` bullet, `provenance.json`, validation sweep, harness scenario;
  existing green replays stay untouched.
- **Cross-reference (house rule 2):** `docs/users.md` (club-level tool,
  NZ usage) and the harness story's skip-list rules for anything this
  contradicts.
