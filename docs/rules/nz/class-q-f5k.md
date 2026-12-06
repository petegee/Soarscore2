# NZ Class Q — F5K, hand-launch electric glider

A hand-launched electric glider, flown from and landed in one Launch and
Landing Area, scoring **seconds** of flight time over five task shapes. Inherits
[00-nz-general-rules.md](00-nz-general-rules.md). Source refs `NZ.7.8(...)`
(NZMAA Section 5: Soaring, **October 2024 Rev 3.0**). `NZ.1.8(a)` sends F5K here:
"Currently flown to New Zealand rules. Refer CLASS Q." It is **not** FAI F5K, and
the FAI F5K numbers do not carry.

---

## 1. The model and the field (`NZ.7.8(f)`, `(j)`)

Equipment rules, **not scoring data**: wingspan **1500 mm** at most, 12 g/dm²
minimum loading, **600 g** flying weight, 3S LiPo, an approved altimeter/motor
run timer (AMRT) in every model, **three** models a round (`(f)`).

The organiser defines the **Launch and Landing Area**; its border line is part
of it, and a pilot may leave it while flying (`(j)(ii)`, `(iii)`). To start, and
to land validly, the pilot must be inside it (`(j)(iv)`).

---

## 2. Launch (`NZ.7.8(hh)`, `(kk)`)

- The Nominal Launch Height is **60 m**, with a **7 s** maximum motor run
  (`(hh)(ii)`, `(kk)`) — a rule constant, not an organiser choice.
- The launch height is the peak in the **10 seconds after motor stop**, recorded
  by the AMRT (`(hh)(iii)`, `(iv)`).
- The adjustment is in **seconds** added to the task result (`(hh)(v)`–`(vii)`):

| Launch height | Adjustment |
|---|---|
| within 2 m of 60 m (58 to 62) | none |
| 2 to 6 m above (63 to 66) | −1 s a metre |
| more than 6 m above | −2 s a metre beyond 66 |
| 2 to 6 m below (54 to 57) | +1 s a metre |
| more than 6 m below | +2 s a metre beyond 54 |

A 63 m launch costs 1 s, 66 m costs 4 s, 70 m costs 12 s; 57 m earns 1 s, 54 m
earns 4 s, 50 m earns 12 s. No clause limits the bonus on a short flight.

A deviation in the AMRT's NLH or motor time setting scores the **flight** zero
(`(k)(viii)`).

---

## 3. The flight (`NZ.7.8(w)`, `(z)`, `(l)`, `(g)`)

- Flight time runs from leaving the launcher's hands to landing, or the end of
  the working time, and is measured in **completed seconds**: 57.99 s is 57
  (`(w)(i)`, `(ii)`).
- Launching before the working time begins is a zero flight that counts as one
  attempt (`(w)(iv)`).
- A **15 s landing window** follows the end of the working time; a model that
  lands later scores **zero for the flight** (`(z)(ii)`). Task C has a window per
  attempt (`(z)(iii)`). Flying over the maximum time or past the working time
  costs nothing (`(z)(i)`).
- **Landing outside the Launch and Landing Area scores zero for the flight**
  (`(l)(iv)`). `(cc)(iii)` also names a penalty for it, in seconds, with no
  amount (see §9).
- A model touched by the pilot or helper during the landing is assumed to fly on
  until it has stopped, then scores zero for the flight (`(l)(ii)`). Losing a
  part in flight scores the flight zero, unless it follows a mid-air collision or
  the first ground contact (`(g)(i)`).
- Forbidden airspace not left at once on notice scores the flight zero
  (`(t)(i)`).

---

## 4. Tasks (`NZ.7.8(ll)`)

Each round flies one task; tasks may repeat across rounds.

| Task | Name | Launches | Window | What counts |
|---|---|---|---|---|
| A | 1, 2, 3, 4 minute flights in any order | 4 | 10 min | each flight up to its target; at most **585 s** of flight time |
| B | Last flight | 3 | 7 min | the last flight, at most **5 min** |
| C | All up, last down, 4 minutes | 3 | none | each flight at most **240 s** |
| D | 3, 3, 4 minute flights in any order | 3 | 10 min | each flight up to its target; at most **585 s** of flight time |
| E | Poker | 3 | 10 min | each announced target reached, the target credited |

- A: "Maximum total flight time used for scoring: 9.45 min" is read as
  9 min 45 s = **585 s**, the 600 s of targets less three 5 s turnarounds. The
  longest flight takes the longest target, whatever the flying order.
- D: the same "9.45 min" (`(ll)(iv)`) is read as **585 s**, as in A, with the
  same target rule.
- B: the **start penalty** is 0 s for the first start, **10 s** for the second,
  **20 s** for the third (`(ll)(ii)`).
- B, C and E launch together within **3 s** of the start signal; an earlier or
  later launch scores zero for the flight.
