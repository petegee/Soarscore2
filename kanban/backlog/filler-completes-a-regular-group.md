# Story stub - A filler flight completes a regular group

**Raised:** 2026-11-24 (owner: pilots routinely fly as "dummies" so a lone pilot has
someone to normalise against, especially in NZ, and the system has to deal with it;
found while reviewing NZ master comp 118, `kanban/blocked/f3b-ni-round-2-2023-parallel-run.md`)

## What

Let a pilot who has already flown the task fly again in a regular group as a **filler**, so
a group that would otherwise hold one pilot is complete. The filler's extra flight is
normalised inside the host group like any other, but it never lowers the filler's own
score: it counts as the **better of** the filler's attempts, and the host group's lone
pilot normalises against it. The replay of such GliderScore data must express this
instead of refusing the group.

## Why it matters

The Contest Director and Scorer (`docs/users.md`) need a group of one never to block a
contest, and the Organiser needs the results to match what GliderScore printed.

Worked example (NZ master comp 118, F3B NI Round 2, Distance round 3): eleven pilots
make five pairs and one pilot over. Group 6 is pilot 77 (Joe) alone. Pilot 102 (Steve),
who already flew Distance in round 2 (17 legs, 850) and in round 3 group 1, flies again
as the dummy: 77 flies 16 legs and normalises to 1000 against Steve's 7 legs (437.5).
Steve's 7 legs score him nothing: GliderScore keeps his better 850. Without a way to
express this, Soarscore draws group 6 as pilot 77 alone (below the two-pilot floor) and
cannot score his round, and F3B `F3B.1.8 c` annuls a group result when only one
competitor has a valid result, which is why the club flies a dummy.

## Before starting

Facts and open questions; re-verify (rule 8).

- **The model already has the idea.** `ReflightRole.Filler` (`Entry.cs`,
  `docs/aggregate-roots.md` "fillers drawn in to make up the group") takes the better
  of its two attempts, but only inside a **reflight group** (`ReflightGroups.cs`,
  `reflight-groups`). Nothing lets a filler complete a **regular** group, and the draw
  rejects a pilot twice in one round (`competitorRepeated`).
- **How GliderScore stores it:** the filler's row sits in the host group with
  `OriginalRoundNo` of the round it is a second flight for (Steve: round 3 group 6,
  `OriginalRoundNo` 2), so GliderScore's best-per-original-round collapse keeps his 850.
  The replay driver reads any row with `OriginalRoundNo` different from `RoundNo` as an
  entitled make-up, which `openEntry.reflightDestinationTaken` refuses when the pilot
  also flew that round.
- **Open for the owner:**
  1. Is a filler flight in a regular group always non-counting (better-of), or can a
     Contest Director rule otherwise? What do the classes' rules say (the F3/F5
     re-flight text covers fillers only for re-flight groups)?
  2. Is "filler" the right word for the club's "dummy", or does the glossary need a new
     term? (`docs/soaring-domain-glossary.md` carries no entry for filler; AGENTS.md
     says a new concept is put to the owner.)
  3. Should the draw count a filler toward the group-size floor, or should a group of
     one be allowed when a filler is recorded?
- **Unblocks** `kanban/blocked/f3b-ni-round-2-2023-parallel-run.md` (comp 118) and may
  help NZ master comp 49's round 1 Distance group 6, where pilot 95 flew beside pilot 82.
- Probable track: **full** (engine and model change). Needs `/product-owner` refinement
  with the owner before anything starts.
