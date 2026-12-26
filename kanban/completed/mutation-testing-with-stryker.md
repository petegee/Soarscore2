# Story — Ratchet Domain and Application tests with mutation testing (Mutato)

**Raised:** 2026-12-11 (owner request)
**Started:** 2026-12-11
**Parked:** 2026-12-12 (unparked 2026-12-13)
**Completed:** 2026-12-20

## Repeat runs differ 2026-12-20
Three full `--all` runs (about 82 to 97 minutes each) did not repeat. Run 3 against
run 2 flipped 34 of 2,376 Domain verdicts and 3 of 1,062 Application ones; run 2
against the seeded baseline had three files worse, run 3 had four (different ones).
Every Domain flip is a `MutationTimeoutException` kill in one run and a pass in the
other, in the draw and scoring files the heavy property tests cover. The Application
flips are real test kills, from a race test and two message strings. The fixed
CsCheck seed is not the cause: CsCheck prints the failing iteration's own seed, not
the initial one. Counting timeout kills as unkilled does not fix it (5 Domain files
still differ). Decision: a file that comes out worse in a run is mutated again alone,
in `MutatoOutput/confirm`, and the gate fails only if it is still worse.

## Nightly only 2026-12-16
Owner decision 2026-12-16: mutation testing runs nightly over all of Domain and
Application, and not as part of `/finish-story` or `build/full-gate.sh`. This
replaces decision 2 (the gate that `/finish-story` must run) and decision 4
(changed-files mode, 25-minute limit) below. The deferred CI stub
(`mutation-gate-in-ci`) is removed because this story now holds the nightly workflow. `build/check-mutation.sh --all` is the nightly run; the default
(changed files since `master`) and `--files` stay for running it by hand. A
regression opens or updates one GitHub issue; nothing blocks a story. Defaults
taken, not yet confirmed by the owner: GitHub Actions as the host, one issue as
the report, a 3-hour cap per project and a 6-hour job cap.

## Engine changed to Mutato 2026-12-15
Owner decision 2026-12-15: use Mutato (`https://mutato.dev/`), not Stryker.NET.
Mutato took the same three files in about 3 minutes against 20 to 25, repeated
its verdicts exactly, and ran all of Application in 48 seconds. A full Domain run
did not finish in 40 minutes (its property tests dominate); with a longer cap
a full Domain and Application pass takes 82 to 97 minutes. Mutato ignores `// Stryker disable once`, so an
accepted mutant is recorded with its reason in `build/mutation-accepted.json`
(owner, option A). The Stryker sections below are the history that led here;
read "Stryker" in the Decisions and Work items as "Mutato".

## Unparked 2026-12-13 (Stryker)
Parked on 2026-12-12 because Stryker.NET 5.2.0's preview MTP runner gave
results that differ between identical runs and counted timeouts as kills.
Local trials then showed that 5.2.0 plus stryker-net PR 3695 (isolated test
sessions for static mutants, unmerged, built from commit `c8c4c4f1`) gives
repeatable verdicts on the same 22 planted mutants and a runtime in the normal
range: 21 and 18 minutes, against 46 and 50 with PR 3907. In `Teams.cs` the six
`Guid.TryParse` mutants all survive (the known test gap) and two equivalent
mutants in `ProtectedPair` survive. One of the six flipped between Timeout and
Survived once. Owner decisions 2026-12-13: un-park onto the PR 3695 build, built
by a local script (no forked package committed), and swap to the official
package when the PR is released. A timeout is never counted as a kill by
`build/mutation-result.py`. Premises, config and timings must be re-verified
(kanban rule 8).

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
2. **Enforcement:** a ratchet gate. *Superseded 2026-12-16:* it runs nightly over
   all of Domain and Application; a regression opens an issue, and each new
   surviving or uncovered mutant is killed, accepted with its reason, or accepted
   as a rise with `--accept-regression`.
3. **Trust before gating:** the gate is recorded only if WI-1 and WI-2 show that
   its results are true and repeatable. If they are not, stop and put the
   options to the owner. Do not ship a flaky gate.

4. **Run time limit: 15 minutes for a full run.** If a full run takes longer,
   `/finish-story` mutates only the files the story changed since `master`
   (whole files, checked against their baselines). Accepted gap: a changed-files
   run misses a weakened test whose code did not change, so a full run is then
   done by hand from time to time.
   *2026-12-15, owner: a full Domain run was over 27 hours, so changed-files mode
   applies. It took 21m35 for three files, so the limit for a changed-files run
   is raised to 25 minutes. Each project is mutated against its own test project
   only (owner, 2026-12-15), so a fault only the other project's tests catch
   shows as a survivor.*

