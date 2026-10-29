Feature: Pilot groups through a live setup
  An organiser keeps a named subset of known pilots once and picks from that
  short list when building a competition's field, instead of searching the
  whole person register. Groups are creation-time aids only: the
  competition's field records the chosen persons, never which group aided the
  pick, and no draw, score, or capture path ever reads a group.

  Scenario: An organiser builds a competition field from a pilot group
    Given Pete has registered three pilots
    When Pete creates the "NZ pilots" group naming two of them
    Then the picker lists exactly one group with two members
    When Pete creates a second group with the same name
    Then the pilot-group response is 409 refusing with pilotGroup.nameTaken
    When Pete adds an unregistered person to the group
    Then the pilot-group response is 400 refusing with pilotGroup.unknownPerson
    When Pete adds a member who is already in the group
    Then the pilot-group response is 409 refusing with pilotGroup.memberAlreadyPresent
    When Pete removes a person who is not a member of the group
    Then the pilot-group response is 404 refusing with pilotGroup.memberNotFound
    When Pete renames the group to "Canterbury pilots"
    Then the group reads back with its new name and two members
    When Pete builds an F5J competition field from the group
    Then the competition field holds exactly those two persons, numbered
    And the competition payload contains no group reference
    When Pete deletes the group
    Then the group reads back as pilotGroup.notFound
    And the group name is reusable for a new group

  Scenario: A competitor cannot create or change a pilot group
    Given Pete has registered three pilots
    When Pete creates the "NZ pilots" group naming two of them
    And Tama creates a group of his own
    Then the pilot-group response is 403 refusing with auth.forbidden
    When Tama renames Pete's group
    Then the pilot-group response is 403 refusing with auth.forbidden
    And Tama's picker lists none of Pete's groups

  Scenario: An organiser adds a member to their group over HTTP and sees them in it
    Given Pete has registered three pilots
    When Pete creates the "NZ pilots" group naming two of them
    And Pete adds the third pilot to the group
    Then the group reads back with 3 members

  Scenario: An organiser removes a member from their group over HTTP
    Given Pete has registered three pilots
    When Pete creates the "NZ pilots" group naming two of them
    And Pete removes the second pilot from the group
    Then the group reads back with 1 member

  Scenario: An organiser cannot rename a group onto a name they already use
    Given Pete has registered three pilots
    When Pete creates the "NZ pilots" group naming two of them
    And Pete creates a second group named "Canterbury pilots"
    When Pete renames the first group onto the second group's name
    Then the pilot-group response is 409 refusing with eventStore.uniqueConstraintViolation
