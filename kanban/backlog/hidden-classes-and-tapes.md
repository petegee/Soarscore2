# Story stub - Hide selected competition classes and tapes from the API

**Raised:** 2026-11-24 (owner: make some competition classes and tapes not publicly
visible, with a flag, and have the app filter them out of API results)

## What

Add a flag to a competition class definition and to a tape that marks it hidden, and make
the read side leave hidden ones out of the list and lookup results (`/class-definitions`,
`/class-definition`, `/tapes`, `/tape`), so a hidden class or tape does not show in pickers
and cannot be chosen by a normal user. Hidden is not deleted: seeding, replay, existing
competitions that already use the class or tape, and the content hash keep working.

## Why it matters

The seed corpus carries classes and tapes that exist to prove the model against real
contests (for example the club's hybrid landing tape for NZ F3J 2020, which only that
one competition's data can use). An Organiser picking a class or declaring a tape sees
every one of them. Example: the new hybrid tape (3-15 m whole-metre marks beside the 100-91
points marks) would appear in the tape list next to the standard F3J tape, and an Organiser
who picked it by mistake would get a scale that does not match their tape measure. Serves the
Organiser (`docs/users.md`).

## Open questions (owner)

- **Which things are "competition types"?** Competition class definitions (the seed JSON),
  not competitions themselves. Confirm.
- **Where does the flag live?** In the class definition and tape JSON (so it travels with the
  seed and the content hash includes it), or beside them in the catalogue. A new field in the
  class model is a domain concept, so it needs approval (`AGENTS.md`: no new concept without the
  owner) and a glossary entry.
- **Who may still see hidden ones?** No one through the API, or Organisers by an explicit
  `includeHidden` query? Replay and seed tooling read the catalogue directly.
- **What happens to an existing competition on a class or tape that is later hidden?** Proposed:
  it keeps working and shows its class normally; only discovery is filtered.
- **Which ones start hidden?** Not decided here.

## Before starting

- Read the class catalogue and tape catalogue read paths (`Queries.cs`, `FindClassDefinitions`,
  `FindTapes`, `TapeView`, `TapeCatalogueLoader`) and `docs/soaring-domain-glossary.md`.
- Check the tape count constant and the seed-drift check, which pin the catalogue.
- Probable track: **full** if the flag becomes a field of the class model (domain behaviour),
  otherwise **standard**; the Product Owner decides at refinement.
