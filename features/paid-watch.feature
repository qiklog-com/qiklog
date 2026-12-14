Feature: Paid watch passes
  An owner can sell short, read-only windows into a kept link.
  A buyer, usually an AI agent, pays with x402 and gets a pass.
  Paying never grants more than the owner chose.

  Background:
    Given paid watch passes are enabled

  Scenario: A link that is not for sale stays hidden
    Given a kept link with selling off
    When a buyer asks for a pass
    Then they get 404

  Scenario: A link for sale asks for payment
    Given a kept link for sale at $0.05 for 1 hour
    When a buyer asks for a pass with no payment
    Then they get 402
    And the payment requirements name $0.05, the network, the asset and the owner's wallet

  Scenario: Paying gets a pass
    Given a kept link for sale at $0.05 for 1 hour
    When a buyer pays the requirements they were given
    Then they get a pass that expires in 1 hour
    And the response carries the settlement

  Scenario: A payment works only once
    Given a buyer has already used a payment to get a pass
    When they send the same payment again
    Then they get 402

  Scenario: A failed settlement gives no pass
    Given the facilitator cannot settle the payment
    When a buyer pays
    Then they get 402
    And no pass exists

  Scenario Outline: A pass reads only its own link
    Given a buyer holds a pass for link A
    When they read <target> with the pass
    Then they get <result>

    Examples:
      | target                   | result       |
      | link A plain text        | its lines    |
      | link A live connection   | new lines    |
      | link B plain text        | 401          |
      | the tenant API /v1/logs  | 401          |

  Scenario: The owner's view limits what is sold
    Given a link for sale with the view "warnings and errors"
    And a buyer holds a pass
    When the server sends an info line and an error line
    Then the buyer receives only the error line

  Scenario: Revoking cuts a live viewer
    Given a buyer is watching a link with a pass
    When the owner revokes the pass
    Then the buyer's live connection closes within 5 seconds
    And reads with the pass get 401

  Scenario: An expired pass stops working
    Given a pass whose window has ended
    When the buyer reads the link
    Then they get 401

  Scenario: Free links are unchanged
    Given a 24-hour public log link
    When anyone reads it with no payment
    Then they see its lines
