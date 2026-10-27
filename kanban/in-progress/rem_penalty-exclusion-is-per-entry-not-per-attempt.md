# Story — Apply single-penalty exclusion per flight attempt, not per Entry

**Raised:** 2026-10-27 (found while refining
`kanban/in-progress/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`)

**Refined:** 2026-10-27

## What

The rules that collapse simultaneous safety infractions into one penalty are
worded per **flight attempt**: `F3K.4.3` "each flight attempt may only incur a
single penalty", `F3J.2.4(c)` "for each attempt only one penalty", `NZ.7.8(q)`,
and `F3B.1.10(b)` "maximum one penalty per attempt". The engine applies
exclusion and `OncePerAttempt` accrual per **Entry**:

- A recorded `Penalty` (`src/Soarscore.Domain/Shared.cs:41`) has a scope of
  `Flight` but no flight coordinate (sequence).
- `ScoringService.GetEntryPenalties` (`ScoringService.cs:789-793`) groups every
  Flight- and Entry-scoped penalty of an Entry by infraction type only.
- `PenaltyEngine.Accrue` (`PenaltyEngine.cs:194-231`) charges a
  `OncePerAttempt` definition once per Entry, whatever its occurrence count.

In a multi-attempt task (most F3K tasks, F5K tasks, F3J), safety infractions on
two *different* attempts should cost one penalty each. Today they collapse to
one: the same infraction type twice costs 100 instead of 200, and two different
types in one exclusion group cost the larger one only. Within a single attempt
the collapse is correct.

**Users served:** Contest Director (records penalties, expects correct
deductions), Scorer (records infractions on the flight they witnessed), Pilot
(fair scoring).

## Why it matters

The Contest Director (`docs/users.md` §2) records a safety penalty on each
attempt it happened on and expects each attempt to be charged. Today a pilot
with infractions on several attempts in one task is under-penalised, which
can change places in F3K.

## Cross-reference check (house rule 2)

| Source | Check | Result |
|--------|-------|--------|
| `docs/users.md` | Contest Director needs trustworthy mid-contest interventions (§2, "penalties") | ✅ Served — this fixes a scoring correctness gap |
| `docs/users.md` | Scorer captures "one record per flight" (§3) | ✅ Aligned — Scorer already records per flight; penalty capture must match |
| NFR-1 | All class variance in class model, not core code | ✅ Fix is generic — accrual/exclusion logic stays in `PenaltyEngine` |
| NFR-2 | Additive-only extension | ✅ No class definition changes; seed JSON already uses `OncePerAttempt` |
| NFR-4 | No imposed ordering on capture | ✅ Penalties recorded per flight sequence; sequence is a label, not temporal gate |
| `docs/rules/` | F3K.4.3, F3J.2.4(c), F3B.1.10(b), NZ.7.8(q) — all state "per attempt" | ✅ Current behaviour violates these rules |
| Glossary | "Penalty ... attached to ... a particular flight" | ✅ Glossary already expects flight-level attachment; implementation is the gap |
| `deferred-decisions.md` | No conflicting settled decision | ✅ Clean |

**No new domain concept needed** — the glossary already defines Penalty as
"attached to ... a particular flight". The `Penalty` record merely lacks the
flight coordinate to honour that.

## Before starting (kanban rule 8 — re-verify premises)

- The `Penalty` record (`Shared.cs:41-71`) has `Scope` (`Flight|Entry|TaskRound|Competition`) but
  `FlightSequence` is absent. `PenaltyScope.Flight` is the only scope that
  needs it.
- `GetEntryPenalties` groups by `InfractionType` only (`GroupBy(p => p.InfractionType)`).
- `PenaltyEngine.Accrue` uses `penalty.OccurrenceCount` × points for
  `PerOccurrence`, or points once for `OncePerAttempt` — both aggregated across
  the whole Entry.
- Seed classes (F3K, F3J, F3B, F5J, F5K, NZ M/N/P/Q) all declare safety
  penalties with `accrual: "OncePerAttempt"` and `exclusionGroups:
  ["safetyInfraction"]` (or similar). The definitions are correct; the engine
  misapplies them.
- GliderScore `Scores.json` has a `Penalty` column per score row (which maps
  to an Entry), not per flight. The Fixture parity witness for per-attempt
  penalties is **absent from GliderScore** — we must define the correct
  behaviour from the rulebook, not from the tool we're replacing.

## Decisions

1. **Add `FlightSequence` to `Penalty`** — `int? FlightSequence` (nullable:
   required when `Scope == Flight`, forbidden otherwise). This records which
   attempt the infraction occurred on. The glossary entry for "Penalty" already
   states "attached to ... a particular flight"; this makes the implementation
   match.

