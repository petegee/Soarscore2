Feature: Drawing a dummy
  A group of one must never hold up a contest. When the Organiser asks for dummies,
  the draw makes full groups of the requested size and then one short group, made up
  with dummies. A dummy is a placeholder, not a competitor: it is flown either by a
  pilot the draw picks from the field, or by a pilot the Contest Director names on
  the day. Who flew a dummy is recorded.

  Scenario: An odd field gets one dummy beside the odd pilot out
    Given a competition for the dummy draw with 5 registered pilots
    When the Organiser draws one round in groups of 2 with dummies picked from the field
    Then the round is two groups of two and one group of one pilot with "Dummy A"
    And "Dummy A" is flown by a pilot who is not in that group

  Scenario: Asking for groups of three gives the odd pilot two dummies
    Given a competition for the dummy draw with 10 registered pilots
    When the Organiser draws one round in groups of 3 with dummies picked from the field
    Then the round is three groups of three and one group of one pilot with "Dummy A" and "Dummy B"
    And the two dummies are flown by two different pilots, neither in that group

  Scenario: An even field gets no dummy
    Given a competition for the dummy draw with 6 registered pilots
    When the Organiser draws one round in groups of 2 with dummies picked from the field
    Then the round is three groups of two and no group has a dummy

  Scenario: The same draw gives the same dummy pilot
    Given a competition for the dummy draw with 5 registered pilots
    And the Organiser has drawn one round in groups of 2 with dummies picked from the field
    When the Organiser rejects that draw and draws it again the same way
    Then the odd pilot, the dummy and the pilot who flies it are the same as before

  Scenario: An open dummy is filled by the Contest Director on the day and recorded
    Given a competition for the dummy draw with 5 registered pilots
    And the Organiser has drawn one round in groups of 2 with the dummies left open and accepted the draw
    When the Contest Director names a pilot who is free to fly "Dummy A"
    Then "Dummy A" was open in the draw, naming no pilot
    And the event log records that this pilot flew "Dummy A"
