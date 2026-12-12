# Story — Ratchet Domain and Application tests with Stryker.NET mutation testing

**Raised:** 2026-12-11 (owner request)
**Started:** 2026-12-11
**Parked:** 2026-12-12

## Blocked
Stryker.NET 5.2.0 with its preview MTP runner gave results that differ between
identical runs, counted timeouts as kills, and could not finish a full Domain
run in under 27 minutes (see Progress). Owner parked it on 2026-12-12; the
reasons are in `kanban/deferred-decisions.md` ("Mutation testing"). It resumes
when the runner is stable and a full Domain run finishes within 15 minutes.
On the unmerged branch `story/mutation-testing-with-stryker`, the tool entry,
`stryker-config.json`, the ratchet options and `build/mutation-result.py` are the starting point, but the
config, timings and plan must be re-verified (kanban rule 8).

## What
Run Stryker.NET over `Soarscore.Domain` and `Soarscore.Application`. It plants
small faults in the code (for example `>=` becomes `>` in a drop-worst
threshold) and reports each one that no test notices. Record the current
unnoticed faults per file as a baseline, with a local script that fails when a
change adds to them. `/finish-story` runs it, so a story cannot be completed
until every new unnoticed fault is killed or recorded.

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
2. **Enforcement:** a ratchet gate that `/finish-story` must run. A story is not
   completed until the gate passes, or each new surviving or uncovered mutant is
   recorded with its reason. Running it in CI is deferred
   (`kanban/backlog/mutation-gate-in-ci.md`).
3. **Trust before gating:** the gate is recorded only if WI-1 and WI-2 show that
   its results are true and repeatable. If they are not, stop and put the
   options to the owner. Do not ship a flaky gate.

4. **Run time limit: 15 minutes.** If a full run on the owner's machine takes
   15 minutes or less, `/finish-story` mutates all of Domain and Application. If
   it takes longer, `/finish-story` mutates only the files the story changed
   since `master` (whole files, checked against their baselines). Accepted gap:
   a changed-files run misses a weakened test whose code did not change, so a
   full run is then done by hand from time to time.

5. **LADR-0003 gets a Stryker.NET row** (owner approved the `docs/` change).

*2026-12-11, plan audit: invariants, WI-1 to WI-4 and one acceptance criterion
tightened (owner approved).*

**Track:** standard — tooling and scripts; no `src/` behaviour changes.

## Test plan
Not corpus-affecting.

- **Invariants:**
  - A fault that a fast test catches when planted by hand is reported as killed.
  - Two runs on an unchanged tree give identical surviving-plus-uncovered counts
    for every file.
  - A file with more surviving or uncovered mutants than its baseline fails the
    gate.
  - A file with no baseline entry and any surviving or uncovered mutant fails
    the gate. (`build/ratchet.py` lets unlisted files pass today.)
  - A run that produces no result for a baselined file that still exists fails
    the gate.
  - A changed-files run compares and updates only the files it mutated; other
    baseline entries are left as they are.
  - The complexity and duplication gates behave exactly as before.
  - A run that cannot complete (build error, no tests found, no mutants
    generated) fails the gate.
- **Scenarios:** none; no user-facing behaviour. The gate's own logic is proven
  by a `--self-test`, as the complexity and duplication ratchets are.

