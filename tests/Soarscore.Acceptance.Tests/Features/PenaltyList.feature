Feature: Penalty list
  The Contest Director (docs/users.md) reviews every penalty in a competition in one
  place, and a pilot reads the same list to see why a score moved. The list holds each
  penalty recorded against a competitor, with the competitor (its label and its id),
  the task-round it fell in, its scope, its infraction
  or discretionary effect, its amount where it has one, its reason where it has one,
  its recorder where one was supplied, and the flight for a Flight-scoped penalty.

  The scenarios fly the all-flights task (Task C) of the F3K corpus class. Every pilot
  flies three 170 s launches. Pilots are numbered in registration order, so, unless a
  scenario renames pilots, pilot 1 is "Pilot 1 (#1)" in the list.

  @penalty-list
  Scenario: Contest Director lists every penalty in a competition
    Given the penalty list competition is set up on the F3K class with six pilots drawn into round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1 of the penalty list competition
    And the Contest Director has recorded a declared "safetyAreaObjectContact" penalty against pilot 2 in the penalty list competition
    And the Contest Director has recorded a discretionary deduction of 250 points against pilot 1 with the reason "unsporting conduct at the launch point" in the penalty list competition
    And the Contest Director has recorded a flight penalty "safetyAreaObjectContact" on flight 2 of pilot 1 in the penalty list competition
    When the Contest Director lists the penalties of the penalty list competition
    Then the list holds three penalties, one for each recording

  @penalty-list
  Scenario: Contest Director sees the effect, amount, reason and recorder of a discretionary points deduction
    Given the penalty list competition is set up on the F3K class with six pilots drawn into round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1 of the penalty list competition
    And the Contest Director has recorded a discretionary deduction of 250 points against pilot 1 with the reason "unsporting conduct at the launch point" in the penalty list competition
    When the Contest Director lists the penalties of the penalty list competition
    Then the only row names "Pilot 1 (#1)", the effect "DeductPoints", the amount 250, the reason "unsporting conduct at the launch point" and the recorder "the contest director"

  @penalty-list
  Scenario: A pilot reads the penalty list of a competition they are not scoring in
    Given the penalty list competition is set up on the F3K class with six pilots drawn into round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1 of the penalty list competition
    And the Contest Director has recorded a discretionary deduction of 250 points against pilot 1 with the reason "unsporting conduct at the launch point" in the penalty list competition
    When the Contest Director lists the penalties of the penalty list competition
    And Tama lists the penalties of the penalty list competition
    Then Tama's list is the same as the Contest Director's list

  @penalty-list
  Scenario: An unauthenticated caller is refused
    Given the penalty list competition is set up on the F3K class with six pilots drawn into round 1
    And pilot 1 has flown flights 1, 2 and 3 in round 1 of the penalty list competition
    And the Contest Director has recorded a discretionary deduction of 250 points against pilot 1 with the reason "unsporting conduct at the launch point" in the penalty list competition
    When an anonymous caller lists the penalties of the penalty list competition
    Then the listing is refused as not signed in

  @penalty-list
  Scenario: A competition with no penalties lists none
    Given the penalty list competition is set up on the F3K class with six pilots drawn into round 1
    When the Contest Director lists the penalties of the penalty list competition
    Then the list is empty

  @penalty-list
  Scenario: An unknown competition is refused with `competition.notFound`
    When the Contest Director lists the penalties of a competition that does not exist
    Then the listing is refused with defect "competition.notFound"

  @penalty-list
  Scenario: A penalty recorded on an entry shows its competitor and, for a flight penalty, its flight number
    Given the penalty list competition is set up on the F3K class with six pilots drawn into round 1
    And pilot 2 has flown flights 1, 2 and 3 in round 1 of the penalty list competition
    And the Contest Director has recorded a flight penalty "safetyAreaObjectContact" on flight 2 of pilot 2 in the penalty list competition
    When the Contest Director lists the penalties of the penalty list competition
    Then the only row names "Pilot 2 (#2)" on flight 2

  @penalty-list
  Scenario: A flight penalty on an entry shows its competitor and the task-round the entry was flown in
    Given the penalty list competition is set up on the F3K class with six pilots drawn into three rounds
    And pilot 2 has flown flights 1, 2 and 3 in round 3 of the penalty list competition
    And the Contest Director has recorded a flight penalty "safetyAreaObjectContact" on flight 2 of pilot 2 in the penalty list competition
    When the Contest Director lists the penalties of the penalty list competition
    Then the only row is for pilot 2 in task-round 0.3.1

  @penalty-list
  Scenario: A task-round penalty shows the task-round it names
    Given the penalty list competition is set up on the F3K class with six pilots drawn into three rounds
    And the Contest Director has zeroed round 2 for pilot 4 with the reason "flew outside the working time" in the penalty list competition
    When the Contest Director lists the penalties of the penalty list competition
    Then the only row is for pilot 4 in task-round 0.2.1

  @penalty-list
  Scenario: A competition penalty that names no task-round lists a null task-round
    Given the penalty list competition is set up on the F3K class with six pilots drawn into round 1
    And the Contest Director has recorded a discretionary deduction of 250 points against pilot 1 with the reason "unsporting conduct at the launch point" in the penalty list competition
    When the Contest Director lists the penalties of the penalty list competition
    Then the only row is for pilot 1 and names no task-round

  @penalty-list
  Scenario: Two pilots with the same name are told apart by competitor id
    Given the penalty list competition is set up on the F3K class with six pilots, pilots 2 and 5 both named "Sam Smith", drawn into round 1
    And the Contest Director has recorded a discretionary deduction of 250 points against pilot 2 with the reason "unsporting conduct at the launch point" in the penalty list competition
    And the Contest Director has recorded a discretionary deduction of 250 points against pilot 5 with the reason "unsporting conduct at the launch point" in the penalty list competition
    When the Contest Director lists the penalties of the penalty list competition
    Then the two rows are both labelled "Sam Smith" and are for pilots 2 and 5
