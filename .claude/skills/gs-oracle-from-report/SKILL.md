---
name: gs-oracle-from-report
description: Add a GliderScore competition to the fixture corpus with its expected-result.json oracle, built by running tests/GliderscoreFixtures/extract/gs_report.py (a proxy of GliderScore's Overall Results report) over the comp's persisted cells and settings. Use when adding a comp to tests/GliderscoreFixtures, rebuilding an oracle after a settings or score change, or upgrading an oracle when a real Overall Results CSV arrives. Also use when asked how the GliderScore oracles are made, or why an oracle drops a round.
---

# Add a GliderScore comp's oracle from the report proxy

The oracle (`expected-result.json`) is whatever GliderScore's Overall Results report
prints for the comp. `gs_report.py` is a stdlib-Python transpilation of that report's code
(`Rpt_Results_Overall_MOD.vb`, `Rpt_Results_Calculations_MOD.vb`). It reads the comp's
persisted cells and settings, prints the same CSV GliderScore saves, and writes the oracle
from its internal results. Nothing is reconstructed by hand and no per-comp script exists.

Three facts shape every step:

- **Settings come from a correct read of the `Comps` row.** Plain `access_parser` takes the
  null bitmap from the live column count, so on a table that has had columns deleted (the NZ
  master's `Comps`) nulls and Booleans are read from the wrong bit. A comp that "had no
  drops" (null `Drop1AtRound`) really dropped. Always extract with `--tolerant`, which sizes
  the bitmap from each record's own field count. The proxy refuses a null threshold.
- **A real report beats the proxy.** Four comps hold a real report as
  `overall-results-transcript.csv`; the proxy reproduces each byte for byte
  (`f3j-international`, `f3j-international-flyoff`, `f3k-sample-comp`, `f3k-june-2020`).
  An oracle backed by one has `source` `gs-report-transcript`; every other oracle has
  `proxy-gs-report` and says no real report is held.
- **GliderScore's drop only looks at rounds up to the last one flagged `Updated`.** A comp
  with unflown placeholder rounds after that needs its scored window to end there, and the
  later rounds go in `excludedRounds`, or the replay drops a placeholder zero where GS drops
  a real score.

## Per-comp steps

Run from the repo root. `<slug>` is the fixture folder; `<mdb>` is the comp's `.mdb`
(committed under `tests/GliderscoreFixtures/sources/`, or the gitignored
`gliderscore/NZContests.mdb` for an NZ master comp); `<n>` is its `CompNo`. Each step lists
the files it writes; steps for different comps touch disjoint files until step 7.

| # | Command | Writes |
|---|---|---|
| 1 | `python3 tests/GliderscoreFixtures/extract/extract.py <mdb> --tolerant --out tests/GliderscoreFixtures --slug <slug>` (master: add `--recovered-texts tests/GliderscoreFixtures/extract/nz-master/comps-var-columns.json`, and extract to a scratch `--out`) | `<slug>/extract/*.json` |
| 2 | Write the oracle block (below) to a scratch file `<spec>.json` | none in the repo |
| 3 | `python3 tests/GliderscoreFixtures/extract/gs_report.py tests/GliderscoreFixtures/<slug> --init-from-extract <n> <spec>.json` | `<slug>/competition.json`, `entries.json`, `scores-raw.json`, `expected-scores.json` |
| 4 | `python3 tests/GliderscoreFixtures/extract/gs_report.py <slug>` (CSV to stdout) | none |
| 5 | If a real report exists: save it as `<slug>/overall-results-transcript.csv` (UTF-8 with BOM, CRLF, byte for byte) and run `gs_report.py <slug> --check` | the transcript |
| 6 | `python3 tests/GliderscoreFixtures/extract/gs_report.py <slug> --write` (add `--teams` for a comp with `NbrForTeamScore` 3 and teams) | `<slug>/expected-result.json` (`expected-teams.json`) |
| 7 | Shared, once, serially: add the registry entry, then `python3 tests/GliderscoreFixtures/extract/corpus.py regen` and `python3 tests/GliderscoreFixtures/extract/validate.py --registry tests/GliderscoreFixtures/corpus-registry.json` | `corpus-registry.json`, `index.md`, `parallel-run-mapping.md` |
| 8 | `python3 -m unittest discover tests/GliderscoreFixtures/extract` | none |

Notes per step:

- **Step 1, master comps:** extraction reads the whole master (168 comps). Keep that output in
  scratch; `--init-from-extract` filters by `CompNo`. Commit only a slice (that comp's rows
  of each table and its pilots' `Pilots` rows) as `<slug>/extract/`, by hand, as the eight
  existing NZ slices were cut. Never commit the master.
- **Step 2, the oracle block** is the judgment the data cannot give:
  `{"lifecycle": "...", "scoredWindow": {"firstRound": 1, "lastRound": N}, "excludedRounds": [...], "discardUnit": "task"|"round", "notes": [...]}`.
  `lifecycle` is a token such as `finalised-full`, `finalised-full-including-unflown-placeholders`
  or `finalised-snapshot-of-scored-window`; copy the nearest sibling's. `lastRound` is the last
  scored round and `excludedRounds` the drawn rounds after it. `discardUnit` omitted means
  `task` for `DropScoreOption` 0 and `round` for 1; set `round` for a class definition that
  drops `ByRound` (every F3K comp, whose task changes each round). `notes` hold only facts
  about this comp (re-flights, retirements, a penalty); the proxy writes the settings note.
- **Step 3** also copies the scoring knobs, report shape (`gsReport`) and `CompDate` from the
  `Comps` row into `competition.json` and stops on a null. The file is the minimum the proxy
  reads: extend it by hand (family rows, schedule tables, landing schemes, triage) before the
  comp joins the replay corpus.
- **Step 5:** a byte difference is a transpilation bug, never a bad transcript.
- **Step 6** sets `source` itself: `gs-report-transcript` when step 5's file exists and
  matches, otherwise `proxy-gs-report`. Do not edit it by hand.
- **Step 7, registry entry:** copy a sibling's `corpus-registry.json` entry; `oracleRef` reads
  `proxy-gs-report: ...` or `gs-report-transcript: ...`; `evidenceLinks` name `gs_report.py`
  (and the transcript). `corpus.py` counts `proxy-gs-report` as reconstructed, not external.
  Add the comp's `provenance.json` by the extract README's curated-fixture rules; note there
  that the oracle is built by `gs_report.py`.

## Doing several comps at once

Steps 1 to 6 write only inside `<slug>/`, so run them in parallel, one comp per worker. Step 7
writes three shared files: run it once, after every worker is done. Two workers must never
both run `corpus.py regen`.

## When something does not match

- **Proxy CSV differs from a real report:** a transpilation error. Find the VB function it
  mirrors (`gliderscore/GliderScore_Master/`), fix `gs_report.py`, add a table case to
  `test_gs_report.py`, and re-run all four held reports. Do not edit the report or the oracle.
- **`... is unset` from the proxy:** the `Comps` row was read without `--tolerant`, or the
  comp really lacks the setting. Re-extract; never fill in a default.
- **`a multi-task comp drops a non-zero cell`:** the oracle cannot name which task a dropped
  cell belongs to. Stop and report it (`kanban/backlog/gliderscore-multi-task-discard-identity.md`).
- **The replay's parity run disagrees on a drop:** compare the class definition's `drops`
  dimension and `applyWhenRoundsCompletedAtLeast` with `Drop1AtRound`, and the scored window
  with the last `Updated` round. A GS rule the model lacks is a backlog story, never a quiet
  change to `src/`.
- **A tie prints `=n` in the oracle but Soarscore breaks it:** GS ties on `Score` alone; the
  fixture's class definition needs `tieBreaks: [{"$kind": "equalPlaces"}]`.

## Proof

The procedure was exercised end to end on `ales-sample-comp`: extract its committed `.mdb`
under a scratch slug (identical to the committed `extract/`), run steps 2 to 6 with the oracle
block of the committed `competition.json`, and the written `expected-result.json` has an empty
diff against the committed one. Repeat it when `gs_report.py` or `extract.py` changes.
