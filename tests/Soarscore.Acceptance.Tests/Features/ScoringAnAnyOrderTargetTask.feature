Feature: Scoring an any-order target task
  An any-order task pairs each flight with the target it is scored against:
  the longest scoring flight takes the largest target, the next longest the
  next largest, and a flight the class has zeroed — here, one that landed
  outside the field — takes no target at all. The zeroed flight is still on
  the card, so it keeps its slot among the selected flights and a smaller
  target is simply left unfilled. The Scorer reads the per-flight scores and
  the round score off the task-round result, and the Pilot sees which of her
  flights took which target.

  The scenarios run on a test-only class shaped like F5K Task A: 4 flights
  against 60, 120, 180 and 240 second targets in any order, 1 point per
  second, a 0.5 point per metre bonus below the 60 m reference launch height
  and a 10 point penalty for landing outside the pilot area. A flight that
  lands outside the field is zeroed by the flight gate. The round score is
  the sum of the flight scores, with no normalising. A twin task pairs the
  same targets in launch order, one target per launch.

  Background:
    Given a published any-order class with 60, 120, 180 and 240 second targets
    And an any-order competition with 2 registered pilots
    And the any-order rounds are drawn as tasks A and B

  Scenario: A flight zeroed by the flight gate takes no target and the others move up
    Pilot 1's 200 s flight lands outside the field and scores zero without
    taking a target, so her 250, 170 and 110 s flights take the 240, 180 and
    120 s targets and the 60 s target goes unfilled.
    When any-order round 1 is flown:
      | pilot | flights                                                            |
      | 1     | 250 s at 60 m, 200 s at 60 m outside, 170 s at 60 m, 110 s at 60 m |
      | 2     | 240 s at 60 m, 180 s at 60 m, 120 s at 60 m, 60 s at 60 m          |
    Then any-order pilot 1's round 1 flight scores are 240, 0, 170 and 110
    And any-order pilot 1's round 1 task result is 520

  Scenario: A zeroed longest flight leaves the smallest target unfilled
    Pilot 1's longest flight, 300 s, lands outside the field and is zeroed:
    it takes no target, so her 200, 110 and 50 s flights move up to the 240,
    180 and 120 s targets and the 60 s target goes unfilled.
    When any-order round 1 is flown:
      | pilot | flights                                                              |
      | 1     | 300 s at 60 m outside, 200 s at 60 m, 110 s at 60 m, 50 s at 60 m    |
      | 2     | 240 s at 60 m, 180 s at 60 m, 120 s at 60 m, 60 s at 60 m            |
    Then any-order pilot 1's round 1 flight scores are 0, 200, 110 and 50
    And any-order pilot 1's round 1 task result is 360

  Scenario: A cell whose every flight is zeroed is a valid zero
    Pilot 1 lands all four flights outside the field: every selected flight
    scores zero, nothing takes a target, and the round still reads a valid 0
    rather than a no-result.
    When any-order round 1 is flown:
      | pilot | flights                                                                     |
      | 1     | 300 s at 60 m outside, 200 s at 60 m outside, 110 s at 60 m outside, 50 s at 60 m outside |
      | 2     | 240 s at 60 m, 180 s at 60 m, 120 s at 60 m, 60 s at 60 m                   |
    Then any-order pilot 1's round 1 shows a valid zero with 4 zeroed flights

  Scenario: A zeroed flight in an exactly-in-order task still takes its position's target
    In the twin task the targets pair with launches, not with ranks: pilot 1's
    second flight lands outside the field and is zeroed, but it still takes its
    launch's 120 s target, and the other launches keep theirs.
    When any-order round 2 is flown:
      | pilot | flights                                                            |
      | 1     | 250 s at 60 m, 200 s at 60 m outside, 170 s at 60 m, 110 s at 60 m |
      | 2     | 240 s at 60 m, 180 s at 60 m, 120 s at 60 m, 60 s at 60 m          |
    Then any-order pilot 1's round 2 flight scores are 60, 0, 170 and 110
    And any-order pilot 1's round 2 task result is 340

  Scenario: A 0 s flight whose bonus outweighs its penalty keeps its target
    Pilot 1's second flight lands 21 m below the 60 m reference height and
    outside the pilot area: it flies 0 s yet nets 0.5, so it is not zeroed and
    keeps the target its rank dictates — while her zeroed longest flight takes
    none and the 250 and 200 s flights move up.
    When any-order round 1 is flown:
      | pilot | flights                                                                        |
      | 1     | 300 s at 60 m outside, 0 s at 39 m not in the pilot area, 250 s at 60 m, 200 s at 60 m |
      | 2     | 240 s at 60 m, 180 s at 60 m, 120 s at 60 m, 60 s at 60 m                      |
    Then any-order pilot 1's round 1 flight scores are 0, 0.5, 240 and 180
    And any-order pilot 1's round 1 task result is 420.5

  Scenario: An any-order task with no zeroed flight scores as before
    With every flight on the card scoring, the pairing is the plain one: the
    longest flight takes the largest target and so down.
    When any-order round 1 is flown:
      | pilot | flights                                                   |
      | 1     | 240 s at 60 m, 180 s at 60 m, 120 s at 60 m, 55 s at 60 m |
      | 2     | 240 s at 60 m, 180 s at 60 m, 120 s at 60 m, 60 s at 60 m |
    Then any-order pilot 1's round 1 flight scores are 240, 180, 120 and 55
    And any-order pilot 1's round 1 task result is 595
