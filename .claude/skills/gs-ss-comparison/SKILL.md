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

- **GS** = the fixture oracle: `expected-scores.json` cells, `expected-result.json`
  totals and ranks.
- **SS** = the GS cells with every raw/normalised cell in the committed ledger
  `<fixture>/parallel-run/<seed>.json` replaced by its `seed` value, cells the harness
  adds (retired-pilot synthetic seats) included; then, for F3K, the one-round drop
  (worst round once 6 rounds are complete) is applied to BOTH sides, because the
  GliderScore Overall Results report for June 2020 shows GS dropping one round although
  the stored settings suggest otherwise; totals and places recomputed.
- **Self-checks** (the script asserts): the pre-drop GS totals equal the oracle's; where
  a real GS report is held (`REPORT` in the script, June 2020 only) the dropped GS totals
  equal it. Other comps are labelled UNVERIFIED on the page. The oracle's own ranks and
  the ledger's `ranking` entries are pre-drop reconstructions and are NOT used. Cells not
  in the ledger are equal by construction.

Because SS is derived from the ledger, the page is only as current as the ledger:
regenerate after any ledger or fixture change, never hand-edit the HTML.

## Run it

```bash
python3 .claude/skills/gs-ss-comparison/scripts/compare_f3k.py "$TMPDIR/f3k-gs-vs-ss.html"
python3 .claude/skills/gs-ss-comparison/scripts/compare_f3b.py "$TMPDIR/f3b-gs-vs-ss.html"
```

Write output to the session scratchpad, never into the repo, then deliver it with
`SendUserFile` (`display: render`). Report per fixture: places that differ, cells that
differ by grain, and the cause in one line.

- F3K: fixtures `f3k-june-2020`, `f3k-southern-fling`, `f3k-ni-series-1-2019` against
  `85e-nz-f3k-gliderscore.json`. One column pair per round, headed with the round's task.
- F3B: `f3b-international`, `f3b-nz-series-2`, `f3b-nz-ni-series-3` against
  `20-f3b.json`. Three tasks per round, plus a team standings table.

## Adding a family or a fixture

Copy the nearest script and change only: the fixture list, the ledger filename, the
per-fixture `NOTES` text, and whatever the seed does that GS does not (F3K: the drop;
F3B: none that moves anything). Re-write the `NOTES` from the ledger's own
`difference` text, not from memory, and refresh counts from the script's printed
summary. Keep the shape: assertions first, then rendering. Fixtures without a
committed ledger for that seed cannot be compared.

## Gotchas

- Add a real GS Overall Results report to `REPORT` whenever you get one; it is the only
  ground truth for the drop. The F3B script still assumes the old no-GS-drop premise
  and has not been re-checked.
- Ledger `ranking` cells come in three shapes (`gs`+`seed`, `gs` only, `seed` only):
  skip cells whose `seed` is null when checking places.
- Poker/ladder rows and re-draws: take the best normalised row per original round, as
  the GS ladder does.
- Penalties are subtracted once from the pilot total on both sides.
- Retired pilots: GS has no cell (shown –), SS has a 0 seat; they are counted as
  material cells but move no place.
- Raw binary64 artefacts in the ledger render as equal at 1 dp; do not report them as
  visible differences.
