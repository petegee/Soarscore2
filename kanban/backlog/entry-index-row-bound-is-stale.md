# Story — Correct the stale entry_index row bound

**Raised:** 2026-12-09 (architect review of `kanban/completed/repo-audit-read-and-body-cap.md`)

## What
LADR-0001 §3 and `AGENTS.md` say `entry_index` holds at most 640 rows per competition. The stated scale (65 pilots × 16 rounds) is 1,040 rows, and the 63 × 14 corpus fixture is 882, which already passes. Correct the bound to about 1,040 in both places.

## Why it matters
Organiser and developers size reads and indexes from this figure; a bound the largest fixture exceeds misleads anyone reasoning about load.

## Before starting
- Docs change: ask the owner first (house rule 4). Check whether any code or test asserts 640 (rule 8).
