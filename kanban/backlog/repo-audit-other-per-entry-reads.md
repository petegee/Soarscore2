# Story — Batch the remaining per-entry stream reads

**Raised:** 2026-12-08 (split from `kanban/in-progress/repo-audit-read-and-body-cap.md`, which batches only `EntryCollector`)

## What
Five other places read a competition's entries one stream at a time: `GetTaskRoundEntries.cs:72`, `TaskRoundRecording.Loader.cs:18`, `GetCompetitionEventLog.cs:126`, `GetCompetitionPenalties.cs:67` and `OpenEntry.Guard.cs:82`. Once `IEventStore.ReadStreamsAsync` exists, move them onto it.

## Why it matters
Contest Director and Scorer: the task-round, penalties and event-log pages, and opening an entry, slow with field size just as the leaderboard did.

## Before starting
- Depends on `kanban/in-progress/repo-audit-read-and-body-cap.md` landing `ReadStreamsAsync`.
- Re-verify each `file:line` (rule 8); `GetTaskRoundEntries` and `TaskRoundRecording.Loader` have the same loop shape and may share one helper.
