---
name: gs-ss-comparison
description: Generate the one-off GliderScore (GS) vs Soarscore (SS) side-by-side comparison page for a family of paired fixtures (F3B, F3K), so the owner can see where the parallel run differs. Use when asked for a "SS/GS comparison", "GS vs SS page" or "where do the fixtures differ". Not a product feature, and nothing it produces is committed.
---

# GS vs SS comparison page

A single self-contained HTML file, one tab per fixture, each datapoint shown as a
GS column beside an SS column, like the Soarscore standings page: place, total,
penalty, then every round, with a toggle between normalised scores and raw. Differing
cells are shaded (yellow tiny, red material).

## How the numbers are made (no engine run)

- **GS** = the fixture oracle: `expected-scores.json` cells, and `expected-result.json`
  totals, dropped rounds and ranks. The oracle already applies GliderScore's own drop
  (`extract/gs_report.py`), so the scripts read the drop from it and do not apply one to
  the GS side.
- **SS** = the GS cells with every raw/normalised cell in the committed ledger
  `<fixture>/parallel-run/<seed>.json` replaced by its `seed` value, cells the harness
  adds (retired-pilot synthetic seats) included; then, for F3K, the seed's one-round drop
  (worst round once 6 rounds are complete) is applied to the SS side; totals and places
  recomputed.
- **Self-checks** (the script asserts): the oracle's pre-drop totals equal the cell sums,
  and its totals equal cells minus penalties minus its dropped values. A fixture whose
  oracle `source` is `gs-report-transcript` (June 2020) is VERIFIED on the page; the others
  are labelled UNVERIFIED because their oracle is the `gs_report.py` proxy of the report.
  The ledger's `ranking` entries are checked against the SS places. Cells not in the
  ledger are equal by construction.

Because SS is derived from the ledger, the page is only as current as the ledger:
regenerate after any ledger or fixture change, never hand-edit the HTML.

## New pairs appear on their own

All three scripts discover fixtures from the committed ledgers
(`tests/GliderscoreFixtures/*/parallel-run/<seed>.json`), so a new parallel-run pair needs
no script edit. For F3K and F3B the tab title comes from `competition.json` unless `TITLES`
names it, and a fixture without a hand-written entry in `NOTES`/`notes` shows a generic note:
add one when the pair has something to explain.

`build/gs-ss-comparison.sh` also writes `gs-index.html` (`make_index.py`), one page linking
every comparison page and the test-run report; open that first.

## Run it

```bash
python3 .claude/skills/gs-ss-comparison/scripts/compare_f3k.py "$TMPDIR/f3k-gs-vs-ss.html"
python3 .claude/skills/gs-ss-comparison/scripts/compare_f3b.py "$TMPDIR/f3b-gs-vs-ss.html"
```

`build/gs-ss-comparison.sh [dir]` writes every page into `TestResults/` (gitignored): F3K and F3B
from their own scripts, and every other single-task pair (ALES, F3J, F5J, F5K, anything added)
from `compare_single_task.py`, which discovers pairs from `parallel-run/*.json` and writes one
`<family>-gs-vs-ss.html` per fixture-slug prefix, with notes taken from the ledger. A new F3K/F3B
fixture still needs adding to its script's `FX`/`NOTES` (the script warns); a multi-task pair
other than F3B needs its own script. CI runs
it in the `gs-sqlite` and `gs-postgres` jobs and uploads the pages in the `gs-results-*`
artifact, so each run has them; pages are uploaded by the `TestResults/*-gs-vs-ss.html` glob.

Otherwise write output to the session scratchpad, never into the repo, then deliver it with
`SendUserFile` (`display: render`). Report per fixture: places that differ, cells that
differ by grain, and the cause in one line.

- F3K: fixtures `f3k-june-2020`, `f3k-southern-fling`, `f3k-ni-series-1-2019` against
  `85e-nz-f3k-gliderscore.json`. One column pair per round, headed with the round's task.
- F3B: `f3b-international`, `f3b-nz-series-2`, `f3b-nz-ni-series-3` against
  `20-f3b.json`. Three tasks per round, plus a team standings table.

## Adding a family or a fixture

Copy the nearest script and change only: the fixture list, the ledger filename, the
per-fixture `NOTES` text, and whatever the seed does that GS does not (F3K: the seed's
drop threshold; F3B: none that moves anything, since both drop only zeros). Re-write the `NOTES` from the ledger's own
`difference` text, not from memory, and refresh counts from the script's printed
summary. Keep the shape: assertions first, then rendering. Fixtures without a
committed ledger for that seed cannot be compared.

## Gotchas

- When a real GS Overall Results report arrives, add it to the fixture as
  `overall-results-transcript.csv` and rebuild the oracle (`gs-oracle-from-report` skill);
  the page then marks the fixture VERIFIED. F3B: GS drops the lowest cell of each task once
  six rounds are flown; in these comps the dropped cells are zeros, so totals are unchanged.
- Ledger `ranking` cells come in three shapes (`gs`+`seed`, `gs` only, `seed` only):
  skip cells whose `seed` is null when checking places.
- Poker/ladder rows and re-draws: take the best normalised row per original round, as
  the GS ladder does.
- Penalties are subtracted once from the pilot total on both sides.
- Retired pilots: GS has no cell (shown –), SS has a 0 seat; they are counted as
  material cells but move no place.
- Raw binary64 artefacts in the ledger render as equal at 1 dp; do not report them as
  visible differences.