2. **`RecordPenalty` on Entry requires `FlightSequence` for Flight-scoped
   penalties** — the decide function (`Entry.cs:705-760`) validates:
   - `Scope == Flight` → `FlightSequence` must be ≥ 1 and match an opened
     flight.
   - `Scope == Entry` → `FlightSequence` must be null.
   - Other scopes are handled on Competition aggregate (unchanged).

3. **`GetEntryPenalties` groups by `(InfractionType, FlightSequence)`** —
   `null` FlightSequence (Entry-scoped) forms its own group. This preserves
   the current Entry-scoped behaviour while splitting Flight-scoped by attempt.

4. **`PenaltyEngine.Accrue` computes `OncePerAttempt` per flight attempt** —
   when a definition has `Accrual == OncePerAttempt`, its contribution is
   `points × (number of distinct FlightSequences with that infraction type)`.
   `PerOccurrence` remains `points × total occurrences` (across all flights).

5. **Exclusion-group suppression remains per-attempt** — within each flight
   attempt, only the highest-deduction infraction in each exclusion group
   survives. Different attempts are independent: attempt 1's `safetyInfraction`
   winner and attempt 2's `safetyInfraction` winner both apply.

6. **No change to aggregate-scoped penalties** — `TaskRound`/`Competition`
   scope penalties stay on Competition aggregate, apply at final assembly
   (unchanged).

7. **Glossary and class diagram** — the "Penalty" glossary entry is already
   correct ("attached to ... a particular flight"). The class diagram
   (`docs/soaring-domain-class-diagram.md`) shows `Penalty` on Entry with
   `Scope: Flight|Entry`; add `FlightSequence` there. Both updates are part of
   this story.

8. **Existing `Penalty.TaskRound` field** — the `Penalty` record already has a
   `TaskRoundCoordinate? TaskRound` field (line 70 of `Shared.cs`) used for
   `TaskRound`/`Competition` scope penalties to record the reporting
   coordinate (F3B.1.7.b). This field is unrelated to `FlightSequence`; it
   remains unchanged and continues to serve aggregate-scoped penalties only.

## Test plan

**Test-first: yes** — this is domain behaviour (scoring, penalties,
exclusion-group semantics). Property tests and BDD scenarios are written before
implementation.

### Invariants (named, one per line)

1. **`OncePerAttemptPerFlightAttempt`** — A `OncePerAttempt` definition with
   points P charged on N distinct flight attempts yields total deduction `N × P`.
   (F3K.4.3, F3J.2.4(c), F3B.1.10(b), NZ.7.8(q))

2. **`PerOccurrenceAcrossAllFlights`** — A `PerOccurrence` definition with
   points P charged on N total occurrences (across any flights) yields total
   deduction `N × P`.

3. **`ExclusionGroupPerAttempt`** — Within a single flight attempt, only the
   infraction type with the highest accrued deduction in each exclusion group
   survives; other types in that group are suppressed. A different attempt
   re-evaluates independently.

4. **`EntryScopedPenaltyUnaffected`** — Entry-scoped penalties (no flight
   sequence) continue to accrue once per Entry (`OncePerAttempt`) or per
   occurrence (`PerOccurrence`), and participate in exclusion groups at the
   Entry level. **Flight-scoped and Entry-scoped penalties form independent
   exclusion-group scopes**: an exclusion group evaluated for a given flight
   attempt considers only Flight-scoped penalties on that attempt; Entry-scoped
   penalties are evaluated separately at the Entry level and never suppress or
   are suppressed by Flight-scoped penalties.

5. **`FlightSequenceRequiredForFlightScope`** — Recording a Flight-scoped
   penalty without a valid `FlightSequence` is refused; recording an
   Entry-scoped penalty with a `FlightSequence` is refused.

6. **`FlightSequenceMustExist`** — `FlightSequence` on a Flight-scoped penalty
   must match a flight already opened on the Entry.

7. **`NoDoubleCountAcrossScopes`** — Flight-scoped and Entry-scoped penalties
   of the same infraction type are distinct groups; both can apply (per class
   definition).

### Gherkin scenario titles (feature file:
`tests/Soarscore.Acceptance.Tests/Features/PenaltiesPerAttempt.feature`)

- **Safety infraction on two different flights in one task charges twice**
  (F3K Task A: pilot hits safety area object on flight 1 and flight 3 → 200 pts
  total)

- **Two different safety infractions on same flight collapse to highest**
  (F3K: pilot hits object and person on flight 2 → 300 pts only, not 400)

- **Two different safety infractions on different flights both charge**
  (F3K: object contact on flight 1, person contact on flight 2 → 100 + 300 =
  400 pts)

- **Entry-scoped penalty (unsigned score card) still applies once per Entry**
  (F3K `unsignedScoreCard` with `OncePerAttempt` → 1 ZeroRound per Entry)

