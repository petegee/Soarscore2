Feature: Seeding the class catalogue
  A fresh deployment ships the frozen seed corpus inside the application and
  publishes it at startup through the ordinary publish command, so a new
  store can adopt a competition class without a manual publishing step
  (kanban/completed/seed-class-corpus-at-startup.md). The host under test
  was pointed at the repo's canonical corpus before it started — the same
  wiring the Docker image gets with /app/seed.

  Scenario: A fresh store starts with the seed classes in its catalogue
    Given the class corpus the application ships
    When the class catalogue is queried
    Then every seed class is listed under its content hash

  Scenario: The class catalogue lists the NZ F3K GliderScore class
    Given the class corpus the application ships
    When the class catalogue is queried
    Then the NZ F3K GliderScore class is listed under its content hash

  Scenario: A class names its duration metric anything and still gets the flag in the catalogue
    Given a club class whose time metric is called "time" and declares a duration
    When the club class is published and read back by its content hash
    Then the metric "time" is declared as the duration
    And the metric "height" is not declared as the duration

  Scenario: A metric without the flag reads as a plain number
    Given a club class whose time metric is called "time" and declares a duration
    When the club class is published and read back by its content hash
    Then the metric "height" carries no duration on the wire

  Scenario: The corpus scores and warns identically with the flag declared
    Given the class corpus the application ships
    When the class catalogue is queried
    Then every corpus metric called flightTime, glideTime or courseTime is declared as its task's duration and no other corpus metric is
