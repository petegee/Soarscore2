# Story — OmitFromTeamScore=true witness fixture

**Started:** 2026-10-04 · **Raised:** 2026-09-03

**Parked:** 2026-10-26 (owner). **Blocked on:** external evidence — no suitable
source was acquirable in-session (see the hunt/acquisition state below). **Unblocks
when:** the evidence named there is acquired; then move back to `in-progress/`.

**Sequence:** GS 12/13 · Milestone 3: targeted team witnesses
**Refined:** 2026-10-01 · **Renamed from:** `omit-from-teamscore-witness.md`.
**Dependencies:** Acquisition can start independently, and one suitable source
may also satisfy GS 11. Incorporation uses GS 02/03 and GS 04 when available.

## Delivery and acceptance (2026-10-01 refinement)

1. Source a real best-three team competition with an explicit omitted member
   and independent team-result evidence. Prefer an omitted pilot whose score
   would otherwise enter the counted set, so exclusion has a numerical witness.
2. Preserve the member's individual scores and draw/protection membership;
   map the GS flag to contribution eligibility through the public team commands.
3. Compare the complete external team ladder, including counted sets and totals,
   and the available individual result fields at the same snapshot.

- [ ] The source actually contains `OmitFromTeamScore=true`; it is not a synthetic
  edit presented as a historical observation.
- [ ] The pilot's individual result remains present as evidenced, while the
  pilot is excluded from the contributing set and team sum.
- [ ] Public read state confirms the expected protection/membership mapping;
  prescribed historical groups are not claimed to prove draw-generator fairness.
- [ ] A favourable omission that changes the best-three set is exercised, or the
  report explicitly limits the evidence to membership mapping and leaves that
  numerical-effect coverage gap open.
- [ ] External totals/places/contributors and whole team population are asserted;
  fixture validation and strict replay pass on both stores.

**Requirements:** `docs/users.md` trustworthy results and the NFR teams-MVP
amendment's per-member contribution eligibility; NFR-1/2 and the existing T1
decision stand. GS configuration is the parity authority. No new team policy or
rulebook amendment is introduced; consult `fai-rules` for any rule-derived claim.

**Verification:** Add a real-data acceptance witness and reuse exact team-oracle
checks. Invariant: a non-contributing member is absent from the counted set
without losing their independently evidenced individual result. Apply current
corpus redaction conventions; ZZ-prefixed names are an example, not a requirement
to falsify a new source. Report coverage through GS 04 rather than a separate
point-in-time status document.

## What

Source a real event that used GliderScore's `OmitFromTeamScore=true` — a team
member drawn alongside countrymen who never contributes — and curate it per
`kanban/completed/grow-corpus-team-parity-fixtures.md` WI-2C/WI-2D so the
ladder grain proves the non-contributor is excluded on BOTH sides. GS filters
omit rows out of the team table entirely
(`Rpt_Results_TeamResults_MOD.vb:341-346`, per the WI-1A transcription — the
omitted pilot appears nowhere in the Team Results report); our classification
excludes `Contributes=false` members (teams-mvp decision 8's protection-only
mapping); and the fixture's `expected-teams.json` `countedPilots` must
exclude the omit member, so the ladder grain shows both engines agreeing on
each team's score without them.

## Why it matters

Decision 8's protection-only mapping has zero corpus or source-extraction
sightings: the WI-2D hunt re-verified the zero on 2026-09-03 (every committed
`CompPilots.json` and `entries.json` under `tests/GliderscoreFixtures/`
greps `OmitFromTeamScore=true` count 0) and Pete's ask returned "no leads
yet". Without a witness the protection mapping stays implemented-but-
unexercised; the corpus index must disclose the gap until it is witnessed.

## Hunt state (2026-10-04 — no witness; acquisition pending)

**Gate state: UNTICKED — no live calls made.** `tests/GliderscoreFixtures/webmine/README.md`
§Permission state still reads "**No live use yet**". `gliderscore.com` untouched
throughout (no catalogue mine, no fetch; web-search result snippets only —
no page fetched). GS 08 hunt work parked in `kanban/blocked/gs_08*`
(plus untracked `gs_08` dir) was not touched; GS 11 files
(`kanban/blocked/gs_11*`, `kanban/blocked/gs_11b*`) and GS 06 files were
used as read-only reference only.

**Constraint re-verified from code (not assumed): the `OmitFromTeamScore`
flag is visible only at export/triage, never in the catalogue or the
download CSV.** The download wire format is exactly 22 pipe-delimited columns
(`webmine/csvparse.py` `COLUMNS`: comp/round/group/reflight/pilot ids,
data1–7, landing flag, penalty, pilot name, model id, flight1–4,
motor-restart flag) — no `Team`, no `NbrForTeamScore`, no
`OmitFromTeamScore`. Catalogue mining (`mine_catalogue.py`) yields CompID+name
only. The flag confirms only at `.mdb` export triage (`CompPilots` table).

