# Story — Own the restored penalty declaration-order tie-break and finish proving it

**Started:** 2026-10-30
**Raised:** 2026-10-28 (found while running the gate on
`rem_protect-scoring-team-test-coverage-gaps`, in flight in its story worktree)
**Refined:** 2026-10-30 (premises re-verified against master tip; scope
redefined — the fix itself is already on master, see Decisions D1)

## What

Owner decision D1 of `kanban/completed/rem_equal-penalties-in-an-exclusion-group-both-deducted.md`
(2026-10-27): among penalty contributions tied at an exclusion group's largest,
exactly one survives — the earlier-declared definition. Master's per-attempt
rewrite (`4c1eb60`, WI-4/WI-5 of
`kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md`)
accidentally dropped it: equal contributions stopped suppressing each other,
so two equal 100-point safety penalties in one flight attempt deducted 200
instead of 100 (`F3K.4.3` "each flight attempt may only incur a single
penalty").

The restoration is **already on master and must not be redone or reverted**:

- `839d5bc` (green commit of
  `kanban/completed/rem_protect-scoring-team-test-coverage-gaps`, 2026-10-28)
  restored it in `src/Soarscore.Domain/Scoring/PenaltyEngine.cs` (+49/−9 — the
  "58-line change" in that story's close-out is 49 added + 9 removed): the
  header note, `BuildDeclarationOrder` (`PenaltyEngine.cs:394`) and per-group
  winner selection by declaration order (`:353-362`), wired into both pipeline
  stages (`:96-97` raw, `:173-174` aggregate). That story is tests-only by its
  own D7, so the `src/` change was a deviation flagged to the owner, who chose
  (2026-10-28, Option A) to give the restoration its own story.
- The EX-1…EX-5 properties the rewrite had deleted together with the tie-break
  were re-landed in `b8bc1f2` (red phase of
  `kanban/completed/rem_penalty-cross-group-dominance-under-deducts.md`),
  ported to the per-attempt `RecordedPenalty(type, FlightSequence,
  OccurrenceCount)` shape.

So this story is the **audit trail the owner asked for**, plus the one piece
of proof still missing:

**Gap found at refinement (2026-10-30).** In the per-attempt arm (non-null
`FlightSequence`) the tie-break has no engine-level test. The generators in
`tests/Soarscore.Domain.Tests/Scoring/PenaltyPerAttemptPropertyTests.cs` cannot
produce a tie (the `safety` group pairs `obj` 100 with `person` 300; the
pure-deduct vocabulary is ungrouped), and the restored EX-1…EX-5 all record
with `null` sequences (Entry-scoped arm). The behaviour is still guarded
end-to-end by the BDD scenario — a fresh mutant run on master tip (2026-10-30:
tied members made to all survive, the exact `4c1eb60` bug shape) failed the
scenario 1/1 and 3 of 7 EX properties — but one rewrite already dropped this
behaviour silently, so the per-attempt arm deserves its own engine-level pin.

## Why it matters

The Contest Director and Scorer (`docs/users.md` §2, §3) need rule-correct
deductions: a pilot with two equal safety infractions in one attempt must lose
100, not 200 — that changes totals and can change places in F3K and four other
seed classes. Without this story the restoration lives only inside an
unrelated test-coverage story's commit, and the next engine rewrite can drop
it again with the same silent result.

## Cross-reference check (house rule 2, 2026-10-30)

| Source | Check | Result |
|---|---|---|
| `docs/users.md` | Contest Director records penalties and expects rule-correct deductions (§2); Scorer (§3) | ✅ Served — same need as the equal-penalties story |
| NFR-1 / NFR-2 | Tie-break is generic exclusion-group semantics; no class vocabulary in the core | ✅ |
| NFR-4 | No new gate on score capture | ✅ Verification and tests only |
| `docs/rules/` | `F3K.4.3`, `F3J.2.4 c`, `NZ.7.8(q)`, `F3F.1.10` — vetted in the equal-penalties story; no new rule engagement | ✅ |
| Glossary | No new concept; "exclusion group" is already the class's term | ✅ |
| `kanban/deferred-decisions.md` §Annulments and penalties | Two entries (TaskRound coordinate reader; direction-blind deduction) — neither engaged | ✅ Clean |
| `kanban/tech-debt.md` | No tie-break item to reconcile | ✅ Clean |

## Decisions (owner, 2026-10-30)

**Track: tests-only** — the `src/` restoration already exists on master and
must not be touched; the work is verification evidence plus hardening tests
written against the existing engine.

- **D1 — The `src/` restoration is not redone.** It is present on master tip
  (verified 2026-10-30); this story neither reverts nor rewrites it. If
  verification ever finds the tie-break missing, stop: the fix becomes a new
  **full**-track story (tests-only rule), not a quiet `src/` change here.
- **D2 — The per-attempt tie gap is closed inside this story.** Found at
  refinement 2026-10-30 (see What); pinning the restored behaviour in the
  shape it now lives in (per flight attempt) is part of proving it, so it is a
  work item here rather than a separate stub.
- **D3 — Evidence lives in the close-out, not in code comments or `docs/`.**
  The `PenaltyEngine.cs` header already names the tie-break and its source
  decision; no comment or doc edits in this story.

## Test plan

**Invariants** (engine-level property/example tests; continue the EX-… naming
of the restored tie-fix properties):

- **EX-6 Same-attempt tie deducts once** — within a single flight sequence,
  definitions tied at a group's largest contribution yield a deduction equal
  to that contribution, never the sum (mirror of EX-1/EX-2 in the per-attempt
  arm; the winner's identity is not externally visible — equal-penalties
  correction — so the assertion is on the deduction total).
- **EX-7 Tie-break is per attempt** — the same tie pair recorded on two
  different flight sequences deducts the tied contribution once per sequence;
  the tie-break must not collapse scopes.
- **Generator coverage** — the extended generator actually produces ties on
  non-null sequences (Classify-style gate, mirroring `EX1b_Classify`).

**Existing guards to keep green (no edits):** EX-1, EX-1b, `EX1b_Classify`,
EX-2, EX-3, EX-4, EX-5 (`PenaltyEnginePropertyTests.cs`); scenario "Two equal
safety penalties in one attempt deduct only once"
(`tests/Soarscore.Acceptance.Tests/Features/ScoringACompetition.feature:82`).

**Scenarios:** the feature-file scenario above; run on both stores at the
gate (acceptance-suite convention).

## Work items

- **WI-1** Add per-attempt tie coverage: extend the tie-capable vocabulary
  with sequence-aware records (reuse `TieFixDefinitions` in
  `PenaltyEnginePropertyTests.cs` by widening its access, or mirror the small
  vocabulary locally — dev's choice) and add the EX-6 example/property, the
  EX-7 property and the generator-coverage check. Do not modify existing
  tests.
- **WI-2** Prove the new tests non-vacuous: apply the tie-break mutant (tied
  members all survive — the `4c1eb60` bug shape, reproduced on master tip
  2026-10-30), watch EX-6/EX-7 and the BDD scenario fail for the right reason
  (over-deduction on a tie), then restore the tree (`git checkout --`) and
  verify it is clean.
- **WI-3** Record the audit trail in the close-out: provenance (dropped in
  `4c1eb60`; `src/` restored in `839d5bc` +49/−9; EX properties re-landed in
  `b8bc1f2`), verification runs with dates, and the WI-2 mutant results.

## Acceptance criteria

1. Scenario "Two equal safety penalties in one attempt deduct only once"
   passes on master on both stores.
2. EX-1…EX-5 and `EX1b_Classify` pass unchanged (7/7 recorded 2026-10-30).
3. EX-6, EX-7 and the generator-coverage check pass, and fail under the WI-2
   mutant; the working tree is clean afterwards.
4. No changes in `src/`, `tools/Soarscore.SeedData/` or `docs/`.
5. The story is moved to `completed/` with the close-out recording provenance
   and evidence — this file is the audit trail the owner asked for.

## Before starting (kanban rule 8) — re-verified 2026-10-30 on master tip

- [x] Restoration present on master: `BuildDeclarationOrder`
      (`PenaltyEngine.cs:394`), winner selection by declaration order
      (`:353-362`), wired at both stages (`:96-97`, `:173-174`).
- [x] Scenario citation fresh: `ScoringACompetition.feature:82`, exact title
      match.
- [x] The scenario is a real tie case: `tools/Soarscore.SeedData/SeedF3K.cs:293-295`
      — `safetyAreaObjectContact` and `personContactOutsideSafetyArea` both
      100 points in the `safetyInfraction` group (`:403`).
- [x] BDD scenario green on master (default store, 2026-10-30, 1/1); EX-1…EX-5
      + `EX1b_Classify` green (7/7, 2026-10-30).
- [x] EX properties re-landed on master via `b8bc1f2` (cross-group-dominance
      story red phase) — with `null` sequences only; this is the per-attempt
      tie gap behind WI-1.
- [x] Mutant reproduced on master tip (2026-10-30): tied members made to all
      survive → scenario 1/1 failed, 3 of 7 EX properties failed; tree
      restored clean.
- [x] No conflicting entries in `deferred-decisions.md` §Annulments and
      penalties; no tie-break item in `tech-debt.md`.

## Close-out evidence (2026-10-30)

**WI-1 — Per-attempt tie coverage added** (5 new tests in `tests/Soarscore.Domain.Tests/Scoring/PenaltyPerAttemptTieBreakPropertyTests.cs`):
- `EX6_SameAttemptTie_deducts_the_tied_contribution_once` — pinned shape: pB+pB2 (100 each in tieGroup on flight 1) plus ungrouped pA → deduction 200 (one 100 survivor + pA's 100), never 300; pB+pB3 (PerOccurrence vs OncePerAttempt tie) → deduction 100.
- `EX6_SameAttemptTie_property_engine_matches_the_per_attempt_oracle` — property over `SingleAttemptSet` generator (ties on non-null sequences); for every sample, engine deduction equals independent oracle, and any tie yields deduction < total accrued.
- `EX7_TieBreakIsPerAttempt_same_tie_pair_on_two_flights_deducts_once_each` — pinned shape: pB+pB2 on flights 1 and 2 plus ungrouped pA on flight 2 → deduction 250 (100×2 + 50), never 150 (scopes collapsed) nor 350 (tie unbroken).
- `EX7_TieBreakIsPerAttempt_property_engine_matches_the_per_attempt_oracle` — property over `TwoAttemptSet` generator; engine matches per-attempt oracle on every sample.
- `EX6b_Classify_per_attempt_generators_produce_ties_on_non_null_sequences` — generator coverage gate: both `SingleAttemptSet` and `TwoAttemptSet` produce ties on non-null sequences (iter=2000 each, `ties > 0` asserted).

Shared vocabulary: `TieFixDefinitions` widened to `internal` (from `private`) in `PenaltyEnginePropertyTests.cs` with cross-reference remark; no content change. No existing tests modified.

**WI-2 — Mutant verification** (2026-10-30): applied the `4c1eb60` bug shape (all tied members survive in an exclusion group) by replacing `ResolveExclusion`'s single-winner-per-group logic with all-tied-members-survive. Results:
- EX-1, EX-1b_OverlappingGroups, EX-2 failed (3 of 7 original EX tests)
- EX-6 pinned shape failed (deducted 200 instead of 100)
- EX-6 property failed (deduction exceeded oracle on ties)
- EX-7 pinned shape failed (deducted 150 instead of 250)
- EX-7 property failed
- BDD scenario "Two equal safety penalties in one attempt deduct only once" failed 1/1: expected score 400, got 200 (double deduction)
- Tree restored (`git checkout -- src/Soarscore.Domain/Scoring/PenaltyEngine.cs`), all tests green.

**WI-3 — Provenance chain recorded** (audit trail complete):
- Dropped in `4c1eb60` (per-attempt exclusion rewrite, 2026-10-27)
- `src/` restoration in `839d5bc` (+49/−9, 2026-10-28) — `BuildDeclarationOrder` (line 394), per-group winner by declaration order (lines 353-362), wired at both stages (lines 96-97, 173-174)
- EX-1…EX-5 + `EX1b_Classify` re-landed in `b8bc1f2` (2026-10-29) — Entry-scoped (`null` sequence) only
- Per-attempt tie coverage (EX-6, EX-7, generator gate) added in this story (2026-10-30), mutant-verified non-vacuous.

**Acceptance criteria status**:
1. ✅ BDD scenario passes on both stores (SQLite 4s, PostgreSQL 11s).
2. ✅ EX-1…EX-5 + `EX1b_Classify` pass unchanged (7/7).
3. ✅ EX-6, EX-7, EX6b_Classify pass (5/5); all fail under WI-2 mutant; tree clean after restore.
4. ✅ No changes in `src/`, `tools/Soarscore.SeedData/` or `docs/`.
5. ✅ Story moved to `completed/` with this close-out.
