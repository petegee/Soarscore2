Feature: A model that loses a part in an NZ class
  NZ.3.7(a)(ii): a flight is annulled, with no repeat attempt, if the model
  loses any part during launch or flight. The Contest Director records the loss
  against the pilot's task-round and that flight scores zero. Losing a part on
  landing is permitted: nothing is recorded for it.

  Scenario: A Class M pilot whose model loses a part scores nothing, landing included, and the next best pilot takes the 1000
    Given a published NZ Class M ALES 200 class definition
    And a competition adopting it with 3 registered competitors
    And groupSize bound to 3 by the contest director
    And a drawn preliminary phase of 1 round
    When the scorer records that competitor 1 flew 600 seconds and landed 0.5 metres from the spot in round 1
    And the scorer records that competitor 2 flew 540 seconds and landed 3 metres from the spot in round 1
    And the scorer records that competitor 3 flew 270 seconds and landed 20 metres from the spot in round 1
    And the contest director records that competitor 1's model lost a part in round 1
    Then competitor 1 scores nothing for round 1, landing points included
    And competitor 2 scores 1040 for round 1
    And competitor 3 scores 500 for round 1

  Scenario Outline: A flight that loses a part scores zero in each other NZ class
    Given a published <class> class definition
    And a competition adopting it with 3 registered competitors
    And the contest director has set up and drawn every round
    When the scorer records that competitor 1 flew <time> seconds and landed <distance> metres from the spot in round 1
    And the scorer records that competitor 2 flew <other time> seconds and landed <other distance> metres from the spot in round 1
    And the contest director records that competitor 1's model lost a part in round 1
    Then competitor 1 scores nothing for round 1, landing points included
    And competitor 2 scores <other score> for round 1

    Examples:
      | class                      | time | distance | other time | other distance | other score |
      | NZ Class M ALES 200 NDC    | 600  | 0.5      | 540        | 3              | 580         |
      | NZ Class N ALES 123        | 360  | 5        | 300        | 10             | 325         |
      | NZ Class P ALES Radian     | 420  | 5        | 300        | 10             | 325         |
      | NZ Class X5J               | 600  | 0.5      | 540        | 3              | 580         |
      | NZ Class H Thermal 2 Metre | 180  | 5        | 170        | 10             | 220         |
