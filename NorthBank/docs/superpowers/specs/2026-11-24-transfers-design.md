# NorthBank: accounts and transfers (piece 1 of the fraud detection work)

Status: approved by the user on 2026-11-24. Built and tested, finished on 2026-11-30.

## Why

The core idea of NorthBank is multi-LLM fraud detection: a transfer gets a fraud score and three LLM opinions, an agent compares them, and a person decides. Customers cannot make a real transfer yet, so there is nothing to check. This piece makes transfers real.

## The whole plan (agreed)

1. **Accounts and transfers (this document)**
2. Risk score from several signals, and holding risky transfers
3. Three LLMs explain transfers
4. Agent pages with real data
5. "Was this you?" for the customer

### Approaches considered for the fraud check

- **A. Send now, check later.** Simple, but the money is gone before fraud is found.
- **B. Quick rules first, AI only where needed. Picked.** Normal customers do not wait, and the bank keeps working when the AI is off.
- **C. All three LLMs check every transfer.** Most checking, but every transfer waits and everything stops when the AI is down.

Agreed changes to B, so small fraud is not missed:

- The score uses behavior (new recipient, speed, daily total, wrong passwords, and so on), not only the amount.
- Three levels: low is completed, medium is completed and reviewed by the AI afterwards, high is put on hold until an agent decides.
- The exact points and limits are examples and are decided in piece 2.
- Held money leaves the balance immediately and returns if the agent rejects the transfer.

## What piece 1 does

- **One account per customer (user decision, 2026-11-30):** Checking OR Savings, never both. The customer chooses the type at sign-up. SQL enforces it with a unique index on `Accounts.CustomerId`. So there are no transfers between your own accounts.
- Signing up opens that account with balance 0.
- In Development, `customer@northbank.test` gets a `Customers` row and a Checking account (8,250.00). The opening money is recorded as `Deposit` transactions. New sign-ups start with 0 and can receive money.
- The customer picks one of their accounts, types the recipient, reviews the popup and confirms.
- If the number belongs to a NorthBank account, it is an internal transfer: the sender loses the money and the receiver gets it. Two `Transactions` rows are saved (Debit and Credit).
- Otherwise it is an external transfer: one Debit row. It is simulated, because NorthBank is not connected to other banks.
- Every transfer in this piece ends as `Completed`. Piece 2 adds the risk check at one place, before the status is chosen.
- The recipient is saved in `Beneficiaries` the first time. Piece 2 uses this for the "new recipient" signal.
- The Accounts page and the Transfer page (accounts and history) show real data.

## Rules that must hold

- **Ownership:** the source account must belong to the logged-in customer. The customer id comes from the cookie, never from the form.
- **Never below zero:** one SQL UPDATE subtracts the amount only if the balance is enough.
- **All or nothing:** both balances and all rows are saved in one database transaction.
- **No double send:** the page carries a one-time reference saved as `TransactionRef`. Its UNIQUE rule refuses a second click.
- **Daily limit:** debit transfers from an account per UTC day may not exceed `Accounts.DailyWireLimit` (2,500.00 for new accounts). It is checked after the balance UPDATE, while the row is locked, so two transfers at once cannot both pass.
- **Amount:** 0.01 or more, two decimals, USD, fee 0.
- Only `Active` accounts can send or receive. Sending to the same account is refused.
- If the bank is "NorthBank" and the number does not exist, the transfer is refused.

## How it is built

Same patterns as login: DTOs in and out, a service behind an interface, dependency injection, C# classes that match the existing SQL. No migrations. Two schema changes: `Accounts.Iban` was `NULL UNIQUE`, which allows only one account without an IBAN, so it is now a filtered unique index; and a unique index on `Accounts.CustomerId` (one account per customer).

- Models: `Account`, `Transaction`, `Beneficiary`
- DTOs: `TransferDto` (in), `AccountDto` and `TransactionDto` (out)
- Service: `ITransferService` / `TransferService`
- `AuthService.RegisterAsync` also opens the chosen account, in the same database transaction; `RegisterDto.AccountType` is Checking or Savings
- `CustomerController`: `Accounts`, `Transfer` (GET and POST)
- Pages: `Accounts.cshtml`, `Transfer.cshtml`, `wwwroot/js/transfer.js` (the popup stays, its Confirm button sends the real form)

The user types the code. Each step is shown, explained and tested before the next one.

## Later: cash desk (decided 2026-11-30)

Deposits and withdrawals of cash are done **by staff only** (agent or manager) at a cash desk page, for a customer, with a reason saved in `AuditLog`. Customers cannot deposit from the website, because that would create money from nothing. Not part of piece 1; it gets its own plan.

## Not in this piece

Risk score, LLMs, holds, agent pages, customer-chosen limits (`TransferLimits`), cards, scheduled transfers, a real connection to other banks, 2FA (parked). The overview page shows the real name and balances (changed on 2026-11-24, because a new customer saw sample money); its recent activity, cards and card settings are still sample data. `TransferReview` and `TransferSuccess` are old preview pages and are left alone.

## What would make it a failure

- Money appears, disappears or goes negative.
- A customer can send from someone else's account.
- The transfer code has to be rewritten when the risk check is added.
