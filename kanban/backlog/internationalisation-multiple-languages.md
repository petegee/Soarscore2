# Story — Internationalisation: multiple languages

**Status:** Backlog · **Raised:** 2026-10-22 (owner request — "a key feature")

## What

Let Soarscore be used in more than one human language. Pilots, organisers and
timekeepers see — and, where it matters, enter — text in their own language:
labels, messages, validation errors, results and score sheets, dates, numbers
and times.

The weight is on the presentation side (UI / reports), but the engine has to
hand the presentation side something translatable rather than English prose.
The shape of that seam is the main thing to decide, not the translation itself.

## Why it matters

FAI classes are international: a competition run in NZ can have overseas
pilots, and the rule sources are English-only today. A club tool that only
speaks English narrows who can use it at a contest and who can read its
results. Retro-fitting localisation after UI and message text have
proliferated is much more expensive than fixing the seam while the product is
green-field (no users, no data to migrate).

## Before starting

- **Resolve the headless conflict first.** `docs/high-level-architecture.md`
  ("Headless") says the system "must not offer a UI or alternative
  interaction", and no UI project exists in `src/`. The premise that this is
  mostly a UI story contradicts that. Either a UI is a separate client of the
  API (the architecture doc then needs an owner-approved edit — house rules 3
  and 4), or this story is narrower: API/engine contract plus localised report
  output. Ask the owner which before planning. Do not edit the doc unasked.
- **Engine seam.** `Result<T>` failures and `Defect` carry a stable `Code`, a
  `Path` and an English `Message` (`src/Soarscore.Domain/Result.cs`). `Code` is
  already the right translation key; decide whether `Message` stays as an
  English fallback/diagnostic and whether API errors add structured arguments
  (so a client can interpolate). Domain must stay BCL-only and culture-free.
- **Class-model text.** Competition Class names, task names, metric and
  penalty labels live in the data-driven class definitions
  (`tools/Soarscore.SeedData/`). The core-system law applies: localised labels
  belong in the class definition's data, never in code that branches on a
  class. Decide how a definition carries per-language labels and what the
  fallback is.
- **User content is not translated.** Pilot names, club names, competition
  names are entered as typed. Check they round-trip non-ASCII text through both
  stores (Postgres and SQLite) and sort/compare sensibly.
- **Culture handling.** The recent MA0076 commit made production string
  interpolation culture-invariant; keep that — stored values, event payloads,
  JSON and scoring arithmetic stay invariant. Localised formatting of numbers,
  dates and flight times (`mm:ss`, decimal comma) happens only at the
  presentation edge. Decide where the caller's language is conveyed
  (`Accept-Language`, a per-user preference, per-competition default).
- **Rules corpus.** `docs/rules/` is read-only and English; this story must not
  edit it. Rule *text* shown to users is out of scope unless the owner says
  otherwise — decide whether rule citations (`F3J 5.3.1`, `NZ.7.4(d)(iii)`)
  stay untranslated identifiers.
- **Property-based testing candidate** (to settle in planning): every `Code`
  the engine can emit has a message in every shipped language (no missing keys),
  and localised formatting round-trips — formatting then parsing a number or
  flight time in any supported culture recovers the invariant value.
- **Cross-check (house rule 2)** done at raising: nothing in `docs/users.md` or
  `docs/non-functional-requirements.md` mentions language or localisation, so
  there is no contradiction beyond the headless point above. If this lands, it
  likely wants a new NFR (and possibly a user need in `users.md`) — propose
  both to the owner rather than adding them.
- No glossary or domain-model change expected. If a "language" or "locale"
  concept looks necessary on a competition or person, stop and surface it —
  the glossary is closed to new concepts without approval.
- Pick the initial language set and who supplies translations with the owner;
  that is a product decision, not an engineering default.
