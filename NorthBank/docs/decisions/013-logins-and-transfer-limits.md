Status: accepted (2026-12-22)

## Problem
The Security page showed two invented devices, an SMS alert that nobody sends, and transfer limits that were not saved.

## Decision
- Every login is a `LoginSessions` row, and its id is in the cookie. `IsActiveAsync` checks the row on every page that needs a login, so a login can be ended before its cookie expires: from another device, at logout, or by a new password (all other logins end). This is for staff too.
- The page lists logins seen in the last 30 minutes, the same time the cookie lives. The device name is what the browser says about itself, so it is a hint, not a proof.
- The customer sets a daily limit and a limit for one transfer (`TransferLimits`). They can only be stricter than the bank's `Accounts.DailyWireLimit`, they need the password, and each change is an `AuditLog` row. `SendAsync` checks them, so subscriptions follow them too.
- The fraud rules keep using the bank's limit. If the customer could raise the limit, a large transfer to a new person would lose the "HighDailyTotal" points and would not be held.

## Rejected
- Trusted and primary devices (`Devices`): the app cannot recognize a device, only a login.
- SMS alerts (`SecuritySettings`): there is no SMS sender.
- IP address and place: personal data, and behind Docker the address is not the real one.
