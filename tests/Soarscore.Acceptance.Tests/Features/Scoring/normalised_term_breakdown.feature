Feature: Normalised term breakdown
  A scorer and the contest director read the points a class awards AFTER
  normalising — a landing bonus a class adds to the normalised flight score —
  separately from the points it awards before. The engine awards; the readout
  renders the award against the value it read, so a client never re-derives a
  class table.

  Scenario: A class that adds landing points after normalising shows them against the landing value
    Given an ALES 200 competition of 2 competitors drawn for one round
    When the scorer records an ALES flight for competitor 1 with a flight time of 595 seconds and a landing of 1 metres
    And the scorer records an ALES flight for competitor 2 with a flight time of 400 seconds and a landing of 100 metres
    Then competitor 1's flight carries a normalised term keyed by landingDistance worth 50 points consuming 1
    And competitor 1's raw score is 1050 with a pre-normalisation score of 595
    And the landing appears only in the normalised terms of competitor 1's flight, never in the terms

  Scenario: A normalised term gated out shows the engine's own zero, never a missing value
    Given an ALES 200 competition of 2 competitors drawn for one round
    When the scorer records an ALES flight for competitor 1 with a flight time of 595 seconds, a landing of 1 metres and a touch by the competitor
    Then competitor 1's flight carries a normalised term keyed by landingDistance worth 0 points consuming 0

  Scenario: A no-result entry carries no normalised terms
    Given an ALES 200 competition of 2 competitors drawn for one round
    When the scorer records only a 1 metre ALES landing for competitor 1
    And the scorer records an ALES flight for competitor 2 with a flight time of 595 seconds and a landing of 1 metres
    Then competitor 1's row has no flights and carries no normalised terms
    And competitor 2's flight carries a normalised term keyed by landingDistance worth 50 points consuming 1

  Scenario: A class that adds nothing after normalising carries an empty normalised breakdown
    Given an F5J competition of 6 competitors drawn for one round
    When the scorer records a full F5J flight for competitor 1 with a flight time of 300 seconds and no landing
    And the scorer records a full F5J flight for competitor 2 with a flight time of 300 seconds and no landing
    Then competitor 1's flight carries no normalised terms
    And competitor 1's raw score is 1000 with a pre-normalisation score of 300
    And competitor 2's raw score is 1000 with a pre-normalisation score of 300
