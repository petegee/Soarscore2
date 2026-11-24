# Story — Gate code complexity deterministically

**Started:** 2026-11-24

**Raised:** 2026-11-24 (CodeScene study on code quality and agent token cost; "what more can we run?")

## What
Make "this change did not make the code harder to read" a failing check, not a
review opinion. Three parts, all deterministic static analysis:

1. **Absolute caps on the Roslyn complexity rules we already ship.** Set each
   threshold explicitly and raise the rule to `warning` in `.editorconfig`. The
   numbers live in `SonarLint.xml` for the Sonar rules and `CodeMetricsConfig.txt`
   for the CA rules (neither reads a number from `.editorconfig`), both registered
   as `AdditionalFiles` in `Directory.Build.props`: cognitive complexity (S3776),
   expression complexity (S1067), nesting depth (S134), parameter count (S107),
   file length (S104), cyclomatic complexity (CA1502), maintainability index
   (CA1505), class coupling (CA1506).
2. **A per-file metrics ratchet.** Run a small in-repo Roslyn tool (syntax only;
   `Microsoft.CodeAnalysis.Metrics` ships only a Windows .NET Framework
   `Metrics.exe`) over the solution (excluding `tests/`), record per file the
   cyclomatic complexity of its
   worst method and its lines of code in a baseline JSON beside
   `build/inspection-baseline.json`, and fail when any file's numbers rise above
   its baseline. This catches slow drift that stays under the absolute caps.
3. **A duplicate-code run** (PMD CPD; the installed ReSharper tool has no
   dupfinder) in the same gate, ratcheted per file like the inspections.

Both gates run once at `/finish-story` and in CI, beside
`build/check-inspections.sh`; they are not added to the pre-commit hook.

Out of scope: splitting the over-limit methods and promoting `MA0051` to
`warning` (own story, see below); evaluating CodeScene (commercial, deferred).

## Why it matters
Serves the owner as maintainer and every agent working this repo; no contest-day
user (`docs/users.md`: Organiser, Contest Director, Scorer, Pilot) sees any
change. `AGENTS.md` already makes static analysis "a gate, not advice";
complexity is the gap. The CodeScene study (465 agent-authored PRs; observational
and vendor-authored) found Complex Method and Complex Conditional predicted agent
token cost, while duplication did not. Without a gate, each change can quietly
make a file harder for the next agent to edit.

## Before starting
- **Re-verify (rule 8):** `kanban/tech-debt.md` says 19 methods exceed the `MA0051`
  limit; `build/inspection-baseline.json` lists 20 (`Competition.cs` 5,
  `ScoringService.cs` 2; the missing one is `Commands.cs`). No S3776, S1067,
  S134, S107, S104 or CA15xx setting exists in `.editorconfig` today, so each is
  at its analyser default or off. `AnalysisMode=All` probably already enforces
  CA1502, CA1505 and CA1506, and Sonar's defaults probably cover S3776 and S107;
  if so today's code passes them. WI-1 confirms rather than assumes.
- **Corrections from the 2026-11-24 plan audit:** the tool manifest is
  `dotnet-tools.json` at the repo root (not `.config/`); CI runs on `master`;
  `global.json` pins no SDK (CI uses `10.0.x`), so the determinism check runs
  locally and on CI. Any new package must be build-only (`PrivateAssets=all`)
  with a version in `Directory.Packages.props`.
- **Day-one tension (resolved 2026-11-24: owner confirmed the proposed resolution).** The owner chose absolute caps, and
  chose to split the method-splitting into its own story. If a cap is set at the
  analyser default and existing code already exceeds it, the build fails and
  nothing can merge. **Proposed resolution:** WI-1 measures first; each cap is the
  tightest value today's code passes (no suppressions), and any rule whose
  analyser default would have offenders gets a `kanban/tech-debt.md` item listing
  them, plus the cap tightened in the story that fixes them.
