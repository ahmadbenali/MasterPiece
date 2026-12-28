Status: accepted (2026-12-24)

## Problem
Any agent could approve or reject any held transfer, even when a colleague had taken the case. Taking a case was only a sign.

## Decision
- An agent must take a case before deciding it, and nobody else except a manager can decide it.
- A manager can decide any case, and can assign a case to an active agent or move it to another one. The agent gets a notification, saved together with the change. When a case is moved, the old owner gets one too, with the name of the new agent (not a manager who moves their own case).
- A transfer of $2,250 or more (90% of the bank's daily limit), or with a rule score of 0.90 or more, needs a manager. Since 2026-12-28 these are only the starting numbers: a manager changes both on Fraud rules (`FraudRule.NeedsManager`). An agent can still take it, check it and write notes.
- The server checks this in `FraudReviewService.DecideAsync`, inside the database transaction that moves the money. The page only hides the form.
- Added 2026-12-28: a transfer at or above the manager amount is always held, also to a known recipient (user's choice). Before, size alone added only 0.40, so $2,300 to a known recipient, or $20,000 to a new one with a raised daily limit, was sent without a check. `RiskScorer` gives it the level High and the reason LargeAmount and leaves the score as it is, so every list and report that uses High includes it. Cost: a customer who often sends large amounts waits for a manager each time, and so does a subscription with such a price.

## Rejected
- Every case goes to the manager first: held transfers, and the customer's money, would wait whenever the manager is away.
- $2,000 as the large amount: most held transfers are $2,000 or more, so nearly all of them would wait for the manager.

## Known limits
- One manager decides alone; there is no second approval.
- An agent whose case is released by a manager gets no message.
- Assigning, taking and releasing are written to the audit log only since 2026-12-28.
