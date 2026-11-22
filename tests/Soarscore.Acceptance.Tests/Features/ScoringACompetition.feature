Feature: Scoring a competition
  Once a group has flown, the scoring pipeline turns raw measurements into a
  normalised group result. Once enough rounds have been captured, it turns
  every group's results into a ranked, provisional leaderboard — provisional
  because it is built only from the rounds actually flown so far.

  Scenario: A group's scores are read out after it lands
    Given the F5J class is published
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 1 round
    And round 1 is drawn as a single group holding all 6 competitors
    When every competitor in that group flies with a distinct flight time
    Then the group's result holds a normalised score for each of its 6 competitors
    And the competitor with the longest flight time in the group is that group's winner, scoring the class's normalisation target of 1000

  Scenario: Each group in a round is normalised against its own winner
    Given the F5J class is published
    And a competition is created adopting it, with 12 registered competitors
    And the preliminary phase is drawn for 1 round
    And round 1 is drawn as 2 groups of 6 competitors
    When every competitor flies, one group flying markedly longer times than the other
    Then each competitor's score is their flight time relative to their own group's winner
    And exactly one competitor in each group scores the class's normalisation target of 1000
    And nobody is normalised against the best flight time in the other group

  Scenario: The leaderboard drops a competitor's worst round
    Given the F5J class is published
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 5 rounds
    When every competitor flies every round, competitor 1 flying a deliberately short flight time in round 3
    Then the competition leaderboard excludes competitor 1's round 3 score from their final aggregate

  Scenario: A competitor who did not fly a round is absent from it, not zeroed in it
    Given the F5J class is published
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 3 rounds
    When every competitor flies rounds 1 and 2, and nobody flies round 3
    Then the competition leaderboard scores every competitor as the sum of rounds 1 and 2 only

  Scenario: An annulled attempt scores no result and its replacement stands
    Given the F5J class is published
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 1 round
    When competitor 1's first attempt is annulled and replaced by a re-flight
    Then the competitor's group result reflects the replacement's flight time, not the annulled attempt's

  Scenario: A flight-scoped penalty zeroes the penalised attempt
    Given the F5J class is published
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 1 round
    When every competitor flies, competitor 1 committing a launch-outside-corridor infraction
    Then competitor 1's group result is no result, and the group's winner still scores 1000

  Scenario: An aggregate penalty deducts from its subject only
    Given the F5J class is published
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 1 round
    When every competitor flies and a 300-point safety penalty is recorded against competitor 1
    Then competitor 1's leaderboard score is 300 lower, and every other competitor's is unchanged

  Scenario: An entry-scoped deduction lowers the flight score before normalisation
    Given a published class declaring a PerOccurrence entry-scoped deduct-points penalty
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 1 round
    When competitor 1 commits the infraction twice and everyone else flies clean
    Then competitor 1's pre-normalisation group score is 200 lower than their unpenalised raw
    And competitor 1 is not the group winner-anchor if any clean flight outscores their deducted raw

  Scenario: A task-round-scoped zero penalty zeroes the named round's flight score
    Given a published class declaring a Zero-carrying penalty like F3B's nonConformingWinch
    And a competition adopting it, drawn, with competitor 1 having flown round 1
    When the CD records that infraction against competitor 1 scoped to round 1's task-round
    Then competitor 1's round 1 result is NoResult and they are not the group winner
    And competitor 1's final total is still reduced by the definition's point deduction

  Scenario: An entry-scoped disqualification removes the competitor from the placings
    Given a published class declaring a Disqualify-carrying penalty
    And a competition adopting it, drawn, with competitor 1 having flown
    When the CD records that infraction against competitor 1's entry
    Then competitor 1's score is unchanged but they hold no placing

  Scenario: Two equal safety penalties in one attempt deduct only once
    Given a scoring class with a safetyInfraction exclusion group is published
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 1 round
    And round 1 is drawn as a single group holding all 6 competitors
    When every competitor flies, competitor 1 committing an object contact and a person contact outside the safety area
    Then competitor 1's leaderboard score reflects one 100-point deduction, not two
    And every other competitor's score is unchanged

  Scenario: A motor-restart zero is kept and the next-lowest round is dropped
    Given the F5J class is published with a motor-restart zero that cannot be dropped
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 5 rounds
    When every competitor flies five rounds, competitor 1's round 2 flight zeroed for a motor restart
    Then the competition leaderboard excludes competitor 1's round 3 score from their final aggregate

  Scenario: A zero for any other cause is still dropped as the worst round
    Given the F5J class is published with a motor-restart zero that cannot be dropped
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 5 rounds
    When every competitor flies five rounds, competitor 1's round 2 flight zeroed for a landing outside 75 m
    Then competitor 1's leaderboard score is 2242

  Scenario: A class without the opt-in drops the motor-restart zero
    Given the F5J class is published
    And a competition is created adopting it, with 6 registered competitors
    And the preliminary phase is drawn for 5 rounds
    When every competitor flies five rounds, competitor 1's round 2 flight zeroed for a motor restart
    Then competitor 1's leaderboard score is 2242