- E: a target reached or exceeded is credited; one not reached scores nothing and
  takes no launch adjustment. The start penalty is **0 / 10 / 20 s** a start for
  every launch made. The all-in call carries a **599 s** maximum.

Task D's worked example (`(ll)(iv)`): 145 s at 56 m, 160 s at 70 m and 205 s at
63 m give 147 + 148 + 204 = **499**.

---

## 5. Task result and normalising (`NZ.7.8(c)`, `(cc)`)

```
launch result = flight seconds + launch adjustment (- start penalty)
task result   = sum of the counted flights, truncated to whole seconds (never below 0)
score         = task result / best task result in the group x 1000, truncated to one decimal
```

- `(c)(iv)`: a negative total is **zero**.
- `(cc)(ii)`: normalised within each group, 1000 for the group's best.
- `(cc)(v)`: the normalised score is **truncated** to one decimal (995.1).

---

## 6. Final score and ranking (`NZ.7.8(cc)`, `(dd)`, `(ee)`)

- **At least three rounds, each a different task**, must be flown for the contest
  to be valid (`(cc)(i)`).
- The final score is the **sum of the normalised scores less the penalty
  points** (`(dd)(i)`). With **six or more rounds** the **lowest score is
  dropped** (`(dd)(ii)`).
- **Tie** (`(ee)(i)`): the **best dropped score** ranks ahead; if the tie still
  stands, a **separate fly-off** of the tied pilots on **one task the Contest
  Director names** decides it.

---

## 7. Penalties (`NZ.7.8(k)`, `(p)`, `(q)`, `(dd)(iii)`, `(iv)`)

**Zero for the task:** hitting a person other than the pilot or timer
(`(k)(ii)`), a motor restart after the initial climb (`(k)(ix)`), a launch after
the maximum number of flights (`(k)(x)`).

**Deducted from the final score** (`(p)`):

- contact with an object, ground included, inside the safety area — **100**;
- airborne contact with a person inside the safety area — **300**;
- airborne contact with a person outside the safety area — **100**.

Only the **highest single penalty** applies to a flight attempt (`(q)`). None is
levied when the infraction follows a mid-air collision (`(r)`). The penalty
points are listed on the score sheet of the round of the offence and **stay
deducted when that round is dropped** (`(dd)(iii)`, `(iv)`).

---

## 8. Re-flights, fly-off and NDC (`NZ.7.8(bb)`, `(ff)`, `(mm)`)

- **Re-flight** (`(bb)`): entitled when the organisers' fault spoiled the
  attempt, in a following group, else a new group of at least **4**, else the
  original group at the end of the round. The re-flight is the official score
  for the re-flyers; for everyone else the better of the two counts.
- **Fly-off** (`(ff)`): the organiser may announce one before the event; if it is
  flown, the points **including penalties** of the previous rounds are not
  considered. Its size and length are not stated.
- **NDC** (`(mm)`): four rounds of tasks A, B, C and E, **raw** scores summed,
  not normalised, timed to 0.1 s. Modelled separately.

---

## 9. Where the clauses disagree, and local readings

- **Landing outside the area — zero or a penalty.** `(l)(iv)` scores the flight
  **zero**; `(cc)(iii)` calls the penalty for it a number of seconds but gives
  none. Local reading: the flight scores **zero**, and `(cc)(iii)` adds nothing.
- **Total flight time in A and D.** `(w)(v)` caps the sum at the working time less
  one second per scored flight; `(ll)(i)` and `(iv)` state **9.45 min**. Local
  reading: **585 s**, the tasks' own number.
- **Task E's maximum** is stated as 9:50 and, in the same clause, as 9:55 for two
  nominations; the worked example's sum line (95 + 187 + 195 = 487) disagrees
  with its subtotals (95 + 197 + 205 = 497). Only the all-in 599 s is encoded.
- `(mm)(ii)` cites a clause 3.16.37.c that no longer exists; it is left as
  written.

---

## 10. What is not stated

- A minimum or maximum number of **pilots in a group**.
- The **size** of a fly-off, and how many rounds it needs.
- A **floor** on a competition score.
- A **bonus limit** for a flight under 30 s.

---

## Source references

Deep-links into the verbatim extracted rule text (see
[source-docs/](source-docs/)). The official NZMAA PDF remains authoritative.

- Class Q: [`NZ.7.8`](source-docs/nzmaa-s5-soaring-2024.md#78-class-q--nz-f5k-hand-launch-electric-glider)
  — (c) scoring, (g) lost parts, (j) landing area, (k) launch, (l) landing,
  (p)–(q) safety penalties, (w) flight time, (z) landing window, (bb) re-flights,
  (cc) scoring, (dd) final score, (ee) ties, (ff) fly-off, (hh) launch height,
  (ll) tasks, (mm) NDC
- F5K cross-reference: [`NZ.1.8`](source-docs/nzmaa-s5-soaring-2024.md#18-f5k--rc-electric-powered-hand-launch-gliders)
