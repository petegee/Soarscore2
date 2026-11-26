# Story stub - F3B NI Round 2 2023 (NZ master comp 118) parity and parallel run

**Started:** 2026-11-26

**Refined 2026-11-26 (product-owner):** the blocker landed
(`kanban/completed/filler-completes-a-regular-group.md`, `630fe8ac`). The old
"Review 2026-11-24: BLOCKED" section and the make-up/retired-pilot corrections
described how comp 118 could not be replayed; they are replaced by the post-dummy
state below. What remains is the parallel run against `20-f3b.json`, its ledger
and the registry/doc reconciliation. The fixture, transcript oracle and parity
replay are done (parity ledger of 6 permanent `syntheticSlot` entries: pilot 77 in
Duration rounds 3-4 and Distance round 4).

**Oracle held (2026-11-24):** `overall-results-transcript.csv` in the fixture is
GliderScore's own Overall Results report for R1-R4 (oracle `gs-report-transcript`).
Pilot 102's round 3 group 6 flight never counted there (he shows 850 for round 2).

**Raised:** 2026-11-24 (owner: add an F3B competition with make-up flights from the
NZ master to the parallel-run set, in place of comp 49, whose stub was never
committed because it was unrunnable).

## What

Parallel-run NZ master comp 118, "F3B NI Round2" (GS class `F3B`, 2023-05-06,
Haumoana; fixture `tests/GliderscoreFixtures/f3b-nz-ni-round-2/`) against
`tools/Soarscore.SeedData/json/20-f3b.json`: add the `parallel-run` mode to its
registry entry, measure and triage every difference into
`parallel-run/20-f3b.json`, and flip its seed pairing from `planned` to `done`.

## Why it matters

Serves the **Organiser** and **Pilot** (`docs/users.md`): they can say what
Soarscore would have scored F3B pilots on a real NI club day against GliderScore,
and see each difference named. Comp 118 is the corpus's one witness that a
**dummy** (pilot 102's round 3 Distance flight, so lone pilot 77 had someone to
normalise against) behaves under the seed's own Distance group minimum, and adds a
make-up flight (pilot 152's round 1 Duration flown in round 2) to a fourth F3B
witness, so `20-f3b.json` is witnessed by four fixtures, not three.

Worked example: round 3 Distance group 6 holds pilot 77 and a dummy. GliderScore
normalised 77's 16 legs against the 7 legs and scored 1000. The seed's Distance
group minimum is 3 (`F3B.1.8`, a SHOULD), so the draw is accepted with a warning
and the run must show that warning and the same 1000.

## Before starting

Re-verify (rule 8) against the tree and `gliderscore/NZContests.mdb` (facts below
measured 2026-11-24, premises about replay re-read 2026-11-26):

- Comp 118: 11 pilots, 130 `Scores` rows, 3 tasks (Duration, Distance, Speed), 4
  drawn rounds; pilot 77 retired; no penalties; no `OriginalRoundNo` 0.
  `Drop1AtRound` 6 never fires (four rounds). `Dur`: target 600 s, `durLndg` 12.
- Parity replays today (registry-driven `Replay_matches_GliderScore`, `GliderscoreReplayTests.cs` ~:31) with `syntheticSlots`
  `prescriptionOnly` (pilot 152, round 1 group 2, Duration) and three `flightLess`
  entries for pilot 77; pilot 102's group 6 row replays as a dummy.
- Registry entry has only the parity mode (`ledgerSize` 6) and `seedPairing`
  status `planned`; `parallel-run-mapping.md` row (~:123) and the table (~:219,
  :226) still show no ledger and 3/3 witnessed.
- Open check: Distance and Speed round 4 are all placeholders, so they replay as
  flight-less zero cells; whether `20-f3b.json` treats those the way comp 134's
  fixture did is to be read from the first run, not assumed.
- Open check: five Duration flights are 1-4 s over the 600 s target (GliderScore
  stores minutes and seconds run together, so `1001`-`1004` is 10:01-10:04; pilots
  75 and 94 round 1, 95 round 2, 90 round 3, 75 round 4). None passes 630 s, so all
  keep their landing points: confirm the seed's minus 1 point per second past 600 s
  gives GliderScore's cell, or ledger it with its rule.

**Correction 2026-11-26 (plan audit, owner-approved):** Duration times 1001-1004 are
10:01-10:04 (1-4 s over target), not past 630 s; pilot 152's make-up is 292 s (raw
387), not 452 s; INV-3 restated (pilot 102's round 3 score is his own group 1 flight,
not a copy of round 2); the parallel-run test comes from the registry, and WI-1 gains
the test-only dummy-counting change to the undersized-groups test.

