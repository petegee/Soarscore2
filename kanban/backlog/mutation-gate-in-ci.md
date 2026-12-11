# Story — Run the mutation gate in CI

**Raised:** 2026-12-11 (owner deferred it from the Stryker story)

## What
Run `build/check-mutation.sh` in `.github/workflows/build-and-test.yml`, publish
its HTML report as an artifact, and make `deploy` depend on it.

## Why it matters
A hand-run gate only protects scoring, draw and capture rules when someone
remembers to run it.

## Before starting
- Depends on `kanban/in-progress/mutation-testing-with-stryker.md`.
- Use its measured run time and repeatability to decide whether every push can
  carry the run, or whether it needs a schedule or changed files only.
