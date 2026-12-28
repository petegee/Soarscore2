@auth-serial
Feature: Finding my competitions
  A signed-in person asks which competitions they are a competitor in, past and
  future, and whether they have withdrawn from any. The answer is always the
  caller's own.

  Scenario: I see the competitions I am entered in, past and future
    Given Aroha has signed in as a pilot
    And Aroha is entered in the "Autumn 2020" competition dated 2020-03-07
    And Aroha is entered in the "Spring 2030" competition dated 2030-10-12
    When Aroha asks for her competitions
    Then her list holds exactly "Autumn 2020" and "Spring 2030"
    And each row names the competitor the competition shows for her
    And no row is flagged withdrawn

  Scenario: A competition I have withdrawn from is shown as withdrawn
    Given Aroha has signed in as a pilot
    And Aroha is entered in the "Autumn 2020" competition dated 2020-03-07
    And Aroha is entered in the "Spring 2030" competition dated 2030-10-12
    And Aroha is withdrawn from "Spring 2030"
    When Aroha asks for her competitions
    Then her list holds exactly "Autumn 2020" and "Spring 2030"
    And only "Spring 2030" is flagged withdrawn

  Scenario: Another pilot's competitions are not in my list
    Given Aroha has signed in as a pilot
    And Ben has signed in as a pilot
    And Aroha is entered in the "Autumn 2020" competition dated 2020-03-07
    And Ben is entered in the "Spring 2030" competition dated 2030-10-12
    When Aroha asks for her competitions
    Then her list holds exactly "Autumn 2020"

  Scenario: Someone who is in no competition sees an empty list
    Given Aroha has signed in as a pilot
    When Aroha asks for her competitions
    Then her list is empty
    When someone with no linked person asks for their competitions
    Then her list is empty

  Scenario: An organiser who also flies sees only the competitions they fly in
    Given Aroha has signed in as a pilot
    And Aroha is also an organiser
    And Aroha is entered in the "Autumn 2020" competition dated 2020-03-07
    And Aroha organises the "Spring 2030" competition without flying in it
    When Aroha asks for her competitions
    Then her list holds exactly "Autumn 2020"

  Scenario: Someone who is not signed in is refused
    When an anonymous caller asks for their competitions
    Then the read is refused as not signed in
