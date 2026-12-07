@auth-serial
Feature: Signing in
  A first sign-in is how a caller becomes a person in Soarscore (D5's
  get-or-create): identity link first, email second — but only onto a person
  with no sign-in yet (secure-automatic-identity-linking.md) — creation last.
  Nobody types a password — the bearer token stands for the validated
  identity, and who that identity is to Soarscore is resolved from the event
  store.

  Scenario: An anonymous caller is refused before anything else
    When an anonymous caller posts to /link-sign-in
    Then the response is 401 refusing with auth.notAuthenticated

  Scenario: A first sign-in creates the person and links the identity
    When Aroha signs in
    Then the sign-in returns the person
    And /who-am-i resolves the newcomer to that person holding no roles

  Scenario: Repeating a sign-in is idempotent
    Given Aroha has signed in
    When Aroha signs in again
    Then the sign-in returns the person
    And returns the same person

  Scenario: A first sign-in links to an organiser pre-registered person
    Given an organiser has pre-registered a person under Aroha's email
    When Aroha signs in
    Then the sign-in returns the pre-registered person
    And /who-am-i resolves the newcomer to that person holding no roles

  Scenario: A pilot signs in with a differently-cased email and is linked to the pre-registered person
    Given an organiser has pre-registered a person under Aroha's email in capital letters
    When Aroha signs in
    Then the sign-in returns the pre-registered person
    And searching people by that name finds exactly one person, holding Aroha's email in lowercase

  Scenario: Registering the same email in a different case is refused as a duplicate
    Given an organiser has pre-registered a person under Aroha's email
    When an organiser registers another person under Aroha's email in capital letters
    Then the registration is refused as a duplicate

  Scenario: A second provider is refused when the person already has a sign-in
    Given Aroha has signed in
    When the same email signs in through google-oauth2
    Then the response is 409 refusing with auth.signIn.explicitLinkRequired
    And /who-am-i resolves the refused identity to no person

  Scenario: A contact-email change cannot claim the bootstrap organiser's address
    Given Aroha has signed in
    When Aroha sets their contact email to the bootstrap organiser's address
    Then the response is 403 refusing with auth.contact.emailOwnership
    When Nova signs in
    Then /who-am-i shows Nova holding the Organiser role
    And /who-am-i resolves the newcomer to that person holding no roles

  Scenario: A bootstrap-listed email lands with the Organiser role
    When Nova signs in
    Then the sign-in returns the person
    And /who-am-i shows Nova holding the Organiser role

  Scenario: An unverified email claim cannot sign in
    When a caller whose token email is not verified signs in
    Then the response is 403 refusing with auth.signIn.emailNotVerified

  # ss_auth_test_coverage_gaps WI-6/WI-8 — the D5 arbiter end to end, and the
  # provider-casing rule the bind side must match (I4). The concurrent
  # scenario runs against the real store through the mock-mode factory: two
  # simultaneous first sign-ins for one identity, the (Provider, Subject)
  # unique index deciding, the bounded retry resolving the loser.

  Scenario: A concurrent sign-in for the same identity resolves to one person
    When two callers sign in at the same time through the same new identity
    Then both sign-ins succeed and return the same person

  Scenario: A provider case mismatch at bind time is rejected (Google-OAuth2 vs google-oauth2)
    When Pete binds the identity provider Google-OAuth2 to a new person
    And Pete binds the identity provider google-oauth2 with the same subject to another new person
    Then the second bind is refused as a unique identity conflict