- **Tests are exempt** from the new rules (`MA0051` is already declined in
  `tests/`, decided 2026-10-21): BDD scenarios and fixtures are naturally long.
  `tools/Soarscore.SeedData` (long, data-shaped C#) is a question for WI-2 to
  answer from the measurements: exempt it deliberately, or cap it deliberately.
- **Over-splitting risk.** Hard caps can push agents to chop a long method into
  poorly named fragments that score better and read worse. The code-reviewer's
  judgment in `/finish-story` is the backstop.

## Decisions (owner, 2026-11-24)
**Track:** standard — gate wiring only; no `src/` behaviour changes.

1. Absolute caps on day one for the Roslyn rules (see tension above).
2. Method-splitting and the `MA0051` promotion are a separate story
   (`kanban/in-progress/split-over-long-methods.md`).
3. The duplicate-code run is in this story; CodeScene is not.
4. Plan audit 2026-11-24, owner answers: duplication runs on **PMD CPD**
   (`dotnet jb dupfinder` does not exist); if the
   `Microsoft.CodeAnalysis.Metrics` spike in WI-1 cannot give byte-identical
   output on Linux, **stop and ask the owner** before choosing a fallback.
5. Plan re-audit 2026-11-24, owner answers: `Microsoft.CodeAnalysis.Metrics`
   cannot report cognitive complexity, so the ratchet measures **cyclomatic
   complexity** of each file's worst method, plus file lines of code. This
   replaces the earlier cognitive-complexity choice. Cognitive complexity stays
   an absolute cap through S3776 only. Cyclomatic counts paths and ignores
   nesting, so it tracks the study's Complex Method smell less closely.
6. WI-1 spike result, owner answer 2026-11-24: `Microsoft.CodeAnalysis.Metrics`
   5.6.0 restores but cannot run on Linux (`Metrics.exe` is a Windows .NET
   Framework 4.7.2 executable; no Mono). The ratchet is computed by a **small
   in-repo net10.0 Roslyn tool** that parses syntax only and counts cyclomatic
   complexity per method and lines per file. This replaces
   `Microsoft.CodeAnalysis.Metrics` in WI-1 and WI-3. The tool's counting rule
   is settled in WI-3, and the repository-map line it needs in `AGENTS.md` is
   proposed to the owner first (house rule 7).

## Test plan
- **Invariants** (for the per-file ratchet comparison; whole tree, `tests/`
  excluded):
  - A file whose worst-method cyclomatic complexity or lines of code is above
    its baseline fails the gate; equal or lower passes.
  - The ratchet passes a file not in the baseline (the build's caps are its only
    check), and `--update-baseline` adds it at its current values.
  - A baseline entry with no file is ignored, and dropped on update.
  - `--update-baseline` sets each recorded value to the lower of its baseline and
    its current value, so it never raises one; a value still above its baseline
    keeps failing the gate.
  - `--accept-regression <file>` is the only way to raise a value: it sets that
    file's values to their current measurements.
  - Files under `tests/` are never measured.
- **Invariants** (for the duplicate-code ratchet; same rules, per file, over
  "duplicated-block occurrences in this file"):
  - A file with more duplicated-block occurrences than its baseline fails; equal
    or fewer passes.
  - A file not in the baseline passes, and `--update-baseline` adds it.
  - A baseline entry with no file is ignored, and dropped on update.
  - `--update-baseline` sets each recorded value to the lower of its baseline and
    its current value; `--accept-regression <file>` is the only way to raise one,
    setting that file's value to its current count.
  - Files under `tests/` are excluded.
- **Scenarios:** none. No user-facing behaviour, so no feature file. The
  comparison logic of both ratchets is checked by a script self-test over
  synthetic result files kept with the gate scripts. Byte-identical output on
  two runs is proved by the WI-1 spike plus one check on CI, not by the
  self-test.

## Work items
- **WI-1** Spike done (decision 6): `Microsoft.CodeAnalysis.Metrics` cannot run
  on Linux. Replace it with the in-repo Roslyn tool and show two runs of it give
  byte-identical output. Then measure: build with each rule enabled at its default and at
  candidate caps; record the counts. Choose each cap per the resolution above.
- **WI-2** Set severities in `.editorconfig`, Sonar thresholds in
  `SonarLint.xml` and CA thresholds in `CodeMetricsConfig.txt`, registering both
  files as `AdditionalFiles` in `Directory.Build.props`; add the
  `[tests/**.cs]` `severity = none` entries for the new rules; decide
  `tools/Soarscore.SeedData` (exempt or capped) from the measurements; add
  tech-debt items for any offenders (and add `Commands.cs` to the `MA0051`
  count, which lists 19 against the baseline's 20).
- **WI-3** Per-file metrics script and baseline, with the self-test for the
  invariants above. Settle in this item, before writing the self-test: the
  script name, the baseline path, the `--update-baseline` and
  `--accept-regression <file>` flags, exit codes (0 pass, non-zero fail), which
  line count is used, how a member is assigned to a file (by its source
  location), the cyclomatic counting rule (decision points the tool counts),
  and the format of the result file the comparison reads. The tool is a project
  of its own (place and name settled here, outside `src/`); it must not leak
  into the layer rules in `Soarscore.Architecture.Tests`.
- **WI-4** PMD CPD duplicate-code run (C# language) with its own per-file
  baseline in the same gate. Pin a PMD version that the gate script downloads
  and verifies by checksum (PMD is Java, so it cannot go in
  `dotnet-tools.json`); settle the minimum token count; exclude `tests/`
  (fixtures repeat by design); the per-file number is duplicated-block
  occurrences in that file; cover the ratchet with the self-test.
- **WI-5** Add the new gates to the `finish-story` skill's gate list (beside
  `build/check-inspections.sh`), to the CI `inspections` job or a parallel job,
  and to the slow-checks list at `.claude/skills/developer/SKILL.md` (so
  developers know they are left out of the fast loop). If a separate CI job is
  used, add it to the `deploy` job's `needs:` list, otherwise a push to `master`
  that breaks a ratchet still deploys. The pre-commit hook is not touched. Any
  change to the "work is not done until" line in `AGENTS.md` is proposed to the
  owner first.

## Acceptance criteria
- `dotnet build` fails when non-test code breaks any configured cap.
- The metrics script (name settled in WI-3) exits non-zero when a file's
  worst-method cyclomatic complexity or lines of code is above its baseline, and
  zero on the committed tree.
- The PMD CPD run exits non-zero when a file's duplicated-block occurrences
  exceed its baseline, and zero on the committed tree.
- CI fails a PR that breaks the metrics or duplication ratchet.
- `dotnet format --verify-no-changes`, the tests and the existing
  `build/check-inspections.sh` still pass.
