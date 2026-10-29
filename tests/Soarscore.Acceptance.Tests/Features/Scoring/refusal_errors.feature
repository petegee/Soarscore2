Feature: Scoring refusal errors
  A scoring request naming a coordinate the drawn schedule does not hold —
  a task-round that was never drawn, or a group that is not drawn into that
  task-round — is refused with a stable code, never answered with an empty
  readout: an empty list would read to the Scorer as "nobody flew" or
  "nothing was recorded" (kanban/in-progress/rem_scoring-test-coverage-gaps.md
  WI-1 and WI-2). The taskNotDeclared refusals are defence in depth no
  drawn competition can reach, so they are pinned at handler level only —
  owner decision 2.

  Background:
    Given an F5J competition is drawn and accepted over 4 rounds with 6 competitors

  Scenario: ScoreTaskRound refuses when task-round does not exist
    When the contest director scores a task round for a round that was never drawn
    Then the response is 400 refusing with scoreTaskRound.taskRoundNotFound

  Scenario: ScoreTaskRound refuses when group does not exist
    When the contest director scores a task round with a group that is not drawn into it
    Then the response is 400 refusing with scoreTaskRound.groupNotFound

  Scenario: TaskRoundRecording refuses when task-round does not exist
    When the contest director asks what is recorded for a task round that was never drawn
    Then the response is 400 refusing with taskRoundRecording.taskRoundNotFound

  Scenario: TaskRoundRecording refuses when group does not exist
    When the contest director asks what is recorded for a group that is not drawn into the round
    Then the response is 400 refusing with taskRoundRecording.groupNotFound
