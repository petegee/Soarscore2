# Story — Rationalise the GliderScore replay harness

**Started:** 2026-11-16

**Raised:** 2026-11-16 (owner review of how the GliderScore corpus proves the
engine; the duplication between test approaches made it hard to follow)

## What

Make the GliderScore proof easier to read and to grow, without weakening it.
Every active fixture is replayed and compared exactly as today, at the same
grains, against the same oracles and ledgers. What changes is how that is
organised:

- **one fixture list** — `corpus-registry.json` — instead of a list plus two
  prose files kept in step by hand;
- **the registry drives the replays** — one registry-driven test per fixture
  and mode replaces the near-identical hand-written Gherkin scenarios, and the
  coverage gate that checks someone wrote them goes away;
- **feature files say what is proven about the engine**; tests of the harness
  itself move to xunit;
- **leftover migration scaffolding goes** (the registry fallback tables).

Unifying the two comparators and the two ledger formats is **not** in this
story — it is a bigger refactor with its own stub,
`kanban/backlog/unify-gliderscore-comparators.md`.

## Why it matters

No contest-day user sees this directly. It serves the people who keep the
scoring trustworthy for every **Organiser** and **Pilot** (`docs/users.md`):
the GliderScore corpus is how we show a pilot that Soarscore would have given
them the same score and place as GliderScore did on the day. Today:

- Adding a fixture means editing the registry, `index.md`, maybe
  `parallel-run-mapping.md`, a hand-written scenario, and — for a fixture with
  replay quirks — both the registry *and* the fallback table in
  `CorpusReplayRegistry.cs`, which must match line for line.
- `ReplayingAGliderscoreFixture.feature` holds 13 scenarios and
  `ParallelRunningAGliderscoreFixture.feature` 5; most repeat the same six
  steps with a different slug. `CorpusCoverageTests` exists only to check that
  one was written per registry entry.
- Harness self-tests sit in the same feature files as the engine proof (the
  seeded-fake-mismatch scenario, the replay-twice scenario), so a reader cannot
  tell which scenarios say something about scoring.

Worked example: tomorrow we curate a sixth F5J comp, `f5j-wellington-2025`.
**Today:** registry entry, `index.md` bullet, a mapping row, a new
`Scenario:` block copied from a neighbour, and a fallback-table line if it has a
re-flight — five places, two of which must agree exactly. **After:** the
registry entry (with its "what it proves" note) and the fixture folder; the
test appears on its own, named `f5j-wellington-2025 / parity`.

## Before starting

Premises verified 2026-11-16 — re-check (kanban rule 8):

- `CorpusReplayRegistry.cs` holds verbatim fallback tables, cross-checked
  against `corpus-registry.json` on load, used only when the registry file is
  absent. The registry has been committed since GS 04, so the fallback path is
  dead on every current checkout.
