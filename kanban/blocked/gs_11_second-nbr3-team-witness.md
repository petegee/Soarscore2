# Story — Curate the second Nbr=3 team-standings witness

**Started:** 2026-10-04 · **Raised:** 2026-09-07

**Parked:** 2026-10-26 (owner). **Blocked on:** external evidence — no suitable
source was acquirable in-session (see the hunt/acquisition state below). **Unblocks
when:** the evidence named there is acquired; then move back to `in-progress/`.

**Sequence:** GS 11/13 · Milestone 3: targeted team witnesses
**Refined:** 2026-10-01 · **Renamed from:** `second-nbr3-team-witness.md`.
**Dependencies:** Acquisition can start independently. Incorporation uses GS 02
complete results and GS 03 exact difference contracts; use GS 04 coverage tooling
when available. GS 10 is required only if adding a seed parallel-run team grain.

## Delivery and acceptance (2026-10-01 refinement)

1. Re-check the existing hunt and acquisition state before requesting a source.
   Obtain an actual competition export/configuration plus an independent team
   result report; a catalogue listing alone does not establish overlap.
2. Curate the competition and individual result snapshot, then transcribe the
   GS team ladder with identity, total, place and counted contributors.
3. Replay through the public API, assert the complete team population and all
   available fields, and record provenance/coverage in the corpus.

- [ ] A second distinct active competition satisfies the full overlap condition.
- [ ] Team expectations are externally evidenced and independently checked, not
  computed from SoarScore's own individual totals as the sole oracle.
- [ ] Totals, places/ties and contributor sets match exactly, or any supported
  difference is individually triaged under the applicable strict contract.
- [ ] Fixture validation and strict replay pass on SQLite and PostgreSQL.
- [ ] Lack of a suitable source remains explicit acquisition work; an inaccessible
  F3B fixture is not counted as an active second witness.

**Requirements:** `docs/users.md` trustworthy results; NFR teams-MVP amendment,
NFR-1/2 class-data law and the T1 deferral in `kanban/deferred-decisions.md`.
The team's GS configuration is the parity authority. Verify any rulebook claims
via `fai-rules`; no alternative classification policy is introduced here.

**Verification:** Add the real-data acceptance scenario and reuse the exact
team-field/population negative checks. Invariant: each counted member is eligible
and the externally declared contributor set/total/place is reproduced. Preserve
the original hunting context below and reconcile coverage on completion.

## What

