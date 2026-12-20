Feature: Closing a competition
  A contest director closes a task-round when its scores are in and settled,
  annuls one that produced no result, reopens either when a late score or a
  re-ruling arrives, and finally declares the competition's results. None of
  it is inferred: the system never decides on the CD's behalf that a round is
  finished, and it never dictates the order in which scores reach it (NFR-4).

  Scenario: Scores are captured out of round order, and every one is accepted
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    When every competitor flies rounds 1 and 2, and round 2's scores are all entered before round 1's
    Then every score is accepted, and the leaderboard counts both rounds for everyone

  Scenario: A round is closed and no further scores can be captured for it
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor but one has flown round 1
    When the contest director closes round 1
    Then the last competitor's round 1 score is refused because the round is closed

  Scenario: A late score is entered after its round was closed, by reopening it
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor but one has flown round 1
    And the contest director closes round 1
    When the contest director reopens round 1 and the late score is entered
    Then the late score is accepted and counts towards the leaderboard

  Scenario: An annulled round is excluded from the leaderboard
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor has flown rounds 1 and 2
    When the contest director annuls round 2
    Then the leaderboard scores every competitor on round 1 alone

  Scenario: A competition cannot be finalised before its class's minimum rounds are flown
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor has flown all 4 rounds
    And the contest director closes rounds 1, 2 and 3
    When the contest director tries to finalise the competition
    Then finalisation is refused because the class requires more rounds flown to a result

  Scenario: A finalised competition declares the same results the leaderboard shows
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor has flown all 4 rounds
    And the contest director closes all 4 rounds
    When the contest director finalises the competition
    Then the declared results match the leaderboard, competitor for competitor
    And the competition is listed as finalised

  Scenario: The organiser declares the three-round result with a reason
    A club flies three of the four rounds F5J asks for before the day ends. The
    result stands as declared, and the record says which minimum was missed.
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor has flown all 4 rounds
    And the contest director closes rounds 1, 2 and 3
    When the contest director finalises the competition because "Rain stopped play after round 3"
    Then the competition is declared below the class minimum because "Rain stopped play after round 3", with 3 of the 4 required rounds flown
    And the declared results match the leaderboard, competitor for competitor
    And the competition is listed as finalised

  Scenario: A blank reason does not override
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor has flown all 4 rounds
    And the contest director closes rounds 1, 2 and 3
    When the contest director tries to finalise the competition because "   "
    Then finalisation is refused because the class requires more rounds flown to a result

  Scenario: A reason is refused when the minimum was met
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor has flown all 4 rounds
    And the contest director closes all 4 rounds
    When the contest director tries to finalise the competition because "Just in case"
    Then finalisation is refused because the reason is not needed when the class minimum was met

  Scenario: Declaring below the task minimum
    NZ Class Q wants three rounds of three different tasks (NZ.7.8(cc)(i)). Sam
    and Aroha fly three rounds, all of Task B: the rounds are met, the tasks are not.
    Given the NZ Class Q standard-format class is published
    And a Class Q competition with pilots Sam and Aroha
    And the Class Q rounds are drawn as tasks B, B and B
    And the Class Q rounds are flown, one flight a round launched at 60 m:
      | round | Sam | Aroha |
      | 1     | 180 | 240   |
      | 2     | 240 | 240   |
      | 3     | 120 | 240   |
    And Class Q rounds 1 to 3 are closed
    When the Contest Director tries to finalise the Class Q competition with no reason
    Then the Class Q finalisation is refused because the class requires more distinct tasks flown
    When the Contest Director finalises the Class Q competition because "Only Task B was set for the weekend"
    Then the Class Q result is declared with the reason "Only Task B was set for the weekend" and only the task minimum unmet: required 3, achieved 1

  Scenario: No round flown cannot be declared even with a reason
    Every score is in, but rain came before the director closed any round: no
    round has produced a result, so nothing can be declared.
    Given an F5J competition is under way, with 6 competitors and 4 drawn rounds
    And every competitor has flown all 4 rounds
    When the contest director tries to finalise the competition because "Rain stopped play before any round was closed"
    Then finalisation is refused because no round has been flown to a result

  Scenario: Re-finalising restates the reason
    An outcome recorded after the first declaration lets the director declare again,
    but the new declaration needs its own reason.
    Given an F5L tie-break competition of 4 competitors drawn for four rounds
    And rounds 1 to 3 are flown with the first two tied on top
    And the CD closes rounds 1 to 3
    When the CD finalises the competition because "Rain stopped play after round 3"
    Then finalisation revision 1 is on record with the reason "Rain stopped play after round 3" and 3 of the 4 required rounds flown
    When the CD records a ruling putting the first tied competitor ahead
    And the CD tries to finalise the competition again without a reason
    Then the re-finalisation is refused because the class requires more rounds flown to a result
    When the CD finalises the competition again because "Rain stopped play after round 3"
    Then finalisation revision 2 is on record with the reason "Rain stopped play after round 3" and 3 of the 4 required rounds flown
