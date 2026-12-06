Feature: Penalty cap on safety infractions (F3F.1.10)
  F3F.1.10 penalises a safety-plane crossing "by 100 points each" and a person
  contact with 1000 points, but bounds the total: "If there was an additional
  penalty of 100 points because of crossing the safety plane only 1000 points
  will be deducted." The cap is class data — maxDeduction on the penalty
  definition — and binds per flight attempt (owner decision 2026-10-28).

  The scenarios fly the fixture class's all-flights task (three launches, every
  attempt summed), so a penalty recorded on one attempt is observable through
  the task-round result, exactly as PenaltiesPerAttempt.feature does. The
  fixture's task declares no per-flight cap — unlike F3K's own Task C, whose
  180 s cap (F3K.11.3) would hold every 400 s flight to 180 and the raw at 540,
  below the deductions — so the raw equals the sum of flight times exactly:
  3 × 400 = 1200. That keeps the 1000/1100-point deductions observable below
  the C.19 zero-score floor (capped 1200 − 1000 = 200 vs uncapped
  1200 − 1100 = 100).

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

  @penalty-cap
  Scenario: F3F crossings in two rounds are capped in each round separately
    Given a competition is created adopting the class, with 6 registered competitors
    And the preliminary phase is drawn for 4 rounds of different tasks
    And competitor 1 has won rounds 1 and 2 and the competition totals are noted
    When the CD records 8 safetyPlaneCrossing penalties against competitor 1 in round 1's task-round
    And the CD records 7 safetyPlaneCrossing penalties against competitor 1 in round 4's task-round
    Then competitor 1's competition total is 1500 points lower

  @penalty-cap
  Scenario: F3F crossings in two rounds over the cap are cut to 1000 in each round
    Given a competition is created adopting the class, with 6 registered competitors
    And the preliminary phase is drawn for 4 rounds of different tasks
    And competitor 1 has won rounds 1 and 2 and the competition totals are noted
    When the CD records 11 safetyPlaneCrossing penalties against competitor 1 in round 1's task-round
    And the CD records 12 safetyPlaneCrossing penalties against competitor 1 in round 4's task-round
    Then competitor 1's competition total is 2000 points lower
