# Story — Unify the parity and parallel-run comparators

**Raised:** 2026-11-16 (split out of
`kanban/completed/rationalise-gliderscore-harness.md` as its larger, optional
third step)

**Refined:** 2026-11-16 (product-owner; premises re-verified against the tree)

## What

Parity and parallel run are the same check with two inputs. Parity replays a
fixture under its GliderScore-mirrored class and expects the data quirks in
`divergences.json`; a parallel run replays it under a real seed class and
expects the cited rulebook splits in `parallel-run/<seed>.json`. Today they
have two comparators (`Comparator.cs`, `ParallelRunComparator.cs`, the second
calling about fifteen `internal` helpers of the first), two ledger models
(`DivergenceEntry`, `ParallelRunDifferenceEntry`) and two ways of reporting the
verdict. Replace them with one rule — the computed difference set must equal
the ledger exactly — one comparator and one ledger schema, whichever class
definition the replay used. The one real behavioural split (parity composes
GS's raw-score terms onto the fetched pre-normalisation score; the parallel run
compares the seed's raw as produced) becomes a per-mode setting.

## Why it matters

Same audience as the parent story: whoever keeps the GliderScore proof honest
for every **Organiser** and **Pilot** (`docs/users.md`) — it is how we show a
pilot that Soarscore gives the same score and place GliderScore did, and where
and why it deliberately does not. Two comparators means every new grain, ledger
field or report change is made twice, and a fix in one can silently miss the
other.

Worked example: tomorrow a fixture's raw-grain cell shifts by one place in a
tie-break rule. **Today:** the pin-and-witness logic is edited in
`Comparator.BuildReport` (parity) *and* `ParallelRunComparator.MatchDifferenceSets`
(parallel), and the ledger field in both record types. **After:** one rule, one
record, one edit.

## Premises re-verified 2026-11-16 (kanban rule 8) — corrections to the stub

- **The verdicts are no longer different in substance.** The stub said
  "subtract-and-assert versus set-equality". Since
  `kanban/completed/gs_03_exact-divergence-contracts.md` parity also pins both
  values per entry and fails an entry no computed mismatch witnesses
  (`Comparator.BuildReport` → `SubtractLedger` plus the `unwitnessed` arm), and
  `kanban/completed/gs-ledger-modes.md` adds strict/ledgered modes
  (`GsLedgerMode.cs`) that both harnesses read. Both are already bidirectional
  and exact; what still differs is *shape*: how a ledger entry is keyed and
  matched (parity by grain + scalar scope + pinned `Ours`/`Expected`; parallel
  by declared `Cells` with `Gs`/`Seed`), and how the report is built. So the
  unified rule is a convergence, not a tightening — **no run may start passing
  or failing that did not before.**
- **The two ledger schemas differ by more than naming**, and the stub missed it:
  - parity `DivergenceEntry`: `Grain, Round, Group, PilotNo, Reason,
    Disposition, Kind` (numeric / excludedOracleCell / syntheticSlot /
    unsupportedComparison — three documentary kinds), `Ours, Expected,
    Evidence`; the triage citation (D1–D6, trap 3, R1, T1) lives *inside*
    `Reason` prose and is checked by regex in `ReplayVerdict`.
  - parallel `ParallelRunDifferenceEntry`: `TriageKind` (1/2/3), `Grain,
    Round, Group, PilotNo, Difference, Citation, Disposition, Cells[]`, plus a
    per-ledger `Provenance` block (parameter bindings, metric-mapping
    disclosures, excluded and missing cells) and `Pair`/`SeedClass` identity.
  - A single schema must carry both: the documentary kinds, the two citation
    shapes (token-in-prose vs separate `Citation`), `TriageKind`, and
    `Provenance`. This is the story's main design question (WI-1).
- **Where the ledgers live:** parity — `tests/GliderscoreFixtures/<fixture>/divergences.json`
  (seven fixtures today); parallel —
  `tests/GliderscoreFixtures/<fixture>/parallel-run/<seed>.json` (five files:
  ales-sample-comp, f3j-international, f5j-christchurch-2019,
  f5j-nz-south-island, f5k-ni-round-2). Counts are pinned per registry mode as
  `ledgerSize` in `tests/GliderscoreFixtures/corpus-registry.json` — the pin
  must survive (see below).
- **Size:** `Comparator.cs` 2338 lines, `ParallelRunComparator.cs` 965,
  `ParallelRunLedger.cs` 366, `LedgerGate.cs` 212, `ReplayVerdict.cs` 310. Code
  that cites each comparator: `ReplayDriver`, `ReplayVerdict`, `LedgerGate`,
  `CorpusDivergenceReport`, `GliderscoreRuns`, `FixtureModels`, `FixtureLoader`,
  `ComparatorSeededMismatchTests`, `ExactDivergenceContractTests`,
  `ReplayVerdictTests`, `CompleteResultOracleTests`, `SnapshotResultParityTests`.
- **The "does not run the conservation grain" claim holds, but the parallel run
  now *does* run the gated teams grain** where the parity `TeamGrainOverlap`
  predicate opens it with a team oracle (f3j-international;
  `kanban/completed/gs_10_teams-grain-parallel-comparison.md`, recorded in
  `kanban/deferred-decisions.md`, GliderScore replay harness). The unified
  comparator keeps both facts: conservation stays parity-only, teams stays
  gated by the same predicate.
- **Not a `src/` change.** Everything lives under
  `tests/Soarscore.Acceptance.Tests/Support/Gliderscore/` and the fixture JSON.
  No domain, API or glossary concept is touched, so no new concept stops the
  line.

## Cross-references (house rule 2)

- **`docs/users.md` / NFRs / `docs/rules/`:** no conflict — this is harness
  structure; it changes no scoring rule and imposes no ordering on capture
  (NFR-4).
- **`kanban/deferred-decisions.md` (GliderScore replay harness):** all four
  standing decisions are kept verbatim — exact-decimal oracle with R1 ledgered
  never tolerated; T1 ledgered never emulated; conservation grain not run in the
  parallel run (teams grain gated per gs_10); ledger counts pinned. The unified
  comparator must not introduce a tolerance, a wildcard entry, or an
  auto-accepting mode.
- **Sequencing:** `kanban/backlog/f3j-international-flyoff-parallel-run-witness.md`
  also touches parallel-run ledgers. Whichever lands second rebases onto the
  other; prefer to land that story first (it adds data, not structure), so this
  migration moves the final ledger set once.

## Decisions (owner, 2026-11-16)

**Track:** standard — a behaviour-preserving refactor of test-harness code with
no `src/` change; the existing parity/parallel suites plus the equivalence gate
below are the safety net, written alongside the code. Not tests-only because it
rewrites harness code rather than adding tests; not full because no scoring or
draw behaviour changes.

**Open for the owner before `/start-story`** (not decided here):

1. **Is the friction real yet?** The stub's own gate: "only if the
   two-comparator split keeps causing friction". After gs_03, ledger modes and
   gs_10 the two sides already agree in substance, so the payoff is lower than
   when the stub was written. *Recommend:* proceed only if you expect more
   parallel-run pairs or new grains soon (e.g. the f3j-international fly-off
   witness, further seed classes); otherwise leave in backlog. Example: if the
   next three changes are three more parallel-run pairs, the ledger schema and
   comparator are touched once each per pair today — unify first; if the next
   work is engine-only, nothing here blocks it.
2. **Schema shape.** *Recommend:* one entry type with the parity fields as the
   base and `Provenance` / `TriageKind` / `Citation` as optional parts keyed by
   the ledger's *replay class* (a "mirrored" fixture class vs a named seed
   class). Alternative: keep two file locations but one schema. The first is
   simpler; the second preserves today's folder layout. The file *paths* are
   referenced by `extract/` tooling and `CorpusDivergenceReport`, so renaming
   them costs more than the schema change.

