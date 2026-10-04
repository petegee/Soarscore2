# Blocked — GS 12 follow-up: OmitFromTeamScore=true witness acquisition

**Status:** Blocked · **Raised:** 2026-10-04 · **Parent:** `kanban/in-progress/gs_12_omit-from-teamscore-witness.md` (hunt pass 2026-10-04)

## Scope

Obtain an actual competition export (organiser `.mdb` export, or a richer
webmine zip if the zip-entry guard ever shows team columns) from a real event
that used GliderScore's `OmitFromTeamScore=true`, plus an independent team
result report, then curate per the parent story and
`kanban/completed/grow-corpus-team-parity-fixtures.md` WI-2C/WI-2D
(`expected-teams.json` per WI-1C spec with `countedPilots` excluding the omit
member, `extract/validate.py` rule-5 team arm PASS before scenario, real-data
acceptance scenario reusing the exact team-oracle checks, both-store replay).

Prefer an omitted pilot whose score would otherwise enter the counted set
(numerical witness); a membership-only mapping is acceptable only with an
explicit coverage-gap note. The source must actually contain the flag — never
a synthetic edit presented as historical observation.

NOT in scope, explicitly not counted:

- Any catalogue listing, totals-only PDF, or product-doc mechanism
  description — a listing alone does not establish the flag; the documented
  OTS/defending-champion use-case is a lead, not a witness.
- The in-tree sources swept 2026-10-04 (committed corpus 0/222 + 0/205,
  example-comps 0/133, ales 0/10, NZContests.mdb 0/2216, its byte-identical
  `GliderScoreDataBAK1.mdb` twin, f5k-ni-round-2 0/6, zero webmine triage
  artifacts) — all re-verified zero; re-sweep only if new data lands.
- f3b-international / NZContests CompNo 14 — recorded under GS 11, neither
  carries an omit flag.

## Unblock routes (in order)

1. **Webmine gate:** send the courtesy email to gerry.carter(at)gliderscore.com
   per `tests/GliderscoreFixtures/webmine/README.md`, then `mine_catalogue.py
   --range all` filtered for FAI-style international/team events, 2–4
   `fetch_comp.py` runs with the zip-entry guard testing whether zips carry
   team columns. gliderscore.com must not be touched before the gate is
   ticked. Standing constraint: the flag is visible only at export/triage,
   never in the catalogue or the 22-column download CSV
   (`webmine/csvparse.py` `COLUMNS` re-verified 2026-10-04) — downloads can
   only shortlist; the flag confirms at triage.
2. **Organiser `.mdb` export requests** for shortlisted CompID+name pairs (the
   true prize — the flag travels only in exports), plus organiser-direct asks
   (own events, club, international contacts) as with the WI-2D pattern.
   Prime candidate per the GliderScore FAQ use-case: team events fielding a
   defending world champion (drawn under team protection, OTS-ticked, excluded
   from the team score).
3. On arrival: WI-2B triage (PII sweep → `extract.py` → profile `UseTeams` /
   `NbrForTeamScore` / `Team` distribution / `OmitFromTeamScore` counts →
   classify), then WI-2C/WI-2D curation exactly (split at curation, PII note
   in `provenance.json`, `class-definition.json` re-derived from this comp's
   own `competition.json`, GS Team Results transcript ask, map the flag to
   contribution eligibility through the public team commands, `validate.py`
   PASS, both-store replay, triage every difference; no new team policy).
   Consult `fai-rules` for any rule-derived claim. One suitable Nbr=3 source
   may also satisfy GS 11 — note it if so.

## Acceptance

Same as parent boxes 1–5: real `OmitFromTeamScore=true` source acquired;
pilot's individual result preserved while excluded from the contributing set
and team sum; public read state confirms the protection/membership mapping
(draw-generator fairness never claimed from historical groups); favourable
omission changing the best-three set exercised, or the report explicitly
limits evidence to membership mapping with the numerical-effect gap left
open; external totals/places/contributors and whole team population asserted
with fixture validation and strict replay green on SQLite and PostgreSQL.
Redaction follows current corpus conventions (ZZ-prefixed names are an
example, not a requirement to falsify); coverage via GS 04. Remaining gaps
stay explicit so no tranche implies a witness landed.