When a second team-bearing export arrives (organiser `.mdb` export, or a
richer webmine zip), curate it as an active fixture meeting the ladder
grain's full overlap condition: `UseTeams=true`, `NbrForTeamScore=3`,
populated `CompPilots.Team`. Curation is the
`grow-corpus-team-parity-fixtures.md` WI-2C pipeline exactly, including its
`expected-teams.json` requirement (per that story's WI-1C spec — now also
enforced at curation time by `extract/validate.py` rule 5's team arm, Move 3).

## Why it matters

The team-parity claim rests on ONE Nbr=3 witness (f3j-international,
transcript-verified 8/8). f3b-international already satisfies all three
overlap conditions but sits behind its multi-task-round skip, making it the
latent second witness if multi-task rounds ever land.

## Before starting

- The webmine permission gate is still unticked (2026-09-03) — see the hunt
  log in `kanban/completed/grow-corpus-team-parity-fixtures.md` (WI-2A) for
  the drafted permission email and the constraint that `NbrForTeamScore` is
  visible only at export/triage, never in the catalogue or the download CSV.
- Curation follows `kanban/completed/grow-gliderscore-fixture-corpus.md`
  WI-3/4/8 plus the WI-2C checklist in
  `kanban/completed/grow-corpus-team-parity-fixtures.md` (PII sweep
  mandatory; `class-definition.json` re-derived from this comp's own
  `competition.json`; the GS Team Results transcript ask applies to any new
  Nbr=3 comp).
- `extract/validate.py` (rule 5 team arm) must PASS on the curated
  directory before the feature scenario is written.

## Hunt state (2026-10-04 — no acquirable second witness; acquisition pending)

**Gate state: UNTICKED — no live calls made.** `tests/GliderscoreFixtures/webmine/README.md`
§Permission state still reads "**No live use yet**". `gliderscore.com` untouched
throughout. GS 08 hunt work parked in `kanban/blocked/gs_08/` (untracked) was
not touched; GS 06 follow-up in `kanban/blocked/` used as read-only reference only.

**Constraint re-verified from code (not assumed): `NbrForTeamScore` is visible
only at export/triage, never in catalogue/download CSV.** The download wire format
is exactly 22 pipe-delimited columns (`webmine/csvparse.py` `COLUMNS`: comp/round/
group/reflight/pilot ids, data1–7, landing flag, penalty, pilot name, model id,
flight1–4, motor-restart flag) — no `Team`, no `NbrForTeamScore`, no
`OmitFromTeamScore`. Catalogue mining (`mine_catalogue.py`) yields CompID+name
only, so any live shortlist would be by class/name with the Nbr=3 filter applying
at export triage. Gate unticked, so no live mine ran either way.

**In-tree sweep (offline, fresh 2026-10-04 evidence via `extract.py` tolerant
path + `access_parser`, scripts in `/tmp/opencode/gs11-sweep*.py`, kept out of
the repo):**

- `gliderscore-example-comps.mdb` (via committed `sources/...-extract/`):
  full overlap (`UseTeams=true`, `NbrForTeamScore=3`, populated `CompPilots.Team`)
  = CompNo 1 F3J International (30/30 in 8 teams — the curated active witness)
  and CompNo 3 F3B International (23/23 in 6 teams — latent only, behind the
  multi-task-round skip). No change from WI-2E.
- `gliderscore/NZContests.mdb` full sweep — 168 `Comps` rows, 2216 `CompPilots`
  rows: full overlap = CompNo 1, CompNo 3 (same sample data resident in the
  master), plus one NEW overlap-shaped row, **CompNo 14** (`UseTeams=true`,
  `Nbr=3`, 23 pilots in 6 teams). Triaged, NOT a witness:
  - Same exact pilot/team roster as CompNo 3 (identical 23 `(PilotNo, Team)`
    pairs — same event data, so not a *distinct* competition).
  - Only rounds 1–4 drawn, all single `TaskNo=3`, and **zero scored cells**
    (every `NormalisedScore` 0) — an unscored draw-only snapshot; no team ladder
    exists to verify.
  - Same F3B multi-task `Dur` config as CompNo 3, so it would hit the same
    `unsupportedRoundComposition` skip even if scored.
  - Not curated (nothing to curate); recorded here only.
- All other 165 master comps: `UseTeams=false`, `NbrForTeamScore≠3`, or zero
  populated teams. `OmitFromTeamScore=true` rows: **0** of 2216 (still
  unwitnessed; GS 12 stub owns that arm). The NZ-range comps (15+) are all
  `Team=0` — the WI-2E "NZ dead end" holds for NZ data; the populated-team rows
  are the shipped-sample comps (1–14 range) resident in the master.
- `sources/ales-sample-comp.mdb` (via committed extract): `UseTeams=false`
  with populated teams — inert by the knob, not overlap. No other `.mdb` in
  `sources/`.
- Server-db slices: only `f5k-ni-round-2` (`UseTeams=false`) exists in-tree; no
  further server-db comp slices to sweep.
- Already-downloaded webmine triage JSONs: zero (`webmine/` holds no
  `*.json`/`*.csv`/`*.zip`/audit logs — verified, not assumed).

**Public organizer pages (web search 2026-10-04):** surfaced only report
PDFs/printouts (event flight scores, team/event totals — e.g. F3L Herentals
flight-scores PDF, WCh Tarp signed totals already triaged under GS 08) and the
GS product/catalogue pages themselves. No public `.mdb` export with team data;
a catalogue listing or totals PDF alone does not establish overlap, and none was
counted.

**Verdict:** no second distinct active competition satisfying the full overlap
condition is acquirable in-session. f3b-international stays the latent second
witness (multi-task-round skip). CompNo 14 is same-event, unscored, same-skip —
recorded, not counted, not curated. Curation pipeline (WI-2C) ran zero times;
no fixture, oracle, scenario, validator, or docs change made.

**Follow-up transferred to `kanban/blocked/gs_11b_second-nbr3-followup-acquisition.md`:**
post-gate catalogue mine for FAI-style team events → zip-entry team-field test →
organiser `.mdb` export requests (exact CompID+name pairs), plus organiser-direct
route. This story stays In-Progress with the hunt on record; incorporation
(GS 02/03 contracts, GS 04 tooling, `expected-teams.json` + rule-5 PASS +
real-data scenario) starts when an export lands.
