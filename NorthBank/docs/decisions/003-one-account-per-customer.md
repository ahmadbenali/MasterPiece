Status: accepted (2026-11-30)

## Problem
Task 1 gave the test customer two accounts (Checking and Savings). The user wants a simpler bank.

## Decision
One account per customer: Checking OR Savings, chosen at sign-up. SQL enforces it with the unique index `UX_Accounts_OneCustomer` on `Accounts.CustomerId`.

## Rejected
- Several accounts per customer: needs an account picker on every page and transfers between your own accounts.

## Result
No transfers between your own accounts. `TransferDto` has no `AccountId`; the service finds the customer's account from the cookie. The Task 1 test Savings ($4,200) was deleted.
