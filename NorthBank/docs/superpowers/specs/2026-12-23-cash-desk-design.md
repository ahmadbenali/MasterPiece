# Cash desk: design

Status: approved by the user (2026-12-23). Builds decision 004.

## Why

Customers need a way to put cash in and take it out. A deposit button for customers would create money from nothing, so staff do it and every action is logged.

## What we build

One page, `/admin/cashdesk`, for Admin and Manager. Staff enter an account number, choose Deposit or Withdraw, and give an amount and a reason. Below the form is a list of the latest 20 cash movements with the staff name and the reason.

## Rules

- The amount is at least $0.01 with two decimals at most. A reason is required.
- The account must be `Active`, and so must its owner.
- A withdrawal cannot exceed the balance.
- A one-time reference records a double click once. The unique `TransactionRef` index enforces it.
- The balance, the `Transactions` row and the `AuditLog` row are saved together or not at all.
- Who did it comes from the cookie, never from the form.

## Approaches

- **New `CashDeskService` (chosen):** small and easy to test alone.
- Extend `TransferService`: `SendAsync` is already too long, and cash has no recipient or fraud score.
- Buttons on Customers & accounts: mixes suspending accounts with moving money.

## Decisions

- Cash skips the fraud score and the customer's transfer limits, because staff are present. There is no business maximum; the code only refuses $1 billion or more, because the database column has a limit.
- Customers see "Cash deposit" or "Cash withdrawal", never the staff reason.
- On Insights, a deposit counts as money in and a withdrawal as spending.
- The audit row points to the account (`EntityType` = `Account`). Reports links every `Transaction` audit row to Investigation, which only opens transfers.
- No migration: the CHECK constraint on `TransactionType` already allows `Deposit` and `Withdrawal`.

## Not in this piece

An undo button (staff make an opposite entry with a reason), a business maximum amount, a second person's approval, receipts.

## What would make it a failure

- Money appears twice, disappears or goes negative.
- Cash moves without a log row.
- A customer can open the page or post to it.