**In-tree sweep (offline, fresh 2026-10-04 evidence via `extract.py`
tolerant path + `access_parser`, scripts kept out of the repo):**

- Committed corpus: `OmitFromTeamScore=true` = **0** everywhere —
  `CompPilots.json` 0/222 (ales 10, f3k-june-2020 15, f3k-southern-fling 15,
  f5j-christchurch-2019 18, f5j-hawkes-bay-trials 18, f5j-nz-south-island 13,
  example-comps extract 133; all `false`) and `entries.json` compPilots rows
  0/205 (f3j-international 30, flyoff 7, jerilderie-2010 63, f3k-sample-comp
  10, f3k-june-2020 15, f3k-southern-fling 15, f5j-christchurch-2019 18,
  f5j-hawkes-bay-trials 18, f5j-nz-south-island 13, ales 10, f5k-ni-round-2 6;
  all `false`). Prior WI-2D zero re-verified (entries total grew 199 → 205
  with the since-added f5k-ni-round-2 fixture; substance unchanged).
- `sources/gliderscore-example-comps.mdb`: 133 CompPilots rows, true = **0**.
- `sources/ales-sample-comp.mdb`: 10 rows, true = **0**.
- `gliderscore/NZContests.mdb` full sweep — 168 `Comps` rows, 2216
  `CompPilots` rows: `OmitFromTeamScore=true` = **0** of 2216 (all `false`).
- `gliderscore/GliderScoreDataBAK1.zip` → inner `GliderScoreDataBAK1.mdb` is
  **byte-identical** to `NZContests.mdb` (`cmp` clean, both 9 867 264 bytes):
  same 168/2216 counts, same team hosts, 0 omit — not a second source.
- Server-db slices: only `f5k-ni-round-2` exists in-tree (6 pilots, all
  `false`; provenance notes the server has no `CompPilots` table so
  Retired/IsPilot/Role/DrawFreq are honestly absent); no further slices.
- Already-downloaded webmine triage: zero (`webmine/` holds no `*.json` /
  `*.csv` / `*.zip` / audit logs — verified, not assumed). The one preserved
  wire-format CSV (`webmine/tests/fixtures/2381887cb81b_DownloadData.csv`)
  carries no `Team`/`OmitFromTeamScore` tokens (grep count 0) — live
  confirmation the download path cannot witness the flag.

**Public organizer pages (web search 2026-10-04, gliderscore.com unfetched):**
surfaced only GliderScore product docs describing the OTS mechanism (FAQ:
"OTS means Omit from Team Score … place a tick … the defending world
champion will be excluded from Team results" — the canonical use-case is a
defending world champion drawn under team protection but excluded from the
team score; Setup/Download pages repeat the column definition) plus
unrelated non-RC hits. No public `.mdb` export with team data; a catalogue
listing, totals PDF, or mechanism description alone does not establish a
witness, and none was counted.

**Pete's ask:** prior verdict stands ("no leads yet", 2026-09-03). No new
ask made in-session; the route stays open via the blocked follow-up
(own events, club, international contacts — defending-champion team events
are the prime candidate per the FAQ use-case).

**Verdict:** no real event using `OmitFromTeamScore=true` is acquirable
in-session through the allowed routes. Curation (WI-2C/WI-2D pipeline,
`expected-teams.json` per WI-1C, team-oracle checks) ran zero times; no
fixture, oracle, scenario, validator, or docs change made. No synthetic edit
was presented as observation. GS 11 cross-satisfaction is moot — no source
landed, so nothing is noted toward the second-Nbr=3 witness either.

**Follow-up transferred to `kanban/blocked/gs_12b_omit-from-teamscore-followup-acquisition.md`.**
This story stays In-Progress with the hunt on record; incorporation (GS 02/03
contracts, GS 04 coverage tooling, public team-command mapping, exact
team-oracle checks, both-store replay) starts when an export lands. Coverage
is reported through GS 04, not a point-in-time doc.

## Before starting

- The hunt trail lives in
  `kanban/completed/grow-corpus-team-parity-fixtures.md` WI-2A/WI-2D
  records — read it first (permission-gate state, Pete's asks, and the
  constraint that the `OmitFromTeamScore` flag is only visible at
  export/triage, never in the catalogue or the download CSV).
- Curation follows `kanban/completed/grow-gliderscore-fixture-corpus.md`
  WI-3/4/8 plus the team-oracle requirement: `expected-teams.json` per the
  story's WI-1C spec (REQUIRED for a team-bearing overlap fixture — the
  WI-1D guard throws otherwise).
- PII sweep mandatory (all Pilots contact columns empty; names are GS's
  ZZ-prefixed test data), recorded in the fixture's `provenance.json` notes.