## Test plan

- **Invariants:**
  - **Verdict equivalence:** for every registry fixture × mode (parity and every
    parallel-run pair), the unified comparator's verdict (pass / fail,
    including strict-mode pending-entry failure) equals the verdict of the two
    old comparators at the commit before the story — no run changes outcome.
  - **Difference-set equivalence:** the computed difference set (grain, round,
    group, pilot, GS value, our value) for every fixture × mode is identical
    before and after.
  - **Exactness:** a computed difference with no matching ledger entry fails; a
    ledger entry no computed difference witnesses fails as stale (in every mode,
    for every observed-difference kind); a value or cell moved by one decimal at
    the same count fails. No wildcard entry and no tolerance exist in the
    schema.
  - **Lossless migration:** every ledger entry's reason/difference wording,
    citation, disposition, pinned values and evidence is byte-identical after
    migration, and per-mode `ledgerSize` counts are unchanged.
  - **Mode setting, not mode branching:** the raw-grain composition choice
    (compose GS raw-score terms vs compare as produced) is the only behaviour
    that depends on the mode; the other grains compute identically given the
    same cells.
  - **Documented scope holds:** the conservation grain never runs for a
    parallel-run pair; the teams grain runs only where `TeamGrainOverlap` is
    true.
- **Scenarios:** no new Gherkin — the registry-driven parity and parallel-run
  replay tests (`Category=gliderscore`, run on both stores in CI) are the
  scenarios and must stay green unchanged. Harness self-tests in xunit:
  - `ComparatorSeededMismatchTests` — a seeded fake mismatch fails
    unledgered, passes only under exactly its own entry; extended to run
    against both modes of the one comparator.
  - `ExactDivergenceContractTests` — moved cell, altered value, stale entry,
    typo'd kind/disposition all fail, for both modes.
  - `ReplayVerdictTests` — unchanged expectations.