**Correction 2026-11-26 (finish-story review, owner-approved):** the parallel-run raw
walk did not compare dummy rows, so the first measured ledger carried a false dummy
entry (4 entries, 73 cells). The harness now compares them; the landed ledger is
3 entries, 72 cells (66 normalised rounding, 3 raw and 3 normalised flight-less slots
for pilot 77), and the dummy's oracle cell matches in both grains. The `F3B.1.8 b`
wording now says the seed sets the minimum at SHOULD level. The test's dummy rule
matches the driver's (`ReFlightNo == 0`).

## Decisions (owner, 2026-11-26)

**Track:** standard. No `src/` change is expected: the work is registry, ledger,
docs and harness data, as for the comp 134 pair. If the run exposes an engine or
model gap it stops, and the fix becomes its own **full** story (house rule 6).

## Test plan

- **Invariants:**
  - **INV-1 Ledger exactness.** The computed difference set under `20-f3b.json`
    equals `parallel-run/20-f3b.json` exactly, per grain; a perturbed ledger fails
    naming slug, grain and cell.
  - **INV-2 Real cells.** Every raw cell that has a GliderScore oracle cell either
    matches or is a ledger entry citing its rule; the ledger holds no entry for a
    cell the run does not differ on.
  - **INV-3 Dummy never scores for its flyer.** Under the seed, pilot 102's
    round 3 Distance score is his own group 1 flight (850) and his round 2 Distance
    score is 850; the Dummy A flight he flew in group 6 (7 legs, 437.5) adds to
    neither, appears in no total, and its normalised value is reference-only.
  - **INV-4 Undersized group warns, never refuses.** Round 3 Distance group 6 (77 and
    a dummy, below the seed minimum of 3) is drawn with a warning in the event log;
    the run's pinned `warningCount` equals the measured count, synthetic slots
    included. Checked by the undersized-groups theory
    (`F3b_undersized_groups_are_drawn_with_one_warning_each_and_never_refused`).
  - **INV-5 Make-up counts for its origin.** Pilot 152's flight (4:52 = 292 s, raw 387, normalised 554.44)
    counts for Duration round 1 and his regular round 2 flight stays a separate cell.
  - **INV-6 Absent-not-zero (NFR-4).** Unflown placeholders (round 2 Duration slot,
    two round 3 Speed slots, round 4 Distance and Speed) add no cell to the ranking
    beyond what GliderScore's report shows.
  - **INV-7 Final ranking.** Final placings match the transcript or the ledger
    explains each swap.
- **Scenarios:** none new; the registry's parallel-run mode becomes a
  `Replay_matches_GliderScore` case with no `InlineData` row (`Category=gliderscore`);
  INV-4 is the undersized-groups theory, which gains comp 118.

## Work items

- **WI-1 Parallel-run mode.** Register `parallel-run` for `f3b-nz-ni-round-2`
  (`seed` `20-f3b`, `expect` per grain, `ledgerSize`, `warningCount`) and
  `replay.parallelRun.landingInstrument` (`nz-f3j-side`, `tape-nz-f3j-side`, as
  comps 173 and 134). Run it and measure; nothing is pre-written. Test-only change: add
  `f3b-nz-ni-round-2` to the undersized-groups `[InlineData]` list
  (`GliderscoreReplayTests.cs` ~:256) and make that test count a dummy row as a
  group member (as `ReplayDriver.cs` ~:1288 does), so group 6 reads 77 plus Dummy A.
- **WI-2 Triage and ledger.** For every difference decide importer bug, engine
  defect or intentional divergence; fix or file the first two (backlog stub or
  tech-debt); write `parallel-run/20-f3b.json` with each entry citing its rule in
  words (for example `F3B.2.6` for rounding, `F3B.1.8` for the group minimum).
  Disclose the dummy and flight-less synthetic slots as our-only cells.
- **WI-3 Registry and docs reconcile.** Flip `seedPairing` to `done` with a `why`
  of the measured result; update `index.md`, `parallel-run-mapping.md` rows and
  the seed count (4/4 witnessed) via `python3 extract/corpus.py regen`; refresh
  `provenance.json` if the parallel run adds facts. Edit only generated sources
  (`corpus-registry.json`, templates), never the generated files.
- **WI-4 Gate.** `dotnet test` store-backed and BDD suites on sqlite and postgres,
  `corpus.py regen --check`, `validate.py --registry`, build, format,
  inspections, complexity and duplication gates.

## Acceptance criteria

- The parity run and the `parallel-run / 20-f3b` run for `f3b-nz-ni-round-2` pass
  on sqlite and postgres, each with a pinned `ledgerSize` the harness verifies.
- `warningCount` is pinned from the measured run and asserted; round 3 Distance
  group 6 is drawn with a warning, not refused.
- Every ledger entry cites its rule and says it in words; none is pre-written.
- `parallel-run-mapping.md`, `index.md` and the registry `seeds` section show
  `20-f3b.json` witnessed by four fixtures, all four pairings `done`.
- `corpus.py regen --check` and `validate.py --registry` are clean; new tests carry
  `Category=gliderscore`; no NZ master file is committed beyond the curated slice.
