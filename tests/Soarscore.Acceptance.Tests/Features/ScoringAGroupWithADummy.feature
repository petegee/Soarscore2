Feature: Scoring a group with a dummy
  A group made up with a dummy is a complete group: its real pilots are normalised against
  the dummy's flight like any other group. The dummy is shown for reference only, greyed out,
  and never appears in the standings or in any pilot's total. Three pilots drawn in groups of
  two give one pair and one lone pilot beside "Dummy A", flown by a pilot the draw picked from
  the pair.

  Scenario: The lone pilot normalises against the dummy's flight
    Given a scored competition of 3 pilots drawn in groups of 2 with a dummy picked from the field
    When the pair fly 200 and 400 seconds, the lone pilot flies 250 seconds and the dummy flies 500 seconds
    Then the lone pilot scores 500 in the group read out

  Scenario: A lone pilot who scores zero scores zero, even if the dummies score zero too
    Given a scored competition of 3 pilots drawn in groups of 2 with a dummy picked from the field
    When the pair fly 200 and 400 seconds, the lone pilot flies 0 seconds and the dummy flies 0 seconds
    Then the lone pilot scores 0 in the group read out
    And the dummy shows 0 raw and 0 normalised

  Scenario: The group is flagged until the dummy is scored
    Given a scored competition of 3 pilots drawn in groups of 2 with a dummy picked from the field
    When the pair fly 200 and 400 seconds and the lone pilot flies 250 seconds
    Then the group is flagged as awaiting its dummy and the lone pilot scores 1000
    When the dummy flies 500 seconds
    Then the group is no longer flagged and the lone pilot scores 500 in the group read out

  Scenario: A dummy is shown greyed-out in the group with raw and normalised scores
    Given a scored competition of 3 pilots drawn in groups of 2 with a dummy picked from the field
    When the pair fly 200 and 400 seconds, the lone pilot flies 250 seconds and the dummy flies 500 seconds
    Then the group read out shows "Dummy A" as reference only with 500 raw and 1000 normalised, naming no pilot

  Scenario: A dummy never appears in the standings or any pilot's total
    Given a scored competition of 3 pilots drawn in groups of 2 with a dummy picked from the field
    When the pair fly 200 and 400 seconds, the lone pilot flies 250 seconds and the dummy flies 500 seconds
    Then the standings list exactly the 3 pilots
    And the pilot who flew the dummy has only their own flight's 500 in their total
