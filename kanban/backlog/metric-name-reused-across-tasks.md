# Story — Decide what a metric name means when two tasks reuse it

**Raised:** 2026-12-21 (found closing `kanban/completed/test-gaps.md`)

## What
`InstrumentSetCheck` finds a metric by name and takes the first match when a class declares the same name in more than one task. Nothing in class-definition validation says whether two tasks may reuse a name with a different kind or unit. Decide: either validation refuses a class that reuses a name with a different definition, or the first-wins lookup becomes a stated rule with a test.

## Why it matters
A class author (the Organiser, via seed data or ingestion) could declare `launchHeight` as a number in Task A and a time in Task B. The instrument check would silently use Task A's definition for Task B, and a mutation that picks the last match survives because no test pins the order.

## Before starting
Check the glossary and `ClassDefinitionValidation` for any rule on metric names across tasks. Needs an owner decision between the two options above before any code; refuse-in-validation is a full-track change, a pinning test alone is tests-only.