5. **LADR-0003 gets a mutation-testing row** (owner approved the `docs/` change;
   it now names Mutato).
6. **Accepted mutants** (owner, 2026-12-15): a mutant that cannot change
   behaviour is listed with its reason in `build/mutation-accepted.json`, keyed
   by file, mutator, original text and replacement (not line, so edits above it
   do not break it). It leaves the file's count. An entry that matches no
   unkilled mutant fails the gate until it is removed.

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
- **WI-4 — Make it part of done.** (accepted mutants: see decision 6.) Add the gate to the full gate in the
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
*Reworded 2026-12-20 for the nightly-only decision (kanban rule 8).*
- `build/check-mutation.sh` runs on a clean copy of the tree (it restores the
  pinned Mutato from `dotnet-tools.json` first) and passes against the committed
  baseline.
- The hand-planted faults of WI-1 are listed in this story with their verdicts.
- Removing an assertion that is a mutant's only killer makes the gate fail and
  name the file and the new surviving or uncovered mutant.
- A run writes an HTML report whose path the script prints.
- The measured full-run time (82 to 97 minutes) is recorded in this story, and
  the nightly workflow caps each project and the job below GitHub's limit.
- The nightly workflow opens or updates one issue when the gate fails, and
  closes it when the gate passes. An accepted mutant needs a recorded reason.
- `build/check-mutation.sh --self-test` passes.
- The survivors of the full baseline are recorded for follow-up in the
  `test-gaps` story (branch `story/test-gaps`).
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

### 2026-12-15 — unparked on the PR 3695 build; changed-files gate built (WI-1 to WI-4)

Stryker is 5.2.0 plus stryker-net PR 3695 (commit `c8c4c4f1`), built by
`build/build-stryker.sh` into `~/.cache/soarscore-stryker` (19 s); the tool entry
is gone from `dotnet-tools.json`. Same 22 mutants, two runs each:

| Build | Time | `Teams.cs` unkilled | Repeats |
|---|---|---|---|
| 5.2.0 (earlier) | 15 to 24 min | 4, 6, 6, 9 | no |
| 5.2.0 + PR 3907 | 46, 50 min | 8 to 9, with runtime errors | no |
| 5.2.0 + PR 3695 | 21, 18 min | 8, 8 (one mutant Timeout then Survived) | yes, apart from that one |
| gate, both test projects | 22m46 | 8 (two Timeouts) | |
| gate, own test project | 21m35 | 8, all Survived | |

`Teams.cs` has six `Guid.TryParse` mutants no test notices (a real gap) and two
equivalent mutants at `first.Value.CompareTo(second.Value)`. The first full
Domain run on PR 3695 was stopped after about 27 hours with no report.

- **WI-1, WI-2:** done. A timeout counts as unkilled in `build/mutation-result.py`,
  so a mutant that flips between Timeout and Survived does not move the gate.
- **WI-3:** `build/check-mutation.sh` (changed files since `master`, or
  `--files`; `--update-baseline` and `--accept-regression` reuse the last run's
  result and refuse if the mutated files changed since) and
  `build/mutation-baseline.json`. The baseline is seeded for the three files
  measured; every other file is added when a story first touches it, so its
  existing survivors must be killed or accepted then. `--self-test` passes.
- **WI-4:** added to `build/full-gate.sh` as a last phase, to `/finish-story`,
  `AGENTS.md`, the developer skill and LADR-0003.
- **Fixed seed:** a first demonstration passed when it should have failed. A
  property test, `PhaseDrawSearchPropertyTests.The_draw_is_identical_to_the_exhaustive_search…`,
  asserts that some random input is large enough, so on an unlucky seed it fails
  whatever the code does and "kills" every mutant it covers; it killed the
  null-check mutant in `UnorderedPairs.cs` and cancelled out a new untested
  method. The gate now runs with `CsCheck_Seed` fixed (and one thread), so each
  mutant meets the same inputs every run. Two heavy property tests
  (`MultiTaskDrawPropertyTests.DrawPhase_is_deterministic…`,
  `NzF3KGliderscoreSeedPropertyTests.P6_…`) time out during coverage capture and
  are treated as covering every mutant; both statuses count as unkilled.
