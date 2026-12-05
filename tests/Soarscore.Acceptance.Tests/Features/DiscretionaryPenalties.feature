Feature: Discretionary penalties
  The Contest Director (docs/users.md) penalises conduct that the adopted class
  does not declare: unsporting behaviour, cheating or dangerous flying, under the
  general rule C.19.1. The Contest Director chooses the effect, and for a points
  deduction the amount, and gives a reason in their own words. Scoring applies the
  penalty like a declared one, and the event log keeps its effect, amount and reason.

  The scenarios fly the all-flights task (Task C) of the F3K corpus class, which
  declares a per-flight cap and a class-level floor at zero (C.19 zero-score floor).
  Each scenario's class normalises that task: higher-is-better, or lower-is-better
  for the seconds-based scenario. Every pilot flies three 170 s launches, so raw is 510
  for each pilot. Their normalised score is the class target of 1000.

  A discretionary deduction applies to the normalised total, after normalisation and
  the drop, so the pilot's raw score is unchanged by it.

  @discretionary-penalty
  Scenario: The Contest Director records a discretionary penalty with a reason
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary deduction of 250 points against pilot 1 with the reason "unsporting conduct at the launch point"
    Then the recording is accepted
    And pilot 1's total is 250 points lower than before the penalty

  @discretionary-penalty
  Scenario: A discretionary penalty without a reason is refused
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary deduction of 250 points against pilot 1 without a reason
    Then the recording is refused with defect "recordDiscretionaryPenalty.reasonRequired"

  @discretionary-penalty
  Scenario: An effect outside the defined penalty effects is refused
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary penalty with the undefined effect code 99 against pilot 1
    Then the recording is refused with defect "recordDiscretionaryPenalty.effectNotDefined"

  @discretionary-penalty
  Scenario: A discretionary deduction reduces the normalised score on a higher-is-better task
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary deduction of 250 points against pilot 1 with the reason "dangerous flying on the final flight"
    Then the recording is accepted
    And pilot 1's total is 250 points lower than before the penalty
    And pilot 1's raw score for round 1 is unchanged

  @discretionary-penalty
  Scenario: A discretionary deduction reduces the normalised score on a seconds-based task
    Given a competition adopts a published class whose all-flights task normalises lower-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary deduction of 250 points against pilot 1 with the reason "dangerous flying on the final flight"
    Then the recording is accepted
    And pilot 1's total is 250 points lower than before the penalty
    And pilot 1's raw score for round 1 is unchanged

  @discretionary-penalty
  Scenario: A discretionary deduction cannot take a total below zero in a class that floors its total
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary deduction of 5000 points against pilot 1 with the reason "cheating on the scorecard"
    Then the recording is accepted
    And pilot 1's total is 0 points
    And no pilot's total is below zero

  @discretionary-penalty
  Scenario: A discretionary disqualification leaves the competitor unplaced and marked disqualified
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary disqualification against pilot 1 with the reason "prohibited telemetry in the flight box"
    Then the recording is accepted
    And pilot 1 is marked disqualified and holds no placing

  @discretionary-penalty
  Scenario: A discretionary zero removes the competitor's score for that round
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary round zero against pilot 1 with the reason "flew outside the working time"
    Then the recording is accepted
    And pilot 1's round 1 score is zeroed
    And pilot 1's total is 0 points

  @discretionary-penalty
  Scenario: The event log shows a discretionary penalty's effect, amount and reason
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a discretionary deduction of 250 points against pilot 1 with the reason "ignored the safety marshal"
    Then the recording is accepted
    And the event log's latest penalty names the effect, the amount and the reason

  @discretionary-penalty
  Scenario: A competitor cannot record a discretionary penalty
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When a competitor attempts a discretionary deduction of 250 points against pilot 1 with the reason "unsporting conduct at the launch point"
    Then the attempt is refused as forbidden
    When the Contest Director records a discretionary deduction of 250 points against pilot 1 with the reason "unsporting conduct at the launch point"
    Then the recording is accepted

  @discretionary-penalty
  Scenario: A declared penalty records exactly as before
    Given a competition adopts a published class whose all-flights task normalises higher-is-better
    And six pilots are registered and drawn into one group for round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1
    When the Contest Director records a declared "safetyAreaObjectContact" penalty against pilot 1
    Then the recording is accepted
    And pilot 1's total is 100 points lower than before the penalty
    And the event log's latest penalty summary is "Penalty recorded (Competition) against Pilot 1 (#1): safetyAreaObjectContact"

  Scenario: A Premier Duration safety area contact takes 100 points off the total
    Given a competition adopts the NZ Premier Duration class
    And six Premier Duration pilots are registered and drawn for round 1
    And every Premier Duration pilot flies 10:00 landing within 0.2 metres in round 1
    When the Contest Director records a "safetyAreaContact" penalty against pilot 1 in round 1
    Then the recording is accepted
    And pilot 1's total is 100 points lower than before the penalty
    And pilot 1's total is 900 points
    And no pilot's round 1 normalised score has changed
