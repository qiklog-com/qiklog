Feature: Keep this link
  A log link lasts 24 hours and anyone who has it can read it.
  Keeping it makes it private and permanent, with no code change.

  Scenario: A signed-in user keeps a live link
    Given a live log link with 3 lines
    And I am signed in
    When I keep the link
    Then the link is in my workspace
    And it has no expiry
    And its 3 lines are still there

  Scenario: The send address keeps working
    Given my code sends lines to a log link
    When I keep the link
    And my code sends "still here" to the same address
    Then the line is accepted
    And I see "still here" in the live tail

  Scenario: A new user signs up to keep a link
    Given a live log link and no account
    When I choose "Keep this link" and finish signing up
    Then I return to the same link
    And the link is in my workspace

  Scenario Outline: A kept link is private on every path
    Given a link kept by another workspace
    When I read it through the <path>
    Then I do not see its lines

    Examples:
      | path             |
      | link page        |
      | embedded tail    |
      | plain text read  |
      | JSON read        |
      | live connection  |

  Scenario: Someone already watching loses access
    Given a stranger is watching a live log link
    When I keep the link
    And a new line is sent to it
    Then the stranger does not receive the line

  Scenario: Only the first person can keep a link
    Given a link kept by another workspace
    When I try to keep it
    Then I am refused
    And the owner does not change

  Scenario: An expired link cannot be kept
    Given a log link that expired an hour ago
    When I try to keep it
    Then I am told it has expired

  Scenario: Only new lines count against the plan
    Given a live log link with 200 lines
    And my workspace has used 0 lines this month
    When I keep the link
    And 5 more lines are sent to it
    Then my workspace has used 5 lines this month
