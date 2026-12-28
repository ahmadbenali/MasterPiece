Status: accepted (2026-12-21)

## Problem
The limits of the risk score were fixed in `RiskScorer`, and the Fraud rules page showed invented numbers that changed nothing.

## Decision
- A manager can change three limits on `/admin/rules`: hold score (0.70), large amount ($1,000) and fast transfers in 10 minutes (3). The user chose this smaller version; the points of each rule, the Medium limit (0.40) and the other rules stay in code.
- The limits are one row in `FraudRules`, seeded with today's numbers. `TransferService` reads it for every transfer, so a change applies from the next transfer. Old transfers keep their score.
- The hold score must be above 0.40 and at most 1, so there is always a Medium level and a hold is always possible. The form, the server and a database CHECK all refuse other values.
- `Version` goes up with every save. A save from an old page is refused, so two managers cannot overwrite each other.
- Each changed limit is one `AuditLog` row (`ChangeFraudRule`, old and new value, reason). The page shows these rows as the history.
- Added 2026-12-28: two more limits, manager amount ($2,250) and manager score (0.90). They say which held transfers only a manager can decide (decision 022). They apply at once, also to transfers already on hold. Since later that day, a transfer at or above the manager amount is also always held.

## Rejected
- Editing the points and switches of all 7 rules: more flexible, not chosen now.
- A `FraudRuleChanges` table: `AuditLog` already keeps who, when and what.