- **Acceptance criterion 3 shown (with new code, not a removed assertion):** an
  untested method added to `UnorderedPairs.cs` made the gate fail at 2 against a
  baseline of 1, naming `UnorderedPairs.cs:20 Survived 'x + 1' -> 'x - 1'`, with
  the HTML report path printed (run time 18m31).

### 2026-12-15 — retargeted to Mutato

Mutato 0.9.5 (preview, MIT), pinned in `dotnet-tools.json`; `build/build-stryker.sh`
and `stryker-config.json` are removed, and the gate calls `dotnet tool run mutato`
per project with `--files` for the changed files, the project's own test project,
a fixed `CsCheck_Seed`, one CsCheck thread and `--no-history`. It leaves out two
test classes: `PhaseDrawTimingTests` (timing) and `F3BSeedMinimumAndPenaltyTests`
(its undersized-group property hangs the coverage pass; Mutato excludes by class,
not by test).

| Run | Time | Result |
|---|---|---|
| Three Domain files, twice | 3m10s, 3m20s | 26 mutants; identical verdicts both times |
| Same, through the gate | 2m57s, 3m03s | `Teams.cs` 7 unkilled after one accepted mutant, `RoundingSupport.cs` 0, `UnorderedPairs.cs` 0 |
| `Auth/Actor.cs` (Application) | 28 s | 1 survivor |
| Full Application, twice | 48 s, 49 s | 1,062 mutants, 76.2%; 2 verdicts flipped between runs |
| Full Domain (2,376 mutants), twice | over 40 min both | not finished, even with four heavy property classes left out |

- **Compared with Stryker:** `Teams.cs` has the same eight unkilled mutants (six
  `Guid.TryParse`, two at `ProtectedPair`). The other Stryker survivor (a removed
  null-check statement in `UnorderedPairs.cs`) has no Mutato equivalent.
- **Re-triage of `ProtectedPair`:** `<= 0` to `< 0` is equivalent (equal ids give
  the same pair) and is accepted in `build/mutation-accepted.json`. `<= 0` to
  `> 0` is not: it makes `A` the larger id, and no test checks that `A` is the
  smaller. It stays counted and is in `kanban/in-progress/team-id-parsing-tests.md`.
- **Acceptance criterion 3 shown (new code):** an untested `count > 3` method added
  to `UnorderedPairs.cs` made the gate fail, 2 against 0, naming
  `UnorderedPairs.cs:20 NoCoverage Comparison 'count > 3' -> 'count >= 3'` and
  `'count <= 3'`, with the HTML report path printed. Reverted.
- **Self-test:** `--self-test` also checks that the recorded result is tied to the
  accepted-mutants file, and that accepted and stale entries behave as above.
- **Not shown:** the removed-assertion variant of criterion 3, and a clean-clone run
  (the first run restores Mutato from NuGet).
- **WI-5:** done. Stubs: `kanban/in-progress/team-id-parsing-tests.md` (seven
  `Teams.cs` mutants). Superseded 2026-12-20: the full baseline survivors are
  recorded in the `test-gaps` story.

### 2026-12-20 — nightly workflow, full baseline, review fixes
- **Baseline:** `build/mutation-baseline.json` seeded from the first full run:
  149 files, 809 unkilled (Domain 546, Application 255 in the latest run).
- **Nightly:** `.github/workflows/mutation-nightly.yml` runs `--all` at 03:00 NZDT,
  keeps the reports, opens or updates one issue on failure or cancellation, and
  closes it when the gate passes. Not yet run on GitHub: runner speed against the
  335-minute gate cap is unknown (a full local pass took 82 to 97 minutes on 12 cores).
- **Repeat run:** a worse file is mutated again alone and fails only if still worse.
- **Removed-assertion demo (criterion 3):** replacing the two `ActorJson.Serialize`
  assertions in `ActorJsonTests` with discards raised `ActorJson.cs` from 1 to 2
  unkilled and failed the gate, naming `ActorJson.cs:31` and `:32`. Reverted.
- **Clean copy (criterion 1):** a copy of the tree without `bin`, `obj` or reports ran
  the gate on `Auth/Actor.cs` in 21 s and passed. NuGet's cache was warm, so a
  first-ever restore is untested.
- **Code review fixes:** the nightly step now fails when the gate fails (`shell: bash`
  for `pipefail`); the issue body leaves out the file list and gives the commands to
  clear it; stale accepted entries can no longer be written into the baseline; the
  recorded result is also tied to the two test projects; the unused `files` command
  is removed.
- **Open:** nothing lowers the mutation baseline after a story kills survivors; see
  the owner question at finish.
