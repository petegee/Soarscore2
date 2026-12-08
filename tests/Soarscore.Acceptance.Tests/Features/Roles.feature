@auth-serial
Feature: Roles
  Roles are granted and revoked by organisers — organiser-granted authority,
  never a token claim (D2). The v1 set is Competitor and Organiser, and a
  principal's roles are resolved from the read model per request, so a revoke
  bites on the very next call with no token-refresh dance.

  Scenario: An organiser grants and revokes the Competitor role
    Given FieldRig has signed in
    When Pete grants FieldRig the Competitor role
    Then /who-am-i shows FieldRig holding the Competitor role
    When Pete revokes FieldRig's Competitor role
    Then /who-am-i shows FieldRig holding no roles

  Scenario: A competitor cannot grant roles
    Given FieldRig has signed in
    When Tama attempts to grant FieldRig the Competitor role
    Then the response is 403 refusing with auth.forbidden

  Scenario: A competitor cannot read the roster
    Given Tama has signed in
    When Tama reads /people
    Then the response is 403 refusing with auth.forbidden

  Scenario: An organiser reads a competition's event log
    Given a competition exists
    When Pete reads the competition's event log
    Then the event log is returned

  Scenario: A competitor cannot read a competition's event log
    Given a competition exists
    When Tama reads the competition's event log
    Then the response is 403 refusing with auth.forbidden

  Scenario: An anonymous caller cannot read a competition's event log
    Given a competition exists
    When an anonymous caller reads the competition's event log
    Then the event log read is refused as not signed in

  Scenario: Revoking the last organiser is refused
    Given Nova has signed in
    When Pete revokes Nova's Organiser role
    When Pete attempts to revoke his own Organiser role
    Then the response is 409 refusing with person.lastOrganiser

  Scenario: A revoked competitor keeps the self-half and loses the organiser-half
    Given Tama has signed in
    And FieldRig has signed in
    When Pete grants FieldRig the Competitor role
    And FieldRig renames herself
    Then the rename is accepted
    When Pete revokes FieldRig's Competitor role
    And FieldRig renames herself again
    Then the rename is accepted
    When FieldRig renames Tama
    Then the response is 403 refusing with auth.forbidden

  # ss_auth_test_coverage_gaps WI-2 — the negative half of the organiser-only
  # rows: GrantRole was the only pinned row (one scenario); these pin the rest
  # at the workflow level, so a flipped row (OrganiserPolicy →
  # AuthenticatedPolicy) fails BDD too, not just the property and the table
  # unit test.

  Scenario: A competitor cannot bind an identity
    Given Tama has signed in
    And FieldRig has signed in
    When Tama attempts to bind an identity to FieldRig
    Then the response is 403 refusing with auth.forbidden

  Scenario: A competitor cannot revoke a role
    Given FieldRig has signed in
    When Tama attempts to revoke FieldRig's Competitor role
    Then the response is 403 refusing with auth.forbidden

  Scenario: A competitor cannot configure capture policy
    Given Tama has signed in
    And an F5J competition Pete created with 2 registered competitors
    When Tama attempts to configure capture policy
    Then the response is 403 refusing with auth.forbidden

  Scenario: A competitor cannot create a competition
    Given Tama has signed in
    When Tama attempts to create a competition
    Then the response is 403 refusing with auth.forbidden