- **PerOccurrence penalty (launch height) sums across all flights**
  (F5K launch height penalty with `PerOccurrence` → points × total occurrences)

- **Mixed scopes: Flight-scoped and Entry-scoped same infraction type both apply**
  (Hypothetical class defining both scopes for one type — both groups scored)

- **Reflight entry: penalties on original and reflight attempt both count**
  (Original entry flight 1 penalised; reflight entry flight 1 also penalised →
  both charged)

- **Penalty recorded on unopened flight sequence is refused**

- **Flight-scoped penalty without FlightSequence is refused**

## Work items

| WI | Description | Files touched |
|----|-------------|---------------|
| WI-1 | Add `FlightSequence` to `Penalty` record; update `PenaltyScope` validation logic | `src/Soarscore.Domain/Shared.cs` |
| WI-2 | Update `Entry.RecordPenalty` decide function to require/validate `FlightSequence` for Flight scope | `src/Soarscore.Domain/Entries/Entry.cs` |
| WI-3 | Update `GetEntryPenalties` to group by `(InfractionType, FlightSequence)` | `src/Soarscore.Domain/Scoring/ScoringService.cs` |
| WI-4 | Update `PenaltyEngine.Accrue` to compute `OncePerAttempt` per distinct `FlightSequence` | `src/Soarscore.Domain/Scoring/PenaltyEngine.cs` |
| WI-5 | Update `PenaltyEngine.ResolveExclusion` to evaluate per `(InfractionType, FlightSequence)` group | `src/Soarscore.Domain/Scoring/PenaltyEngine.cs` |
| WI-6 | Update class diagram (`docs/soaring-domain-class-diagram.md`) to show `FlightSequence` on Penalty | `docs/soaring-domain-class-diagram.md` |
| WI-7 | Update glossary "Penalty" entry if needed (already correct — verify only) | `docs/soaring-domain-glossary.md` (verify) |
| WI-8 | Property tests for invariants 1–7 (CsCheck) | `tests/Soarscore.Domain.Tests/Scoring/PenaltyEngineTests.cs` |
| WI-9 | BDD scenarios (Reqnroll) for the 9 Gherkin titles | `tests/Soarscore.Acceptance.Tests/Features/PenaltiesPerAttempt.feature` + steps |
| WI-10 | Update `tools/Soarscore.SeedData` to include `FlightSequence` in any test penalty data (if any) | `tools/Soarscore.SeedData/` (verify) |

## Acceptance criteria

| # | Criterion | Verified by |
|---|-----------|-------------|
| AC-1 | F3K Task A: safetyAreaObjectContact on flight 1 and flight 3 → 200 pts total | BDD scenario "Safety infraction on two different flights..." |
| AC-2 | F3K: safetyAreaObjectContact + safetyAreaPersonContact on same flight → 300 pts (highest only) | BDD scenario "Two different safety infractions on same flight..." |
| AC-3 | F3K: safetyAreaObjectContact on flight 1, safetyAreaPersonContact on flight 2 → 400 pts | BDD scenario "Two different safety infractions on different flights..." |
| AC-4 | F3K `unsignedScoreCard` (Entry-scoped, OncePerAttempt) → 1 ZeroRound per Entry | BDD scenario "Entry-scoped penalty still applies once per Entry" |
| AC-5 | F5K launch height penalty (PerOccurrence) → points × total occurrences across flights | BDD scenario "PerOccurrence penalty sums across all flights" |
| AC-6 | Flight-scoped penalty recorded without FlightSequence → 400 error | BDD scenario "Flight-scoped penalty without FlightSequence is refused" |
| AC-7 | Flight-scoped penalty on unopened FlightSequence → 400 error | BDD scenario "Penalty recorded on unopened flight sequence is refused" |
| AC-8 | All existing Domain/Application/Infrastructure/Acceptance tests pass on PostgreSQL and SQLite | `dotnet test` (both stores) |
| AC-9 | Glossary "Penalty" entry and class diagram reflect `FlightSequence` on Flight-scoped penalties | Automated check: `build/check-docs-updated.sh` verifies `FlightSequence` appears in both files |
| AC-10 | No regression in aggregate-scoped (TaskRound/Competition) penalty behaviour | Existing penalty acceptance tests |

---

**Owner question:** The story assumes `FlightSequence` (the Scorer's launch label on each `Flight` record) is the correct coordinate for a Flight-scoped penalty. The rules speak of "each attempt" / "per attempt" — the Scorer's sequence number is the observable label for that attempt. Is there any case where a Flight-scoped penalty should attach to something *other* than the Scorer's launch label (e.g. "the first flight", "the last flight")? If the rules ever reference a different coordinate, the class model already handles that via `FlightSelector` at scoring time — the penalty records *where it was observed* (the Scorer's sequence), and scoring selects which flight(s) count. **Confirm this interpretation is correct.**
