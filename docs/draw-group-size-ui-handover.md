# Handover: draw group-size UX (`TargetGroupSize`)

For the UI projects agent. Backend is implemented and tested
(964 domain + 493 application tests green); this doc is the contract
and UX brief for exposing it.

## 1. What the backend now does

`POST /draw-phase` accepts an optional **`targetGroupSize`** (int, ≥2):

```json
POST /draw-phase {"competitionId":{"value":"…"},"rounds":3,"targetGroupSize":4}
```

* Meaning: "draw me groups of Y". The group **count** is derived:
  `groupCount = max(1, floor(fieldSize / targetGroupSize))`, sizes spread
  as evenly as possible (remainder one-per-group across the first groups).
  Engine: `src/Soarscore.Domain/Competitions/PhaseDraw.cs:91-130`.
* "X groups of Y" is expressed as **Y only** — one knob, deliberately
  (two knobs that must agree is a defect; `PhaseDraw.cs:36-43`). To get
  X groups from N pilots, send `Y = ceil(N / X)`.
* Omitted (`null`) = previous behaviour exactly: class minimum shapes
  the draw, or one whole-field group for individually-scored classes.

`/prescribe-draw` (manual groups) is unchanged in shape, but its
class-minimum gate is now skipped for individually-scored classes —
only the ≥2-members floor applies there.

## 2. Response contract (already in force, no change)

* Success, no advisories → `{value}`.
* Success with advisories → **`{value, warnings: [{code, message}]}`**
  (`src/Soarscore.Api/Routing/EndpointRouteBuilderExtensions.cs:104-114`).
  Warnings are also persisted on the `PhaseDrawn` event and visible in
  `GET /competition` at `phases[n].warnings`.
* Failure → defects-style error with a stable `code` (see §4).

## 3. When to show the control, and with what default

| Class shape | Examples | UI behaviour |
|---|---|---|
| Literal `MinPerGroup` (SHALL) | F3K 5, F3F 10, F3B 5/3/8 | Prefill with the class minimum. Editable upward freely. Below minimum → will be **refused** (show error, keep old draw). |
| Literal `MinPerGroup` (SHOULD) | F3J 6, F5J 6 | Prefill 6. Below minimum → **drawn anyway with a recorded warning** (surface warning, require acknowledge before accept). |
| Parameterised (`groupSize`/`minPerGroup`) | F5K, F5L, NZ-M ALES200 | Group size comes from `/bind-parameter` first; only prompt there. `targetGroupSize` at draw time overrides the binding for shaping (still validated against it). |
| No `GroupConstraint` (individual scoring) | NZ-N ALES123, NZ-P Radian | Default = whole field, one group (previous behaviour). Show the control as an **opt-in split** ("fly in smaller groups"), labelled as flying-order only. Any value ≥2 and ≤ field is accepted. |

How the UI knows which row applies: the class definition's
`phases[n].tasks[m].group` — absent = row 4; `minPerGroup` literal vs
`{"param": name}` distinguishes rows 1–3; `minEnforcement: "Should"`
marks row 2. Parameter names for row 3 come from the definition's
`parameters[]`.

## 4. Codes the UI must handle

| Code | When | UX |
|---|---|---|
| `drawPhase.targetGroupSizeInvalid` | value `<2` | Client-side validation should prevent this; treat as input error if seen. |
| `drawPhase.groupBelowClassMinimum` | request `<` class SHALL minimum | Error state: draw did **not** happen. Offer to raise the size or use `/prescribe-draw`. |
| `drawPhase.groupBelowClassMinimum` as **warning** | request `<` class SHOULD minimum | Draw **did** happen. Show warning beside the draw; CD acknowledges at `/accept-draw`. |
| `drawPhase.operationalGroups` (warning) | split requested on NZ-N/P | Info: "groups manage flying order only — this class scores individually". |
| `drawPhase.targetGroupSizeTooLarge` (warning) | request `>` field on NZ-N/P | Drawn as a single group. Suggest lowering or leaving whole-field. |
| `drawPhase.fieldTooSmall` (error or warning) | request `>` field on group-scored classes (SHALL error / SHOULD warning) | Same handling as the existing field-smaller-than-minimum case. |
| `drawPhase.parameterUnbound` | param class, no binding, no override | Prompt `/bind-parameter` first (existing flow). |
| `drawPhase.fieldEmpty` / `alreadyDrawn` / `roundsInvalid` … | unchanged | Existing handling. |

`prescribeDraw.*` codes are unchanged except: `groupBelowClassMinimum`
is no longer emitted for NZ-N/P splits.

## 5. Suggested UX flow (draw screen)

1. Show eligible field size N (registered minus withdrawn) and the
   class minimum M (or "individual scoring" where none).
2. Group-size input, prefilled per §3. Live preview of the resulting
   shape: `groupCount = max(1, floor(N / Y))` with sizes, e.g.
   "2 groups: 5 + 4". If `Y > N`, preview "1 group of N".
3. On submit, render `warnings[]` inline against the draw (per-round
   messages already name the round) — distinguish breach warnings
   (amber, acknowledge-to-accept) from `operationalGroups` info (blue).
4. Existing accept/reject flow unchanged: `/accept-draw` locks the
   field; `/reject-draw` removes the phase and reopens editing, so a
   re-draw with a different size is just draw → review → reject →
   re-draw. Manual fallback is `/prescribe-draw` with explicit
   `rounds: [{taskRef, groups: [{competitors: [...]}]}]` in flying order.
5. Diagnostics: `GET /draw-diagnostics` after the draw still shows
   residual protection-pair violations ( orthogonal to size).

## 6. Worked examples (use as acceptance checks)

* ALES123, 9 pilots, `targetGroupSize: 4` → 2 groups (5 + 4),
  one `operationalGroups` warning. (The motivating NZ low-numbers case:
  2–3 groups of 3–4.)
* ALES123, 11 pilots, prescribe 4 + 4 + 3 → accepted, no minimum gate.
* F3K, 12 pilots, `targetGroupSize: 6` → 2 × 6, no warnings.
* F3K, 12 pilots, `targetGroupSize: 3` → refused,
  `drawPhase.groupBelowClassMinimum`.
* F3J, 12 pilots, `targetGroupSize: 4` → 3 × 4 with a recorded
  `groupBelowClassMinimum` warning.
* No `targetGroupSize` anywhere → byte-identical to previous behaviour.

## 7. Pointers

* Decide logic: `src/Soarscore.Domain/Competitions/Competition.cs`
  `DrawPhase` (~:1257), `PrescribeDraw` (~:1363), `ResolveSchedule` (~:1520).
* Command: `src/Soarscore.Application/Commands/Competitions/DrawPhase.cs`.
* Behavioural tests (read these before building):
  `tests/Soarscore.Domain.Tests/PhaseDrawnDecideTests.cs` (target-size
  cases), `PrescribeDrawDecideTests.cs` (operational-groups case).
* Rule sources: F3K.9.1, F3J.6.1 a) "should", F5J 5.5.11.8.1 a) "should",
  F3F.1.7, NZ.7.5 (no groups — individually scored), NZ.7.7(d) (CD may
  mass-launch / group-score at the cost of NDC eligibility).
* Non-goal (do not build): a *group-scored* Class P pipeline
  (normalised, NDC-ineligible) — `SeedNzPRadian.cs:141-159` records why
  it is not yet expressible. Operational splits under the individual
  definition are the supported path.
