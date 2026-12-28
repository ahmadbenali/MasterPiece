Status: accepted (2026-12-15)

## Problem
A High-risk transfer must stop before the receiver gets the money, and a rejected transfer must give the sender the money back. The project rule says every balance change has a `Transactions` row, and a person must be able to see who decided.

## Decision
- High score (0.70 or more; since 2026-12-28 also any transfer at or above the manager amount, decision 022) = hold: only the sender is debited (`Take()`), the sender row is `OnHold`, there is no row for the receiver, and a `FraudAlerts` row is `Pending`.
- The score is computed before any balance `UPDATE`, from reads only. Every transfer saves a `Rules` assessment with its reasons.
- Approve and reject start with one conditional update `OnHold -> new status`. Only one person can win it, so a double click or two reviewers cannot move the money twice. Any early return rolls everything back, including that claim.
- Approve: pay the receiver if its account is `Active` (otherwise the transfer stays on hold), add the receiver's `Credit` row, row becomes `Completed`, alert `Cleared`.
- Reject: refund the sender even if the account is frozen, add a `Credit` row of type `Refund` (reference `RV-` plus the 12 hex characters), original row becomes `Blocked`, alert `Confirmed`.
- Both write an `AuditLog` row with the user id and role. Admin and Manager may decide; customers cannot.
- Ledger rule: balance = credits minus debits, ignoring `Failed` and `Cancelled`. A `Blocked` debit is cancelled by its `Refund`. The daily limit counts `OnHold` and `Completed`, not `Failed`, `Cancelled` or `Blocked`.
- `CK_Transactions_Type` allows the new value `Refund` (the only difference from `Database/NorthBank.sql`).

## Rejected
- Credit the receiver at once and reverse later: the receiver could spend stolen money before a person decides.
- Refund by changing the balance only: breaks "every balance change has a row".

## Result
`TransferService.SendAsync` returns `SendResult` (Sent, Held, Refused). Admin page: `/admin/held`. Not done yet: the LLM opinions (piece 3), the case pages (piece 4), "Was this you?" (piece 5).
