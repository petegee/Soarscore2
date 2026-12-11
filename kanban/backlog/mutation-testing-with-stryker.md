# Story — Gate Domain and Application tests with Stryker.NET mutation testing

**Raised:** 2026-12-11 (owner request)

## What
Run Stryker.NET over `Soarscore.Domain` and `Soarscore.Application`. It plants
small faults in the code (for example `>=` becomes `>` in a drop-worst
threshold) and reports each one that no test notices. Record the current
unnoticed faults per file as a baseline, and fail CI when a change adds to them.

## Why it matters
The Organiser, Contest Director, Scorer and Pilot all rely on scores, draws,
penalties and capture rules being right. The tests that protect them are many,
but nothing checks that they would fail if the code were wrong. Hand-planted
faults have already found real holes
(`kanban/completed/rem_scoring-test-coverage-gaps.md`); this makes that check
repeatable and covers every file in the two projects.

## Before starting
Premises, checked 2026-12-11; re-verify (kanban rule 8):

- Latest `dotnet-stryker` is 5.2.0 (released 2026-11-29). It targets .NET 10.
- The repo runs xunit.v3 4.0.2 on Microsoft.Testing.Platform (MTP,
  `global.json`). Stryker's default VSTest runner cannot activate or measure
  mutants correctly with xunit.v3
  ([stryker-net#3117](https://github.com/stryker-mutator/stryker-net/issues/3117),
  [#3920](https://github.com/stryker-mutator/stryker-net/issues/3920)).
- So the MTP runner is required, and it is still in preview. Open reports:
  kills under-reported when running in parallel
  ([#3832](https://github.com/stryker-mutator/stryker-net/issues/3832)), and
  faults in static initialisers wrongly reported as surviving
  ([#4018](https://github.com/stryker-mutator/stryker-net/issues/4018)).
- CsCheck properties draw random inputs, so a fault that only a property can
  catch may be caught on one run and missed on the next.
- No local tool manifest (`.config/dotnet-tools.json`) exists yet.
- Size: Domain about 14,200 lines, Application about 10,400.

## Decisions (owner, 2026-12-11)
1. **Scope:** Domain and Application only. `Soarscore.Api`,
   `Soarscore.Infrastructure` and `tools/` are a later story.
2. **Enforcement:** a ratchet gate in CI.
3. **Trust before gating:** the gate is switched on only after WI-1 and WI-2
   show that its results are true and repeatable. If they are not, or a full CI
   run is too slow to be bearable, stop and put the options to the owner. Do not
   ship a flaky gate.

**Track:** standard — tooling and CI wiring; no `src/` behaviour changes.

## Test plan
Not corpus-affecting.

- **Invariants:**
  - A fault that a fast test catches when planted by hand is reported as killed.
  - Two runs on an unchanged tree give the same gate result.
  - A file with more surviving or uncovered mutants than its baseline fails the
    gate.
  - A file with no baseline entry and any surviving or uncovered mutant fails
    the gate. (`build/ratchet.py` lets unlisted files pass today.)
  - A run that produces no result for a baselined file that still exists fails
    the gate.
  - A run that cannot complete (build error, no tests found, no mutants
    generated) fails the gate.
- **Scenarios:** none; no user-facing behaviour. The gate's own logic is proven
  by a `--self-test`, as the complexity and duplication ratchets are.

## Work items
- **WI-1 — Prove Stryker tells the truth here.** Pin `dotnet-stryker` in a local
  tool manifest and configure the MTP runner for the two projects and their test
  projects. Plant a handful of faults by hand in each project (a comparison, a
  removed block, a static initialiser, one that only a property catches) and
  confirm Stryker's verdict matches the test run's for each.
- **WI-2 — Measure repeatability and cost.** Run twice on an unchanged tree and
  compare per file, with parallel and single-threaded execution. Record the run
  time locally and on a CI runner. Settle concurrency, per-test coverage, CsCheck
  iterations and any excluded mutator from these numbers. Report to the owner
  before WI-4 (decision 3).
- **WI-3 — Gate script.** `build/check-mutation.sh` and
  `build/mutation-baseline.json`, reusing `build/ratchet.py` with the same
  `--update-baseline`, `--accept-regression` and `--self-test` options as the
  other gates. The metric is surviving plus uncovered mutants per file.
- **WI-4 — CI job.** Add the gate to `.github/workflows/build-and-test.yml`,
  publish the HTML report as an artifact, and make `deploy` depend on it.
- **WI-5 — Record how to use it.** Add the gate to the `AGENTS.md` static
  analysis list and to the `/finish-story` skill. State how to handle a survivor:
  kill it with a test; if it cannot change behaviour, disable that one mutant
  with a reason.
- **WI-6 — Triage the baseline.** Group the survivors by area and raise one
  backlog stub per area worth hardening, scoring and draw first. Fixing them is
  not part of this story.

## Acceptance criteria
- `dotnet tool restore` then `build/check-mutation.sh` runs on a clean clone and
  passes against the committed baseline.
- The hand-planted faults of WI-1 are listed in this story with Stryker's
  verdict for each, all matching.
- Removing an assertion that is a mutant's only killer makes the gate fail and
  name the file and the surviving mutant.
- CI shows the mutation job, its report is downloadable, and a failure blocks
  deploy.
- `build/check-mutation.sh --self-test` passes.
- Follow-up stubs exist for the areas worth hardening.
- No file under `src/` changes behaviour.
