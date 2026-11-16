Feature: Penalties per flight attempt
  The rules that collapse simultaneous safety infractions into one penalty are
  worded per **flight attempt**: F3K.4.3 "each flight attempt may only incur a
  single penalty", F3J.2.4(c) "for each attempt only one penalty", NZ.7.8(q),
  and F3B.1.10(b) "maximum one penalty per attempt".

  The engine now applies exclusion and OncePerAttempt accrual per flight
  attempt (FlightSequence), not per Entry. Within a single attempt the
  collapse is correct; across different attempts each infraction is charged
  independently.

  The scenarios fly each class's all-flights task (both seeds' Task C: three
  launches, every attempt summed), so a penalty on any attempt lands on the
  entry's raw and the per-attempt behaviour is observable through the task-round
  result. Flight times stay below each task's per-flight cap (F3K 180, F5K 240),
  so raw == the sum of flight times exactly.

  Background:
    Given the F3K class definition is published
    And a competition is created adopting the class, with 6 registered competitors
    And the preliminary phase is drawn for a single round
    And round 1's draw holds all 6 competitors in a single group

  @penalty-per-attempt
  Scenario: Safety infraction on two different flights in one task charges twice
    Given competitor 1 has flown flights 1, 2, and 3 in the round
    And competitor 2 has flown flights 1, 2, and 3 in the round
    When the CD records a safetyAreaObjectContact penalty on flight 1 for competitor 1
    And the CD records a safetyAreaObjectContact penalty on flight 3 for competitor 1
    Then competitor 1's total penalty deduction is 200 points
    And competitor 1's flight 1 and flight 3 scores are each penalised 100 points

  @penalty-per-attempt
  Scenario: Two different safety infractions on same flight collapse to highest
    Given competitor 1 has flown flights 1, 2, and 3 in the round
    And competitor 2 has flown flights 1, 2, and 3 in the round
    When the CD records a safetyAreaObjectContact penalty on flight 2 for competitor 1
    And the CD records a safetyAreaPersonContact penalty on flight 2 for competitor 1
    Then competitor 1's total penalty deduction is 300 points
    And only the safetyAreaPersonContact penalty on flight 2 is applied

  @penalty-per-attempt
  Scenario: Two different safety infractions on different flights both charge
    Given competitor 1 has flown flights 1, 2, and 3 in the round
    And competitor 2 has flown flights 1, 2, and 3 in the round
    When the CD records a safetyAreaObjectContact penalty on flight 1 for competitor 1
    And the CD records a safetyAreaPersonContact penalty on flight 2 for competitor 1
    Then competitor 1's total penalty deduction is 400 points
    And both the flight 1 and flight 2 penalties are applied

  @penalty-per-attempt
  Scenario: Entry-scoped penalty (unsigned score card) still applies once per Entry
    Given competitor 1 has flown flights 1, 2, and 3 in the round
    When the CD records an unsignedScoreCard penalty against competitor 1's entry
    Then competitor 1 receives exactly one ZeroRound penalty
    And the penalty is not multiplied by the number of flights

  @penalty-per-attempt
  Scenario: PerOccurrence penalty (launch height) sums across all flights
    Given a published F5K class declaring a PerOccurrence launch-height penalty of 50 points per occurrence
    And a competition is created adopting the class, with 6 registered competitors
    And the preliminary phase is drawn for a single round
    And round 1's draw holds all 6 competitors in a single group
    Given competitor 1 has flown flights 1, 2, and 3 in the round
    When the CD records a launchHeightExceeded penalty with 2 occurrences on flight 1 for competitor 1
    And the CD records a launchHeightExceeded penalty with 1 occurrence on flight 2 for competitor 1
    Then competitor 1's total launch height deduction is 150 points (3 occurrences × 50)

  @penalty-per-attempt
  Scenario: Mixed scopes: Flight-scoped and Entry-scoped same infraction type both apply
    Given a published class declaring a dual-scope penalty "dualScope" (Flight and Entry, OncePerAttempt, 150 pts)
    And a competition is created adopting the class, with 6 registered competitors
    And the preliminary phase is drawn for a single round
    And round 1's draw holds all 6 competitors in a single group
    Given competitor 1 has flown flights 1, 2, and 3 in the round
    When the CD records a dualScope penalty on flight 1 for competitor 1
    And the CD records a dualScope penalty on flight 2 for competitor 1
    And the CD records a dualScope penalty against competitor 1's entry
    Then competitor 1's total penalty deduction is 450 points (3 × 150)

  @penalty-per-attempt
  Scenario: Reflight entry: penalties on original and reflight attempt both count
    Given the F3K class definition is published
    And a competition is created adopting the class, with 6 registered competitors
    And the preliminary phase is drawn for a single round
    And round 1's draw holds all 6 competitors in a single group
    Given competitor 1's original entry has flown flight 1
    And a reflight is granted for competitor 1
    And the reflight entry has flown flight 1
    When the CD records a safetyAreaObjectContact penalty on flight 1 of the original entry for competitor 1
    And the CD records a safetyAreaObjectContact penalty on flight 1 of the reflight entry for competitor 1
    Then both entries are penalised 100 points each
    And the original entry's penalty does not suppress the reflight entry's penalty

  @penalty-per-attempt
  Scenario: Penalty recorded on unopened flight sequence is refused
    Given competitor 1 has flown only flight 1 in the round
    When the CD attempts to record a safetyAreaObjectContact penalty on flight 2 for competitor 1
    Then the request is refused with error "recordPenalty.flightNotOpened"

  @penalty-per-attempt
  Scenario: Flight-scoped penalty without FlightSequence is refused
    Given competitor 1 has flown flight 1 in the round
    When the CD attempts to record a safetyAreaObjectContact penalty without a flight sequence for competitor 1
    Then the request is refused with error "recordPenalty.flightSequenceRequired"

  @penalty-per-attempt @f3b
  Scenario: An object contact in a Duration task-round deducts 300 once however many contacts are recorded
    Given the F3B class definition is published
    And a competition is created adopting the class, with 12 registered competitors
    And the F3B preliminary phase is drawn for a single round
    And competitor 1 won both Duration and Distance in round 1 and the competition totals are noted
    When the CD records a safetyAreaObjectContact penalty against competitor 1 in round 1's Duration task-round
    And the CD records a safetyAreaObjectContact penalty against competitor 1 in round 1's Duration task-round
    Then competitor 1's competition total is 300 points lower

  @penalty-per-attempt @f3b
  Scenario: A final-score F3B penalty cannot be recorded on a flight
    Given the F3B class definition is published
    And a competition is created adopting the class, with 12 registered competitors
    And the F3B preliminary phase is drawn for a single round
    And competitor 1 flew Duration for 600 seconds, beating a clubmate who flew 500 seconds
    When the CD attempts to record a safetyAreaObjectContact penalty on flight 1 for competitor 1
    Then the request is refused with error "recordPenalty.scopeNotAllowed"

  @penalty-per-attempt @f3b
  Scenario: A person contact and an object contact on one flight deduct only 1000
    Given the F3B class definition is published
    And a competition is created adopting the class, with 12 registered competitors
    And the F3B preliminary phase is drawn for a single round
    And competitor 1 won both Duration and Distance in round 1 and the competition totals are noted
    When the CD records a safetyAreaObjectContact penalty against competitor 1 in round 1's Duration task-round
    And the CD records a safetyAreaPersonContact penalty against competitor 1 in round 1's Duration task-round
    Then competitor 1's competition total is 1000 points lower

  @penalty-per-attempt @f3b
  Scenario: A winch torn out takes 1000 off the total
    Given the F3B class definition is published
    And a competition is created adopting the class, with 12 registered competitors
    And the F3B preliminary phase is drawn for a single round
    And competitor 1 won both Duration and Distance in round 1 and the competition totals are noted
    When the CD records a winchTornOut penalty against competitor 1 in round 1's Distance task-round
    Then competitor 1's competition total is 1000 points lower

  @penalty-per-attempt @f3b
  Scenario: Outside control disqualifies the pilot
    Given the F3B class definition is published
    And a competition is created adopting the class, with 12 registered competitors
    And the F3B preliminary phase is drawn for a single round
    And competitor 1 won both Duration and Distance in round 1 and the competition totals are noted
    When the CD records an outsideControl penalty against competitor 1 in round 1's Distance task-round
    Then competitor 1 is disqualified and holds no placing
