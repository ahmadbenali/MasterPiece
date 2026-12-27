Status: accepted (2026-12-24)

## Problem
Any agent could approve or reject any held transfer, even when a colleague had taken the case. Taking a case was only a sign.

## Decision
- An agent must take a case before deciding it, and nobody else except a manager can decide it.
- A manager can decide any case, and can assign a case to an active agent or move it to another one. The agent gets a notification, saved together with the change. When a case is moved, the old owner gets one too, with the name of the new agent (not a manager who moves their own case).
- A transfer of $2,250 or more (90% of the bank's daily limit), or with a rule score of 0.90 or more, needs a manager. An agent can still take it, check it and write notes.
- The server checks this in `FraudReviewService.DecideAsync`, inside the database transaction that moves the money. The page only hides the form.

## Rejected
- Every case goes to the manager first: held transfers, and the customer's money, would wait whenever the manager is away.
- $2,000 as the large amount: most held transfers are $2,000 or more, so nearly all of them would wait for the manager.

## Known limits
- The two numbers are constants in `FraudAlert`, not on the Fraud rules page.
- One manager decides alone; there is no second approval.
- The bell count changes when a page loads, not live. An agent whose case is released by a manager gets no message.
- Assigning, taking and releasing are not written to the audit log. The decision is.
