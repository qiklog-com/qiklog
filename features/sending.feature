Feature: Sending you can trust
  The .NET packages send lines in the background.
  They do not lose lines in a short outage, and they never hurt the app that uses them.

  Scenario: Many events travel in one request
    Given an app logs 50 events at once
    When the package sends them
    Then QikLog receives one request with 50 lines
    And 50 lines count against the plan

  Scenario: A short outage loses nothing
    Given QikLog is unreachable for 20 seconds
    When the app logs 100 events during the outage
    And QikLog comes back
    Then all 100 events arrive in order

  Scenario: A long outage has a limit and is honest about it
    Given the sending queue is full
    When the app logs more events
    Then the app is not slowed down
    And the number of dropped lines is reported when sending recovers

  Scenario Outline: Some refusals are not retried
    Given QikLog answers with status <status>
    When the package sends a batch
    Then it does not send that batch again
    And it reports the reason once

    Examples:
      | status |
      | 401    |
      | 402    |
      | 403    |

  Scenario: A log link is all you need
    Given a live log link
    When I configure the package with only that link
    And the app logs "it broke"
    Then "it broke" appears in the link's tail
