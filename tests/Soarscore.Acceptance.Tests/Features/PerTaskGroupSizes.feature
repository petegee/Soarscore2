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
