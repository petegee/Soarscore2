Feature: Prescribing a draw
  A draw can also be set explicitly — which competitors in which group, listed
  in flying order — instead of drawn fresh. This is how an imported competition
  reproduces its realised draw (kanban/completed/prescribed-draw-import.md):
  prescribing emits the very same PhaseDrawn event as drawing, so everything
  downstream — acceptance, rejection, replacement — behaves exactly as it does
  on the generated path.

  Scenario: A CD sets the groups explicitly and accepts the prescribed draw
    Given a published F5J rulebook for prescribed drawing
    And a prescribed-draw competition with 12 registered competitors
    When the contest director prescribes the preliminary phase setting these groups
      | group | flying order        |
      | 1     | 4, 2, 6, 1, 3, 5    |
      | 2     | 12, 7, 9, 11, 8, 10 |
    Then the competition reads these groups in these flying orders
      | group | flying order        |
      | 1     | 4, 2, 6, 1, 3, 5    |
      | 2     | 12, 7, 9, 11, 8, 10 |
    When the contest director accepts the prescribed draw
    Then the competition reads as having its prescribed draw accepted

  Scenario: A prescription that leaves a registered pilot unplaced is refused
    Given a published F5J rulebook for prescribed drawing
    And a prescribed-draw competition with 6 registered competitors
    When the contest director tries to prescribe the preliminary phase setting these groups
      | group | flying order  |
      | 1     | 5, 3, 1, 2, 4 |
    Then the prescription is refused because pilot 6 is left unplaced
    And the competition reads as having nothing drawn

  Scenario: A rejected prescription is replaced by a corrected one, then accepted
    Given a published F5J rulebook for prescribed drawing
    And a prescribed-draw competition with 6 registered competitors
    When the contest director prescribes the preliminary phase setting these groups
      | group | flying order     |
      | 1     | 1, 2, 3, 4, 5, 6 |
    And the contest director rejects the prescribed draw because "the imported flying order was reversed"
    And the contest director prescribes the corrected schedule
      | group | flying order     |
      | 1     | 6, 5, 4, 3, 2, 1 |
    And the contest director accepts the prescribed draw
    Then the competition reads these groups in these flying orders
      | group | flying order     |
      | 1     | 6, 5, 4, 3, 2, 1 |
    And the competition reads as having its prescribed draw accepted

  Scenario: A catalogue-choice phase is prescribed with a named task per round
    Given a published F3K rulebook for prescribed drawing
    And a prescribed-draw competition with 6 registered competitors
    When the contest director prescribes the preliminary phase naming these tasks and groups
      | round | task | flying order     |
      | 1     | A    | 2, 4, 6, 1, 3, 5 |
      | 2     | B    | 5, 1, 4, 2, 6, 3 |
    Then each prescribed round carries its named task with the field placed exactly once

  Scenario: A 5-group under a SHOULD minimum prescribes with a warning, retained on the phase
    Given a published F5J rulebook for prescribed drawing
    And a prescribed-draw competition with 18 registered competitors
    When the contest director tries to prescribe the preliminary phase setting these groups
      | group | flying order                                   |
      | 1     | 1, 2, 3, 4, 5                                 |
      | 2     | 6, 7, 8, 9, 10, 11                            |
      | 3     | 12, 13, 14, 15, 16, 17, 18                    |
    Then the prescription succeeds with a warning naming group 1
    And the drawn phase retains the warning naming group 1

  Scenario: An F3K group of four prescribes with a warning, retained on the phase
    Given a published F3K rulebook for prescribed drawing
    And a prescribed-draw competition with 10 registered competitors
    When the contest director tries to prescribe the preliminary phase naming these tasks and groups
      | round | task | group | flying order      |
      | 1     | A    | 1     | 1, 2, 3, 4        |
      | 1     | A    | 2     | 5, 6, 7, 8, 9, 10 |
    Then the prescription warns that group 1 of 4 pilots is below the F3K minimum of 5
    And the drawn phase retains the F3K warning naming group 1

  Scenario: A below-minimum prescription under a shall-class is still refused
    Given a published F3F rulebook for prescribed drawing
    And a prescribed-draw competition with 20 registered competitors
    When the contest director tries to prescribe the preliminary phase setting these groups
      | group | flying order                               |
      | 1     | 1, 2, 3, 4, 5, 6, 7, 8, 9                  |
      | 2     | 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 |
    Then the prescription is refused as below the class minimum
    And the competition reads as having nothing drawn

  Scenario: An F3B Speed group of four prescribes with a warning, retained on the phase
    Given a published F3B rulebook for prescribed drawing
    And a prescribed-draw competition with 12 registered competitors
    When the contest director tries to prescribe the F3B round with these task-round groups
      | task | group | flying order        |
      | A    | 1     | 1, 2, 3, 4, 5, 6    |
      | A    | 2     | 7, 8, 9, 10, 11, 12 |
      | B    | 1     | 1, 2, 3             |
      | B    | 2     | 4, 5, 6             |
      | B    | 3     | 7, 8, 9             |
      | B    | 4     | 10, 11, 12          |
      | C    | 1     | 1, 2, 3, 4          |
      | C    | 2     | 5, 6, 7, 8, 9, 10, 11, 12 |
    Then the F3B prescription succeeds with one below-minimum warning naming Speed group 1 of 4 pilots
    And the drawn phase retains that Speed warning

  Scenario: A single-pilot F3B group is still refused
    Given a published F3B rulebook for prescribed drawing
    And a prescribed-draw competition with 12 registered competitors
    When the contest director tries to prescribe the F3B round with these task-round groups
      | task | group | flying order        |
      | A    | 1     | 1, 2, 3, 4, 5, 6    |
      | A    | 2     | 7, 8, 9, 10, 11, 12 |
      | B    | 1     | 1, 2, 3             |
      | B    | 2     | 4, 5, 6             |
      | B    | 3     | 7, 8, 9             |
      | B    | 4     | 10, 11, 12          |
      | C    | 1     | 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 |
      | C    | 2     | 12                  |
    Then the F3B prescription is refused because a group has a single pilot
    And the competition reads as having nothing drawn

  Scenario: An E-RES group of three pilots is drawn with a warning
    Given a published NZ E-RES rulebook for prescribed drawing
    And a prescribed-draw competition with 7 registered competitors
    When the contest director tries to prescribe the preliminary phase setting these groups
      | group | flying order |
      | 1     | 1, 2, 3      |
      | 2     | 4, 5, 6, 7   |
    Then the prescription warns that group 1 of 3 pilots is below the E-RES minimum of 4
    And the drawn phase retains the E-RES warning naming group 1
    And the competition reads these groups in these flying orders
      | group | flying order |
      | 1     | 1, 2, 3      |
      | 2     | 4, 5, 6, 7   |

  Scenario: A Premier Duration group of one pilot is refused
    Given a published NZ Premier Duration rulebook for prescribed drawing
    And a prescribed-draw competition with 5 registered competitors
    When the contest director tries to prescribe the preliminary phase setting these groups
      | group | flying order |
      | 1     | 1, 2, 3, 4   |
      | 2     | 5            |
    Then the prescription is refused because a group has a single pilot
    And the competition reads as having nothing drawn

  Scenario: Prescribing three rounds of a four-round class warns
    NZ E-RES 2M wants at least 4 rounds for an official contest (NZ.7.9(f)(i)); a club may still prescribe 3.
    Given a published NZ E-RES rulebook for prescribed drawing
    And a prescribed-draw competition with 8 registered competitors
    When the contest director tries to prescribe the preliminary phase setting these groups
      | round | group | flying order |
      | 1     | 1     | 1, 2, 3, 4   |
      | 1     | 2     | 5, 6, 7, 8   |
      | 2     | 1     | 5, 6, 7, 8   |
      | 2     | 2     | 1, 2, 3, 4   |
      | 3     | 1     | 1, 2, 3, 4   |
      | 3     | 2     | 5, 6, 7, 8   |
    Then the prescription succeeds with one warning that 3 rounds are below the E-RES minimum of 4
    And the drawn phase retains the rounds warning

  Scenario: Drawing three rounds of a four-round class warns
    Given a published NZ E-RES rulebook for prescribed drawing
    And a prescribed-draw competition with 8 registered competitors
    When the contest director tries to draw 3 rounds of the preliminary phase
    Then the draw succeeds with one warning that 3 rounds are below the E-RES minimum of 4
    And the drawn phase retains the rounds warning
