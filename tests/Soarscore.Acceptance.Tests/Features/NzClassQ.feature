Feature: NZ Class Q standard-format contests
  A Contest Director runs a New Zealand F5K contest under NZ Class Q (NZ.7.8)
  in its standard format: each flight scores its time in whole seconds plus or
  minus seconds for launch height against 60 m, each group is normalised to
  1000 and truncated to one decimal, the lowest score is dropped once six
  rounds are flown, and a tie goes to the best dropped score, then to a
  tie-break fly-off.

  Flights are written as the time flown and the launch height the model
  recorded; "outside" marks a flight that landed outside the Launch and Landing
  Area.

  Background:
    Given the NZ Class Q standard-format class is published

  Scenario: A sixth round drops the pilot's lowest score
    Sam's five rounds are 750, 1000, 500, 1000 and 900. His sixth is 800, and
    the 500 goes.
    Given a Class Q competition with pilots Sam and Aroha
    And the Class Q rounds are drawn as tasks B, B, B, B, B and B
    When the Class Q rounds are flown, one flight a round launched at 60 m:
      | round | Sam | Aroha |
      | 1     | 180 | 240   |
      | 2     | 240 | 240   |
      | 3     | 120 | 240   |
      | 4     | 240 | 240   |
      | 5     | 216 | 240   |
    Then Sam's Class Q competition total is 4150.0
    When the Class Q rounds are flown, one flight a round launched at 60 m:
      | round | Sam | Aroha |
      | 6     | 192 | 240   |
    Then Sam's Class Q competition total is 4450.0
    And Aroha's Class Q competition total is 5000.0

  Scenario: A launch within two metres of 60 m earns nothing and costs nothing
    Aroha's launches are outside the two metres: 57 m earns 1 second, 63 m
    costs 1 and 54 m earns 4.
    Given a Class Q competition with pilots Sam and Aroha
    And the Class Q rounds are drawn as tasks C, A and B
    When Class Q round 1 is flown:
      | pilot | flights                                        |
      | Sam   | 100 s at 58 m, 100 s at 62 m, 100 s at 60 m    |
      | Aroha | 100 s at 57 m, 100 s at 63 m, 100 s at 54 m    |
    Then Sam's Class Q round 1 task result is 300 and score is 986.8
    And Aroha's Class Q round 1 task result is 304 and score is 1000.0

  Scenario: A flight landed outside the Launch and Landing Area scores zero
    Sam's second flight lands outside: neither its 200 seconds nor its 50 m
    launch counts.
    Given a Class Q competition with pilots Sam and Aroha
    And the Class Q rounds are drawn as tasks C, A and B
    When Class Q round 1 is flown:
      | pilot | flights                                              |
      | Sam   | 150 s at 60 m, 200 s at 50 m outside, 100 s at 60 m  |
      | Aroha | 150 s at 60 m, 150 s at 60 m, 100 s at 60 m          |
    Then Sam's Class Q round 1 task result is 250 and score is 625.0
    And Aroha's Class Q round 1 task result is 400 and score is 1000.0

  Scenario: Task D scores three flights against 3, 3 and 4 minute targets
    Sam flies the rule book's example (NZ.7.8(ll)(iv)): 147 + 148 + 204.
    Aroha's longest flight takes the 4 minute target whenever it was flown; her
    flights count 240 + 180 + 180 = 600 seconds, and the 585 second cap makes
    her result 585.
    Given a Class Q competition with pilots Sam and Aroha
    And the Class Q rounds are drawn as tasks D, A and B
    When Class Q round 1 is flown:
      | pilot | flights                                        |
      | Sam   | 145 s at 56 m, 160 s at 70 m, 205 s at 63 m    |
      | Aroha | 200 s at 60 m, 250 s at 60 m, 230 s at 60 m    |
    Then Sam's Class Q round 1 task result is 499 and score is 852.9
    And Aroha's Class Q round 1 task result is 585 and score is 1000.0

  Scenario: A flight landed outside takes no target, so the other flights move up
    Sam's 200 s flight lands outside the Launch and Landing Area and takes no
    target: his 250, 170 and 110 s flights take the 240, 180 and 120 s
    targets and the 60 s target goes unfilled. Aroha's four clean flights
    fill their targets to the 585 second cap.
    Given a Class Q competition with pilots Sam and Aroha
    And the Class Q rounds are drawn as tasks A, B and C
    When Class Q round 1 is flown:
      | pilot | flights                                                            |
      | Sam   | 250 s at 60 m, 200 s at 60 m outside, 170 s at 60 m, 110 s at 60 m |
      | Aroha | 240 s at 60 m, 240 s at 60 m, 240 s at 60 m, 240 s at 60 m         |
    Then Sam's Class Q round 1 task result is 520 and score is 888.8
    And Aroha's Class Q round 1 task result is 585 and score is 1000.0

  Scenario: Task D's longest flight landing outside moves the other two up
    Sam's 250 s flight lands outside the Launch and Landing Area: it takes no
    target, so his 230 and 200 s flights take the 4 and 3 minute targets —
    230 + 180 = 410, one 3 minute target unfilled — not 360.
    Given a Class Q competition with pilots Sam and Aroha
    And the Class Q rounds are drawn as tasks D, A and B
    When Class Q round 1 is flown:
      | pilot | flights                                              |
      | Sam   | 250 s at 60 m outside, 230 s at 60 m, 200 s at 60 m  |
      | Aroha | 200 s at 60 m, 250 s at 60 m, 230 s at 60 m          |
    Then Sam's Class Q round 1 task result is 410 and score is 700.8
    And Aroha's Class Q round 1 task result is 585 and score is 1000.0

  Scenario: Pilots level on total are split by their dropped score
    Sam and Aroha both keep 4100. Sam dropped a 500, Aroha a 250.
    Given a Class Q competition with pilots Aroha, Sam and Kiri
    And the Class Q rounds are drawn as tasks B, B, B, B, B and B
    When the Class Q rounds are flown, one flight a round launched at 60 m:
      | round | Aroha | Sam | Kiri |
      | 1     | 240   | 270 | 300  |
      | 2     | 270   | 240 | 300  |
      | 3     | 240   | 240 | 300  |
      | 4     | 75    | 240 | 300  |
      | 5     | 240   | 240 | 300  |
      | 6     | 240   | 150 | 300  |
    Then Sam's Class Q competition total is 4100.0
    And Aroha's Class Q competition total is 4100.0
    And Sam is placed 2 in the Class Q competition
    And Aroha is placed 3 in the Class Q competition
    And no Class Q tie-break is awaited

  Scenario: Pilots level on total with nothing dropped wait for a tie-break fly-off
    Three rounds drop nothing: Sam and Aroha both total 2200, whatever their
    best or worst rounds were.
    Given a Class Q competition with pilots Aroha, Sam and Kiri
    And the Class Q rounds are drawn as tasks B, B and B
    When the Class Q rounds are flown, one flight a round launched at 60 m:
      | round | Aroha | Sam | Kiri |
      | 1     | 270   | 240 | 300  |
      | 2     | 240   | 150 | 300  |
      | 3     | 150   | 270 | 300  |
    Then Sam's Class Q competition total is 2200.0
    And Aroha's Class Q competition total is 2200.0
    And Sam is placed 2 in the Class Q competition
    And Aroha is placed 2 in the Class Q competition
    And Aroha and Sam await a Class Q tie-break fly-off
    When the Contest Director records the Class Q tie-break fly-off with Aroha ahead of Sam
    Then Aroha is placed 2 in the Class Q competition
    And Sam is placed 3 in the Class Q competition
    And no Class Q tie-break is awaited