- `index.md` and `parallel-run-mapping.md` are already **partly generated**:
  `extract/corpus.py regen` rewrites their marked sections from the registry.
  The hand-written prose (each comp's "what it exercises" bullet, the mapping
  rows' `why`) is the only part not generated. `FixtureLoader.ActiveSlugs`,
  `extract/validate.py --index` and `CorpusDivergenceReport` all read
  `index.md`.
- CI selects the GliderScore suite with `--filter "Category=gliderscore"`
  (`.github/workflows/build-and-test.yml`, once per store). The new tests must
  carry the same trait so both store runs still pick them up.

Prior owner decisions this story **keeps** (it narrows my first proposal):

- **Ledger counts stay pinned.** `deferred-decisions.md` (GliderScore replay
  harness, R1) pins each fixture's accepted-divergence count in the scenario.
  The pin is not redundant: strict mode fails a new *pending* entry, but a new
  *permanent* entry would pass silently without it. This story moves the pin
  into the registry as data (`ledgerSize`) rather than dropping it.
- **The literal records keep their referee.** `literal-record-replay-scenarios.md`
  decision 6 keeps the three-grain JSON comparison running at the end of each
  literal record ("belt and braces"). Untouched here.
- **The parallel run still skips the conservation grain** (`deferred-decisions.md`,
  2026-09-06, reopened 2026-10-03 for teams only). The registry-driven test
  runs the grains each mode runs today, no more.

**Owner questions** (answered 2026-11-16 — see Decisions):

1. **Should `index.md` and `parallel-run-mapping.md` become fully generated?**
   Today a comp's "what it proves" prose lives only in `index.md`. Say we add
   `f5j-wellington-2025`. **Option A (recommended):** the prose moves into the
   registry as a `notes` field and `corpus.py regen` writes the whole of both
   files, so the registry is the only thing you edit and the two `.md` files
   can never drift. **Option B:** keep the hand prose in the `.md` files as
   today and only remove the fallback tables — less churn, but adding a comp
   still means editing three files. A gives one source of truth; B leaves the
   main duplication in place.
2. **Do the 18 per-fixture Gherkin scenarios go?** **Option A
   (recommended):** yes — replaced by one registry-driven xunit theory; the
   fixture-specific extras (f3j-international's team ladder table, f5k's
   round-6 totals and pilot 88, Christchurch's float32 check) stay as named
   tests beside it. The readable record of a competition is the literal-record
   feature's job (its decision 1). **Option B:** keep them as one Gherkin
   `Scenario Outline` with an `Examples` row per fixture — still readable as
   Gherkin, but every new fixture still needs a row there and the coverage
   gate stays.

## Decisions (owner, 2026-11-16)

1. **One source of truth (question 1, option A).** Each comp's prose moves
   into the registry; `corpus.py regen` writes `index.md` and
   `parallel-run-mapping.md` whole.
2. **Registry-driven replay (question 2, option A).** The per-fixture Gherkin
   scenarios go; one registry-driven xunit theory replaces them, with the
   fixture-specific extras as named tests.

**Track:** standard — behaviour-preserving refactor of the test harness; no
`src/` change, and the proof that nothing was lost is a measurable equality
(below), not new behaviour.

## Test plan

- **Invariants:**
  - *Coverage conserved* — for every active fixture, mode and grain, the
    number of compared cells after the change equals the number before (the
    compared-cell totals `CorpusDivergenceReport` and `corpus.py` already
    produce).
  - *Same verdicts* — every fixture and pair passes in strict mode before and
    after, on both stores, with the same ledger contents.
  - *A real mismatch still fails* — a single-cell perturbation of any oracle
    value fails the registry-driven test for that fixture and names the slug,
    grain and cell.
  - *A silently grown ledger still fails* — adding a permanent entry to a
    fixture's `divergences.json` without updating its `ledgerSize` fails.
  - *Registry is complete* — an active registry entry missing its fixture
    folder, or a fixture folder missing its registry entry, fails with the slug
    named.
- **Scenarios:**
  - `RecordingAGliderscoreFixture.feature` — unchanged.
  - `ReplayingAGliderscoreFixture.feature` /
    `ParallelRunningAGliderscoreFixture.feature` — removed (decision 2).

## Work items

- **WI-1 Remove the registry fallback.** Delete the fallback tables and the
  absent-registry path from `CorpusReplayRegistry.cs`; a missing
  `corpus-registry.json` fails loudly. Rewrite the file's comments to stand
  alone (no story or step references).
- **WI-2 One fixture list** (decision 1). Add `notes` (and
  the mapping's `character` / `why` / skip reason) to the registry schema;
  `corpus.py regen` writes `index.md` and `parallel-run-mapping.md` whole;
  `regen --check` stays the CI drift gate; `FixtureLoader`, `validate.py` and
  `CorpusDivergenceReport` read the registry instead of tokenising
  `index.md`.
- **WI-3 Pin ledger sizes in the registry.** Add `ledgerSize` per mode;
  the harness asserts it against the ledger file. Replaces the
  `the fixture ledger records exactly N accepted divergences` and
  `the fixture carries no ledgered divergences` steps.
- **WI-4 Registry-driven replay** (decision 2). One xunit theory over
  registry entries × modes, trait `Category=gliderscore`, display name
  `<slug> / <mode>[ / <seed>]`, running the grains the registry lists plus the
  complete-result and conservation checks parity runs today. Fixture-specific
  extras move to named tests. Delete `CorpusCoverageTests`' scenario-presence
  checks.
- **WI-5 Harness self-tests to xunit.** Move the seeded-fake-mismatch and
  replay-twice scenarios (and `HarnessSelfCheckSteps`) beside
  `ExactDivergenceContractTests` / `CompleteResultOracleTests`.
- **WI-6 Prove nothing was lost.** Record compared-cell totals per fixture ×
  mode × grain before WI-1 and after WI-5; attach both to this story; they
  must be equal. Run the GliderScore suite strict on SQLite and PostgreSQL.

## Acceptance criteria

- Compared-cell totals per fixture, mode and grain are identical before and
  after (WI-6 attachment).
- `dotnet test --filter "Category=gliderscore"` passes strict on both stores,
  and lists one test per active registry entry and mode by slug.
- Adding a fixture needs only its folder and its registry entry (shown by
  temporarily adding a copy of an existing fixture under a new slug: its test
  appears and passes with no other file touched).
- A one-cell oracle perturbation and an unpinned extra ledger entry each fail
  with the slug named.
- `corpus.py regen --check`, `dotnet format --verify-no-changes` and
  `build/check-inspections.sh` pass.
