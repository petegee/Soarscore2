# Blocked — GS 06 follow-up: independent result-report acquisition (5 NZ fixtures)

**Raised:** 2026-10-04 · **Parent:** `kanban/blocked/gs_06_independent-result-report-acquisition.md` (acquisition pass 2026-10-04)

## Scope

Obtain independently observed GliderScore Overall Results reports for the
NZ-master fixtures below. `f3k-june-2020` now holds a real report
(`gs-report-transcript`); the others are `proxy-gs-report`. Then deliver
each per the parent story's per-report protocol (identity/rounds/config/version
evidence → double transcription → triage → GS 02 oracle population → both-store
comparisons → `corpus.py` regen). Each item delivers independently.

- [ ] `f5j-hawkes-bay-trials` — CompNo 135 "F5J Hawkes Bay and Team Trials" (18 pilots, R1–R10 scored of 16 drawn). Caution: a public Facebook post for a same-named event shows 16 pilots and top-4 totals only — verify identity (pilot count, dates) before accepting any report as this snapshot; the full table it cites lives on gliderscore.com.
- [x] `f3k-june-2020` (real report now held) — CompNo 54 "2020 June F3K", Levin NZ. Public-catalogue CompID `4364bbfcbe3` on record (competition.json identity) for post-gate webmine fetch.
- [ ] `f3k-southern-fling` — CompNo 17 "Southern Fling", F3K, CompDate null.
- [ ] `f5j-christchurch-2019` — CompNo 45 "2019 F5J Christchurch", Lincoln.
- [ ] `f5j-nz-south-island` — CompNo 121 "NZ South Island F5J", Lincoln NZ.

NOT in scope: `jerilderie-2010` and `ales-sample-comp` are GliderScore shipped
sample data (ZZ test pilots), unobtainable in principle — see parent story. They
retain reconstructed provenance permanently and must never be "matched" to a
real-world report for a same-named event.

## Unblock routes (in order)

1. **Webmine gate:** send the courtesy email to gerry.carter(at)gliderscore.com
   per `tests/GliderscoreFixtures/webmine/README.md`, then fetch the comps'
   public catalogue entries (CompIDs where known; others via catalogue mine).
   gliderscore.com must not be touched before the gate is ticked.
2. **Organizer direct:** NZ competition manager (supplier of NZContests.mdb) or
   MFNZ Soaring SIG contacts — ask for GS Overall Results printouts/exports for
   the exact CompNos above. MFNZ public pages carry narrative summaries only
   (verified 2026-10-04), so this needs direct contact, not page scraping.
3. If a report surfaces for a same-named event, verify snapshot identity (pilot
   roster/count, rounds drawn vs scored, dates) BEFORE transcription — a
   different running is a different oracle.

## Acceptance

Same as parent GS 06 boxes 2, 3, 5: every acquired report tied to source
snapshot + scored window; every promoted oracle double-transcription-checked
and reconciled; remaining gaps stay explicit so no tranche implies all reports
obtained. Never relabel a Python ladder as a GS report.
