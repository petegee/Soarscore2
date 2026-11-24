Feature: Serving the tape catalogue
  A fresh deployment ships the frozen tape catalogue inside the application
  image and loads it once at startup into an in-memory catalogue, so a CD —
  and NdcScore's picker — can list the available instruments without reading
  the repo (ss_tape-catalogue-on-the-wire.md). The host under test was pointed
  at the repo's canonical corpus before it started — the same wiring the
  Docker image gets with /app/seed, tapes included.

  Scenario: A fresh deployment lists the five pinned tapes
    Given the tape catalogue the application ships
    When the tape catalogue is queried
    Then the five pinned tape stems are listed
    And the openapi document describes the tape routes

  Scenario: A tape transcribes to its reading scale
    Given the tape catalogue the application ships
    When the F3J side tape is fetched
    Then it transcribes to its reading scale field-for-field