## Work items

- **WI-1 — Characterise.** Before any change, capture a baseline: per fixture ×
  mode, the computed difference set and verdict, as a committed test
  artefact the later items compare against (this is the equivalence gate).
  Decide the unified schema (owner question 2) and write its field mapping from
  both existing schemas.
- **WI-2 — One ledger schema and loader.** Define the unified entry and ledger
  records; migrate the seven `divergences.json` and five `parallel-run/*.json`
  files verbatim (wording, citations, pins, dispositions, provenance);
  one loader, one validation pass (unknown kind/disposition tokens and pin-less
  numeric entries fail loudly, as today).
- **WI-3 — One comparator.** Merge `ParallelRunComparator` into `Comparator`
  behind a per-mode setting (raw-grain composition on/off; conservation grain
  parity-only; teams grain gated by the existing predicate). One matcher
  implementing set-equality on cells and pins; documentary kinds retained.
  The `internal` helper surface narrows accordingly.
- **WI-4 — One report and verdict.** Merge `ParallelRunReport` and
  `ComparisonReport` rendering; `LedgerGate`, `ReplayVerdict` and
  `CorpusDivergenceReport` read the unified report; strict/ledgered modes
  unchanged in meaning.
- **WI-5 — Remove the old path.** Delete `ParallelRunLedger.cs`'s superseded
  records, the old comparator and their now-dead tests; update
  `corpus-registry.schema.json` and the `extract/` tooling that reads ledger
  files; run `build/check-citations.sh`.

## Acceptance criteria

- One comparator class and one ledger record type remain under
  `Support/Gliderscore/`; no `ParallelRunComparator`, `ParallelRunLedger` or
  `ParallelRunDifferenceEntry` remains.
- `dotnet test --filter "Category=gliderscore"` passes on both stores
  (`SOARSCORE_TEST_STORE` = postgres and sqlite) in strict mode with no change
  to any fixture's pass/fail outcome, and the WI-1 equivalence artefact shows
  identical difference sets before and after.
- A diff of the ledger files shows only structural moves; every entry's wording
  and citation is unchanged, and every registry `ledgerSize` is unchanged.
- The self-tests above fail when a seeded mismatch, moved cell, altered value or
  stale entry is introduced, in both modes.
- Standard gate passes: build, tests, `dotnet format --verify-no-changes`,
  `build/check-inspections.sh`; no new suppression without a justification.
- `deferred-decisions.md` (GliderScore replay harness) needs no change; if the
  schema decision adds a settled non-decision it is recorded there.
