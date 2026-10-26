Feature: Reading a task-round's entries
  The Score area's task-round page reads every entry of a task-round, with its
  flights, in one call (kanban/completed/ui_task-round-entries-read.md). The
  SoarscoreUI generates its client from the published API description, so the
  read must be described there with its real shape, and the two reads it
  replaces must keep theirs. A read that finds an entry its competition cannot
  place is a fault in the stored data, reported as one — never blamed on the
  caller and never answered with a partial or guessed list.

  Scenario: The API description publishes the task-round read and leaves the older entry reads as they were
    Given the API description the application publishes
    Then it describes the task-round read as a list of entry views for a competition, phase, round and task-round, with an optional group
    And it still describes the entries list as entry summaries and the single-entry read as one entry view

  Scenario: An entry recorded against a group its task-round does not have is reported as a data defect
    Given an F5J competition with 4 registered competitors and a drawn preliminary phase of 1 round
    And a flight time recorded for competitor 1 in round 1, group 1
    And an entry stored for competitor 2 in round 1 against a group that round's task-round does not have
    When the contest director reads the entries of round 1's task-round
    Then the read fails as an inconsistent task-round, naming the misplaced entry and its group

  Scenario: An entry stored for a competition that does not exist is reported as a data defect
    Given an entry stored for a competition that does not exist
    When the contest director reads that competition's task-round entries
    Then the read fails as an inconsistent task-round, naming the orphaned entry
