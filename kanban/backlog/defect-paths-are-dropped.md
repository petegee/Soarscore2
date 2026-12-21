# Story — Surface or remove the dead `Defect` paths

**Raised:** 2026-12-21 (found closing `kanban/in-progress/test-gaps.md`)

## What
Every decide function builds a `Defect(code, "$.path", message)`, and the handler then calls `Result.Failure(defect.Code, defect.Message)`, which drops the path. The `"$.name"`-style strings are therefore dead data: no client sees them and no test can observe them. The mutation gate accepts about 90 path-string mutants for this reason. Decide whether a refusal should carry its path to the client (a behaviour change, so a full-track story) or whether `Defect` should lose the field.

## Why it matters
The Organiser's client could point at the field that failed instead of only showing a message. If that is not wanted, dead data and the accepted mutants that guard it are noise that hides real survivors.

## Before starting
- Re-count the accepted path-string entries in `build/mutation-accepted.json` (kanban rule 8); the count is a snapshot.
- The choice changes the API's refusal shape, so put the options to the owner before refining.
