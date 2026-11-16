Feature: Shaping a multi-task draw per task-round
  F3B flies three task-rounds per round (A Duration, B Distance, C Speed)
  with different class minima. The CD shapes each task-round from its own
  group size in a single draw: a null entry leaves that task-round at its
  class minimum.

  Scenario: The CD draws F3B with Distance at 3 and the other tasks blank
    Given the F3B class is published and adopted by a competition with 12 registered competitors
    When the CD draws the preliminary phase with these per-task group sizes
      | task | size |
      | A    |      |
      | B    | 3    |
      | C    |      |
    Then task A is drawn in two groups of six, task B in groups of three and task C as one group

  Scenario: A six-pilot F3B day draws Speed as one group with a warning
    Given the F3B class is published and adopted by a competition with 6 registered competitors
    When the CD asks for the preliminary phase to be drawn for 1 round with no group sizes
    Then the draw is accepted with Speed flown as one group of six
    And the drawn phase carries one warning that the field is too small for Speed in round 1

  Scenario: The CD draws F3B Duration in groups of three and the draw carries one Duration warning per round
    Given the F3B class is published and adopted by a competition with 10 registered competitors
    When the CD asks for the preliminary phase to be drawn for 2 rounds with Duration groups of 3
    Then every round draws Duration as groups of three, three and four
    And the drawn phase carries one below-minimum warning for Duration in each of the 2 rounds and none for Distance or Speed
