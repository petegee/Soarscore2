# Story — List a competition's penalties in a read

**Raised:** 2026-11-04 (split off `discretionary-penalties`, plan audit)

## What
A read that lists a competition's penalties (infraction or discretionary effect,
amount, reason, scope and recorder) for the Contest Director and the Pilot. Today the
only read that shows penalties is the event log. Score views carry no penalty list.

## Why it matters
Once discretionary penalties exist, the Contest Director needs to review them in one
place without reading the raw event log. Pilots need to see why a score moved. Neither
is in `discretionary-penalties`, which returns the penalty detail in the event log only.

## Before starting
- Confirm which views need the list (Contest Director penalty review, pilot score
  detail) with the owner before designing the read.
- Re-verify that the event log is still the only penalty read.
