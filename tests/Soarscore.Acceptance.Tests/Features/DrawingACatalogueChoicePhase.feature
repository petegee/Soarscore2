Feature: Drawing a catalogue-choice phase
  Some classes (F3K, F5K) leave the task for each round to be chosen from
  the class's published catalogue, rather than fixing one task for every
  round in advance (F3K.11 preamble: "the tasks to be flown for the day
  must be announced by the organiser before the start of the contest").
  The CD names the task for every round as part of the draw itself.

  Scenario: The CD names a task for every round and the draw honours it
    Given the F3K class is published and adopted by a competition with 6 registered competitors
    When the CD draws the preliminary phase naming these tasks
      | round | task |
      | 1     | A    |
      | 2     | B    |
      | 3     | C    |
      | 4     | D    |
      | 5     | E    |
    Then each round is scheduled with its named task

  Scenario: Naming the same task twice where the rules require distinct tasks is refused
    Given the F3K class is published and adopted by a competition with 6 registered competitors
    When the CD attempts to draw the preliminary phase naming these tasks
      | round | task |
      | 1     | A    |
      | 2     | A    |
    Then the draw is refused because the tasks are not distinct

  Scenario: Eight F3K pilots are drawn in two groups of four with a warning
    Given the F3K class is published and adopted by a competition with 8 registered competitors
    When the CD attempts to draw the preliminary phase in groups of 4 naming these tasks
      | round | task |
      | 1     | A    |
      | 2     | B    |
      | 3     | C    |
      | 4     | D    |
      | 5     | E    |
    Then every round is drawn in groups of 4, 4 pilots
    And the draw warns once a round that groups of 4 are below the class minimum of 5
    And the competition still shows those warnings

  Scenario: Four F3K pilots fly as one group with a warning
    Given the F3K class is published and adopted by a competition with 4 registered competitors
    When the CD attempts to draw the preliminary phase naming these tasks
      | round | task |
      | 1     | A    |
      | 2     | B    |
      | 3     | C    |
      | 4     | D    |
      | 5     | E    |
    Then every round is drawn in groups of 4 pilots
    And the draw warns once a round that a field of 4 is below the class minimum of 5
    And the competition still shows those warnings

  Scenario: Eight F3K NDC pilots are drawn in two groups of four with a warning
    Given the NZ F3K NDC class is published and adopted by a competition with 8 registered competitors
    When the CD attempts to draw the preliminary phase in groups of 4 naming these tasks
      | round | task |
      | 1     | B    |
      | 2     | D    |
      | 3     | G    |
      | 4     | H    |
    Then every round is drawn in groups of 4, 4 pilots
    And the draw warns once a round that groups of 4 are below the class minimum of 5
    And the competition still shows those warnings

  Scenario: An NZ F3K day repeating a task across rounds draws
    Given the NZ F3K GliderScore class is published and adopted by a competition with 6 registered competitors
    When the CD draws the preliminary phase naming these tasks
      | round | task |
      | 1     | A(2) |
      | 2     | B(1) |
      | 3     | H    |
      | 4     | G    |
      | 5     | H    |
      | 6     | C(1) |
      | 7     | E(1) |
      | 8     | L    |
    Then each round is scheduled with its named task

  Scenario Outline: A round naming a task the class lacks is refused
    Given the NZ F3K GliderScore class is published and adopted by a competition with 6 registered competitors
    When the CD attempts to draw the preliminary phase naming these tasks
      | round | task   |
      | 1     | <task> |
    Then the draw is refused because the task is not in the class's catalogue

    Examples:
      | task |
      | X    |
      | U10  |
