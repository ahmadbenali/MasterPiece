Status: accepted (2026-11-30), not built yet

## Problem
Customers need a way to put cash in and take it out. A "Deposit" button for customers would create money from nothing.

## Decision
Deposits and withdrawals are done by staff only (agent or manager) on a cash desk page, for a customer, with a reason saved in `AuditLog`. Every one is a `Transactions` row (`Deposit` / `Withdrawal`) in one database transaction, like transfers.

## Rejected
- Customer deposit button (simulated): easy to demo, but anyone could create money.
- Copying the old BankManagement code: it had no owner check and a race condition on the balance.

## Result
Built after piece 1, with its own plan.
