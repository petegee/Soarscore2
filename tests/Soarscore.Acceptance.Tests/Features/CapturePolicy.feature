@auth-serial
Feature: Capture policy
  Who may enter which scores is per-competition configuration (D10): the
  organiser can always enter, the default keeps capture with the organisers,
  and a competition may widen it to named capturers. The policy reads
  configuration and the principal, never what has been captured (NFR-4) —
  reconfiguration mid-contest changes who may enter, never what was entered.

  Background:
    Given Pete has signed in
    And an F5J competition Pete created with 2 registered competitors
    And the organiser drew a preliminary phase of 2 rounds and accepted it
    And an entry opened for competitor 1 in round 1, group 1 with its first flight open

  Scenario: The default policy keeps capture with the organisers
    When Tama captures flightTime of 412 seconds on the entry
    Then the response is 403 refusing with auth.capturePolicy.denied
    When Pete captures flightTime of 412 seconds on the entry
    Then the capture is accepted

  Scenario: An allow-listed competitor captures; an unlisted person does not
    When Pete allow-lists Tama for capture
    And Tama captures flightTime of 412 seconds on the entry
    Then the capture is accepted
    When FieldRig captures flightTime of 300 seconds on the entry
    Then the response is 403 refusing with auth.capturePolicy.denied

  Scenario: A competitor allow-listed in one competition cannot capture in another
    When Pete allow-lists Tama for capture
    And Tama captures flightTime of 412 seconds on the entry
    Then the capture is accepted
    Given an F3K task-A competition Pete created with 6 registered competitors
    And the organiser drew a single task-A round and accepted it
    And an entry opened for competitor 1 in round 1, group 1 with its first flight open
    When Tama captures flightTime of 412 seconds on the entry
    Then the response is 403 refusing with auth.capturePolicy.denied

  Scenario: A late capture is recorded, never gated on round currency
    Given an F3K task-A competition Pete created with 6 registered competitors
    And the organiser drew a single task-A round and accepted it
    And an entry opened for competitor 1 in round 1, group 1 with its first flight open
    When Pete allow-lists Tama for capture
    And Tama opens flight 2 on the entry
    And Tama captures flightTime of 380 seconds on flight 2 of the entry
    And Tama captures flightTime of 412 seconds on the entry
    Then the entry holds two flights with flightTimes 412 and 380

  Scenario: Competitors-only lets any live competitor capture, nobody else
    When Pete configures competitors-only capture
    And Tama captures flightTime of 412 seconds on the entry
    Then the capture is accepted
    When FieldRig captures flightTime of 300 seconds on the entry
    Then the response is 403 refusing with auth.capturePolicy.denied
    When Tama withdraws as a competitor
    And Tama captures flightTime of 412 seconds on the entry
    Then the response is 403 refusing with auth.capturePolicy.denied

  Scenario: Own-entry-only binds each competitor to their own entry
    Given a reflight entry opened for competitor 2 in round 1, group 1 with its first flight open
    When Pete configures own-entry-only capture
    And Tama captures flightTime of 412 seconds on the entry
    Then the capture is accepted
    When Tama captures flightTime of 412 seconds on the other entry
    Then the response is 403 refusing with auth.capturePolicy.notOwnEntry
    When Tama tries to open an entry for competitor 2 in round 1, group 1
    Then the response is 403 refusing with auth.capturePolicy.notOwnEntry
    When FieldRig tries to open an entry for competitor 2 in round 1, group 1
    Then the response is 403 refusing with auth.capturePolicy.denied
    When Tama opens a reflight entry for their own competitor in round 1, group 1
    And Tama opens flight 1 on their own entry
    And Tama captures flightTime of 380 seconds on their own entry
    Then the capture is accepted

  # The removed open mode: at the boundary it must behave exactly like a mode
  # that never existed — the refusal happens at JSON binding, before any
  # command runs, so nothing is configured and the default policy still
  # refuses Tama. And a configuration a store already holds must read
  # fail-closed: the competition stays readable and evaluates as
  # organisers-only, never as the open mode it names. The stored write is
  # placed directly into the stream, the way a store predating the removal
  # holds it.

  Scenario: Configuring the removed mode is refused like an unknown mode
    When Pete configures a capture-policy mode "ModeThatNeverExisted"
    And Pete configures a capture-policy mode "AnyRegisteredPerson"
    Then both configurations are refused before the command runs
    When Tama captures flightTime of 412 seconds on the entry
    Then the response is 403 refusing with auth.capturePolicy.denied

  Scenario: A stored configuration naming the removed mode reads as organisers-only
    When Pete stores a capture-policy configuration naming the removed mode
    And the competition is read back
    Then the stored competition reads successfully
    When Tama captures flightTime of 412 seconds on the entry
    Then the response is 403 refusing with auth.capturePolicy.denied

  # ss_auth_test_coverage_gaps WI-4 — the workflow half of NFR-4: captures
  # arrive when the round they belong to is no longer the one being flown,
  # and nothing in the pipeline or the domain cares. The Background draws two
  # rounds (one DrawPhase per competition), so "the round now being flown" is
  # round 2 once round 1 is closed — an earlier round than any future capture.

  Scenario: A late capture for an earlier round is recorded
    When Pete closes round 1
    And Pete allow-lists Tama for capture
    And Tama captures flightTime of 412 seconds on the entry
    Then the capture is accepted

  Scenario: A capture for an annulled task-round is recorded
    When Pete annuls round 1
    And Pete allow-lists Tama for capture
    And Tama captures flightTime of 412 seconds on the entry
    Then the capture is accepted

  Scenario: A capture for a reopened task-round is recorded
    When Pete closes round 1
    And Pete reopens round 1
    And Pete allow-lists Tama for capture
    And Tama captures flightTime of 412 seconds on the entry
    Then the capture is accepted
