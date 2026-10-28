Feature: Penalty cap on safety infractions (F3F.1.10)
  F3F.1.10 penalises a safety-plane crossing "by 100 points each" and a person
  contact with 1000 points, but bounds the total: "If there was an additional
  penalty of 100 points because of crossing the safety plane only 1000 points
  will be deducted." The cap is class data — maxDeduction on the penalty
  definition — and binds per flight attempt (owner decision 2026-10-28).

  The scenarios fly the fixture class's all-flights task (three launches, every
  attempt summed), so a penalty recorded on one attempt is observable through
  the task-round result, exactly as PenaltiesPerAttempt.feature does. Flight
  times stay at 170 s per flight, so the raw equals the sum of flight times
  exactly and every expected value is computed from that one fact.

  Background:
    Given a published class declaring F3F-shaped safety penalties with a 1000-point crossing cap
    And a competition is created adopting the class, with 6 registered competitors
    And the preliminary phase is drawn for a single round
    And round 1's draw holds all 6 competitors in a single group

  @penalty-cap
  Scenario: F3F safety penalties are capped at 1000 even with many crossings
    Given competitor 1 has flown flights 1, 2, and 3 in the round
    And competitor 2 has flown flights 1, 2, and 3 in the round
    When the CD records a safetyPlaneCrossing penalty with 11 occurrences on flight 2 for competitor 1
    And the CD records a safetyAreaPersonContact penalty on flight 2 for competitor 1
    Then competitor 1's total penalty deduction is 1000 points

  @penalty-cap
  Scenario: F3F crossings alone are capped at 1000
    Given competitor 1 has flown flights 1, 2, and 3 in the round
    When the CD records a safetyPlaneCrossing penalty with 11 occurrences on flight 3 for competitor 1
    Then competitor 1's total penalty deduction is 1000 points