## Work items
- **WI-1 — Prove Stryker tells the truth here.** Pin `dotnet-stryker` in a local
  tool manifest and configure the MTP runner. Each of the two projects is
  mutated against both `Soarscore.Domain.Tests` and
  `Soarscore.Application.Tests`, because each suite exercises both. Plant a handful of faults by hand in each project (a comparison, a
  removed block, a static initialiser, one that only a property catches, one
  that only the other project's tests catch) and
  confirm Stryker's verdict matches the test run's for each.
- **WI-2 — Measure repeatability and cost.** Run twice on an unchanged tree and
  compare per file, with parallel and single-threaded execution. Record the run
  time. Apply decision 4 to the full-run time. If it
  exceeds 15 minutes, make the script able to mutate changed files only, and
  check it in the checkout stories run in: Stryker's own `--since` selects
  nothing in a linked git worktree on 5.2.0
  ([stryker-net#4081](https://github.com/stryker-mutator/stryker-net/issues/4081)).
  Settle concurrency, per-test coverage, CsCheck
  iterations and any excluded mutator from these numbers. Report to the owner
  before WI-3 (decision 3).
- **WI-3 — Gate script.** `build/check-mutation.sh` and
  `build/mutation-baseline.json`, reusing `build/ratchet.py` with the same
  `--update-baseline`, `--accept-regression` and `--self-test` options as the
  other gates. The metric is surviving plus uncovered mutants per file.
  - Failing on an unlisted file is an opt-in `ratchet.py` flag that only this
    script uses; self-tests show the other two gates are unchanged.
  - In changed-files mode the baseline is narrowed to the mutated files before
    checking, and `--update-baseline` merges into it, never dropping the rest.
  - For each failing file, list the new surviving and uncovered mutants (line,
    mutator, original, replacement and status) from Stryker's JSON report, and
    print the HTML report path. The report has no original text: read it from
    the source at the mutant's location.
- **WI-4 — Make it part of done.** Add the gate to the full gate in the
  `/finish-story` skill, to the static analysis list in `AGENTS.md` and to the
  `build/` line of its repository map. It runs for any story that changes
  Domain, Application or their tests. A new survivor is handled in this order:
  kill it with a test; if it cannot change behaviour, disable that one mutant
  with a reason; otherwise accept it with `--accept-regression`, list the file,
  mutant and reason in the story, and add a `kanban/tech-debt.md` item if it is
  worth killing later.
  - Add the LADR-0003 row: Stryker.NET, MTP runner in preview, pinned in the
    tool manifest, Domain and Application only.
  - `enforce-prose-rules-as-tests` also edits `AGENTS.md`: redo this edit on top
    if that merges first.
- **WI-5 — Triage the baseline.** Group the survivors by area and raise one
  backlog stub per area worth hardening, scoring and draw first. Fixing them is
  not part of this story.

## Acceptance criteria
- `dotnet tool restore` then `build/check-mutation.sh` runs on a clean clone and
  passes against the committed baseline.
- The hand-planted faults of WI-1 are listed in this story with Stryker's
  verdict for each, all matching.
- Removing an assertion that is a mutant's only killer makes the gate fail and
  name the file and the new surviving or uncovered mutant.
- A run writes an HTML report whose path the script prints.
- The measured full-run time is recorded in this story, and the scope
  `/finish-story` uses follows decision 4.
- The `/finish-story` skill names the gate, and does not allow completion while
  it fails or while an accepted survivor has no recorded reason.
- `build/check-mutation.sh --self-test` passes.
- Follow-up stubs exist for the areas worth hardening.
- No file under `src/` changes behaviour.

## Progress

### 2026-12-12 — WI-1 and WI-2 measured; stopped before WI-3 (decision 3)

Tool: `dotnet-stryker` 5.2.0 added to the existing root `dotnet-tools.json`
(there is no `.config/` manifest; the root one already pins ReSharper).
`stryker-config.json` at the root: MTP runner, both test projects, `perTest`
coverage, concurrency 8, Json and Html reporters, `additional-timeout` 180000,
and a test filter that leaves out the two `Timing` tests (Stryker's filter
cannot use `Category`, so it names them). Stryker must run from the project
directory (`src/Soarscore.Domain`, `src/Soarscore.Application`): from the root
it detects the solution and refuses test projects. `StrykerOutput/` is ignored.

**Planted faults** (each applied by hand, both test projects run with
`Category!=Timing`, then reverted):

| Fault | Stryker verdict | Test run (truth) |
|---|---|---|
| `RoundingSupport.cs:25` `1m / precision` to `1m * precision` | Killed (all runs) | 13 Domain + 5 Application tests fail: matches |
| `RoundingSupport.cs:38` `/ factor` to `* factor` (killed in Stryker by property tests) | Killed (all runs) | 10 Domain tests fail, 0 Application; with names containing "Property" excluded 1 still fails, so not property-only: matches on verdict |
| `UnorderedPairs.cs:10` remove `ThrowIfNull(items)` (removed statement) | Survived, Timeout, Survived, Survived across four runs | all pass: it survives |
| `Competitions/Teams.cs:31` negate `Guid.TryParse` (and five like it in the file) | Timeout, Timeout, Survived, Timeout across four runs | all pass: it survives |

Not done: a static-initialiser fault and a fault only the other project's tests
catch (needs an Application run of about 25 minutes; stopped first).

**Results do not repeat.** Same 22 mutants in four files, same tree:

| Run | Settings | Time | Unkilled | Notes |
|---|---|---|---|---|
| a | concurrency 8, default timeout | 19m24 | 1 | 8 Timeouts counted as kills |
| b | `CsCheck_Threads=1`, concurrency 12, default timeout | 14m56 | 0 | 9 Timeouts |
| c | as b, `additional-timeout` 180 s | 22m54 | 9 | no Timeouts |
| c2 | identical to c | 24m09 | 4 | five mutants in `Teams.cs` Survived in c and Timeout in c2 |
| d | concurrency 1 | killed at 26m | | per-test coverage capture alone had not finished |

`Teams.cs` unkilled: 6, 6, 9, 4 in runs a, b, c, c2 (truth: 6 of its mutants
survive; the report's Timeouts are false kills). `UnorderedPairs.cs`: 1, 0, 1,
1. Timeout counts as killed, so a mutant that the tests cannot catch is
sometimes recorded as caught, even with a 180 s timeout.

**Cost.** A full Domain run (3,342 testable mutants) was stopped at 22m30 of
mutant testing after a 4-minute coverage capture, not finished. Per-test coverage
capture alone takes 2.5 to 6 minutes at concurrency 8 to 12 and marks 7 to 16
heavy property tests Dubious (run against every mutant). Each surviving
mutant costs every covering test, about 3 CPU-minutes. A 22-mutant run took 15
to 24 minutes. Full-run time is far over the 15-minute limit (decision 4).
`CsCheck_Iter` and `CsCheck_Seed` did not shorten or steady the runs;
`CsCheck_Threads=1` shortened them by about a quarter and removed thread
oversubscription (load average 240 at default) but did not make results repeat.

**Stop.** Decision 3: the gate would not be trustworthy (unrepeatable, with
false kills from Timeout), and a full run is far past 15 minutes. Changed-files
mode could be done from `git diff` rather than Stryker's `--since` (#4081 not
re-tested), but it would still be slow and unrepeatable. WI-3 to WI-5 not done.
Kept for the owner's decision: `build/ratchet.py` gained `--fail-unlisted` and
`--scope` with self-tests (the other two gates' self-tests still pass), and
`build/mutation-result.py` (report to ratchet result, with its own self-test).
