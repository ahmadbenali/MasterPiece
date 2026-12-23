Status: accepted (2026-11-30), built 2026-12-23

## Problem
Customers need a way to put cash in and take it out. A "Deposit" button for customers would create money from nothing.

## Decision
Deposits and withdrawals are done by staff only (agent or manager) on a cash desk page, for a customer, with a reason saved in `AuditLog`. Every one is a `Transactions` row (`Deposit` / `Withdrawal`) in one database transaction, like transfers.

## Rejected
- Customer deposit button (simulated): easy to demo, but anyone could create money.
- Copying the old BankManagement code: it had no owner check and a race condition on the balance.

## Result
Built on `/admin/cashdesk` (`CashDeskService`). The `AuditLog` row points to the account, and its details start with the transaction reference. Cash has no fraud score and no transfer limit, because staff are present.
