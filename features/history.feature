Feature: History by plan
  Free shows what is happening now. Pro lets you scroll back.
  Free keeps 24 hours. Pro keeps 30 days.

  Scenario Outline: Lines are kept for as long as the plan says
    Given a <plan> workspace with a line from <age> ago
    When the retention job runs
    Then the line is <result>

    Examples:
      | plan | age      | result  |
      | Free | 23 hours | kept    |
      | Free | 25 hours | deleted |
      | Pro  | 29 days  | kept    |
      | Pro  | 31 days  | deleted |

  Scenario: Deleting old lines does not give the cap back
    Given a Free workspace that has sent 10,000 lines this month
    And the retention job has deleted its old lines
    When it sends another line
    Then the line is refused because the monthly limit is reached

  Scenario: Reading still works at the cap
    Given a Free workspace that has reached its monthly limit
    When I open the tail
    Then I see the lines that are still kept

  Scenario: Scroll back past the first page
    Given a Pro workspace with 1,200 lines in one source
    When I scroll back to the beginning
    Then I have seen every line once, in order

  Scenario: One workspace never sees another's history
    Given two workspaces that both use the source name "api"
    When I page through "api" in my workspace
    Then I see only my own lines
