Feature: Scoring a ladder task
  A ladder task credits a flight only when it reaches the current target. The
  first target is 30 seconds and every reached target adds 15 seconds. A flight
  that falls short credits nothing and the pilot flies for the same target
  again; a flight that reaches the target credits the target itself, however far
  over it flew; at most seven rungs are credited. The Scorer and the Contest
  Director read the credited flights and their points off the task-round result,
  and the Pilot sees which rungs were credited.

  The scenarios run on a test-only class: its ladder task starts at 30 seconds,
  rises 15 seconds a rung and credits up to 7 rungs. A flight must land inside
  the field to count (a flight landing outside it is zeroed), and a 100-point
  landing penalty is an aggregate one. The ladder task's raw score is
  the sum of the credited rungs, with no normalising.

  Background:
    Given a published ladder class of 30 seconds, rising 15 seconds a rung, up to 7 rungs
    And a ladder competition is created with 4 registered pilots
    And the ladder round is drawn with all 4 pilots in one group

  Scenario: A pilot reaches every rung and scores the full ladder
    When ladder pilot 1 flies 30, 45, 60, 75, 90, 105 and 120 seconds
    Then ladder pilot 1's round score is 525
    And ladder pilot 1's credited flights are 1, 2, 3, 4, 5, 6 and 7
    And ladder pilot 1's credited points are 30, 45, 60, 75, 90, 105 and 120

  Scenario: A missed attempt keeps the same target for the retry
    Sam flies 34 s (reaches 30), 41 s (misses 45), 52 s (reaches 45), 58 s
    (misses 60) and 71 s (reaches 60): 135. Without the two misses the round is
    still 135, because a miss changes nothing.
    When ladder pilot 1 flies 34, 41, 52, 58 and 71 seconds
    And ladder pilot 2 flies 34, 52 and 71 seconds
    Then ladder pilot 1's round score is 135
    And ladder pilot 1's credited flights are 1, 3 and 5
    And ladder pilot 1's credited points are 30, 45 and 60
    And ladder pilot 2's round score is 135
    And ladder pilot 2's credited flights are 1, 2 and 3

  Scenario: A flight that overshoots its target credits only the target
    When ladder pilot 1 flies 50, 80 and 200 seconds
    Then ladder pilot 1's round score is 135
    And ladder pilot 1's credited points are 30, 45 and 60

  Scenario: Rungs stop being credited after seven reached targets
    When ladder pilot 1 flies 30, 45, 60, 75, 90, 105, 120 and 135 seconds
    Then ladder pilot 1's round score is 525
    And ladder pilot 1's credited flights are 1, 2, 3, 4, 5, 6 and 7

  Scenario: A round with no flight reaching 30 seconds scores zero and keeps its penalty
    Sam flies 25, 28 and 20 s and never reaches 30. His round shows 0 and
    nothing is credited; the 100-point landing penalty is an aggregate one, so
    it comes off his total.
    When ladder pilot 1 flies 25, 28 and 20 seconds
    And the CD records a landing penalty against ladder pilot 1
    Then ladder pilot 1's round shows a result of 0 with no credited flights
    And ladder pilot 1's competition total is -100 points

  Scenario: A flight zeroed by the flight gate does not move the target
    Sam's second flight, 52 s against the 45 s target, lands outside the field
    and is zeroed: the target stays at 45, so his 62 s third flight credits 45,
    not 60.
    When ladder pilot 1 flies 34, 52 and 62 seconds
    And ladder pilot 1's flight 2 landed outside the field
    Then ladder pilot 1's round score is 75
    And ladder pilot 1's credited flights are 1 and 3
    And ladder pilot 1's credited points are 30 and 45

  Scenario: A flight still awaiting capture is not counted as a miss
    When ladder pilot 1 flies 34 seconds
    And ladder pilot 1 opens flight 2 with no flight time captured yet
    And ladder pilot 2 opens flight 1 with no flight time captured yet
    Then ladder pilot 1's round score is 30
    And ladder pilot 1's flight 2 is awaiting capture
    And ladder pilot 2 has no round result yet

  Scenario: A re-flight of a ladder round uses the same ladder
    Sam's original round is 135. His re-flight starts the ladder again at 30 s:
    31 s (reaches 30), 38 s (misses 45) and 47 s (reaches 45) give 75, which
    replaces the original score.
    Given ladder pilot 1 has flown 34, 41, 52, 58 and 71 seconds
    And the CD grants ladder pilot 1 a re-flight with the other three pilots as fillers
    When ladder pilot 1 flies the re-flight for 31, 38 and 47 seconds
    Then ladder pilot 1's re-flight round score is 75
    And ladder pilot 1's re-flight credited points are 30 and 45
    And ladder pilot 1's competition total is 75 points
