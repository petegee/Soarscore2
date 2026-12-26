# Story stub — Refuse to draw a field of one pilot

**Raised:** 2026-12-26 (plan audit of `kanban/completed/f3k-group-minimum-warns.md`)

## What
A draw whose eligible field is a single pilot is refused for every group-scored class,
whatever the hardness of the class minimum.

## Why it matters
The **Contest Director** (`docs/users.md`) can already not ask for groups of one, nor
prescribe one. But where the class minimum only warns, a field of one still draws. Worked
example: five pilots register, four withdraw, and Sam is drawn alone with a warning. Sam
has nobody to be scored against, so wins every round by default.

## Before starting
- Re-verify: `Competition.ResolveShapingSize` warns `drawPhase.fieldTooSmall` under
  `MinEnforcement.Should` for any field below the minimum, one included. F3B, F3J, F5J,
  the F3K classes and NZ E-RES are the classes to check.
- Ask the owner about classes scored individually (NZ Class N and P), where a lone pilot
  can still post a score, and about a lone pilot completed by dummies.
- The rule must be generic: no class named in `src/`.
