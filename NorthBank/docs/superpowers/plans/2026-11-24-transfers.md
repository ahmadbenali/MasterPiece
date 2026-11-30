# Accounts and Transfers Implementation Plan

> **How this plan is carried out:** Claude tests each task in a scratch copy with a throwaway database, then shows and explains the code. The user types it into the project, runs the checks and reports the result. The user commits when they choose.

**Goal:** Customers have real accounts and can make real transfers that never lose, create or overspend money.

**Architecture:** Same as login: DTOs in and out, `ITransferService` / `TransferService`, dependency injection, C# classes that match the existing SQL. Every money movement is one database transaction.

**Tech Stack:** ASP.NET Core MVC (.NET 10), EF Core 10 (SQL Server), Razor, plain JavaScript.

**Spec:** `docs/superpowers/specs/2026-11-24-transfers-design.md`

## Global Constraints

- `database/NorthBank.sql` is the source of truth. No migrations, no new package. Schema changes: the `Accounts.Iban` filtered unique index, and `UX_Accounts_OneCustomer` (one account per customer). Both done in Task 1.
- The customer id comes from the cookie (`ClaimTypes.NameIdentifier`), never from the form.
- USD only, fee 0, amount at least 0.01 with at most two decimals.
- New accounts: `DailyWireLimit` 2500.00. The limit counts debit transfers per UTC day.
- One account per customer: Checking OR Savings, chosen at sign-up.
- Account numbers: `NB` + customer id (8 digits) + `01` for Checking or `02` for Savings, for example `NB0000000101`.
- Every transfer ends as `Completed`. Piece 2 adds the risk check before the status is chosen.

## Review Focus

- The destination is typed with spaces, dashes or small letters (`nb 00000001-01`): the same account is found, and sending to yourself is still refused.
- An amount like `0.001`, `0`, `-5` or `abc`: refused with a message, no money moves.
- Two transfers at the same moment that are each allowed but together too much: only one passes.
- A customer who signed up before this piece has no account: Development startup opens one.
- The receiver's account is frozen or closed: refused, the sender keeps the money.

---

### Task 1: Real accounts (done 2026-11-30, the overview page shows real balances too)

**Files:** Create `Models/Account.cs`, `Models/Transaction.cs`, `DTOs/AccountDto.cs`, `Services/ITransferService.cs`, `Services/TransferService.cs`. Modify `Data/NorthBankDbContext.cs`, `Services/AuthService.cs` (`RegisterAsync`), `Program.cs` (DI and Development seed), `Controllers/CustomerController.cs` (`Accounts`), `Views/Customer/Accounts.cshtml`.

**Produces:**
- `Account` and `Transaction` classes with the columns this piece uses
- `record AccountDto(int AccountId, string AccountNumber, string AccountType, string Status, decimal Balance, decimal? DailyWireLimit)`
- `Task<List<AccountDto>> ITransferService.GetAccountsAsync(int customerId)`

- [x] `RegisterAsync` opens the account type the customer chose (Checking or Savings) with balance 0 inside its existing transaction
- [x] Development startup: every Customer user gets a `Customers` row if missing, and a Checking account if they have none. `customer@northbank.test` starts with Checking 8250.00, recorded as a `Deposit` / `Credit` / `Completed` transaction. Running it twice changes nothing
- [x] The Accounts page lists the logged-in customer's accounts
- [x] Check: sign up, see one Checking account with $0.00. Log in as the test customer, see Checking $8,250.00. Restart the app, same numbers

### Task 2: The transfer rules (done 2026-11-30)

**Files:** Create `Models/Beneficiary.cs`, `DTOs/TransferDto.cs`. Modify `Services/ITransferService.cs`, `Services/TransferService.cs`, `Data/NorthBankDbContext.cs`.

**Consumes:** `Account`, `Transaction` from Task 1.

**Produces:**
- `TransferDto`: `Reference` (`TX-` + 12 hex letters or digits), `Recipient` (max 100), `Bank` (max 100), `Destination` (6 to 34 letters, digits, spaces, dashes), `Amount` (decimal)
- `Task<string?> ITransferService.SendAsync(int customerId, TransferDto dto)`: null means sent, otherwise the message to show

No `AccountId`: each customer has one account, found from the cookie. Order inside one transaction: change both balances with conditional UPDATEs, always locking the lower `AccountId` first so opposite transfers cannot deadlock, check the daily limit, find or save the beneficiary, save the Debit row, then for an internal transfer add to the receiver and save the Credit row (`TC-` + the same 12 characters). Any refusal rolls everything back.

- [x] Checks in the scratch copy: normal internal transfer, normal external transfer, not enough money, someone else's account id, same account, unknown NorthBank number, frozen sender, frozen receiver, bad amounts, daily limit, same reference twice, 30 transfers at once, opposite transfers between two customers at once
- [x] After every check: the total of all balances equals opening money minus external transfers, and no balance is below zero

### Task 3: The transfer page (done 2026-11-30)

**Files:** Create `DTOs/TransactionDto.cs`. Modify `Services/ITransferService.cs`, `Services/TransferService.cs`, `Controllers/CustomerController.cs` (`Transfer` GET and POST), `Views/Customer/Transfer.cshtml`, `wwwroot/js/transfer.js`.

**Consumes:** `GetAccountsAsync`, `SendAsync`.

**Produces:**
- `record TransactionDto(DateTime CreatedAt, string Description, string Direction, decimal Amount, string Status)` (no account number: one account per customer)
- `record TransferPageDto(AccountDto? Account, TransferDto Form, List<TransactionDto> History)` and `GetTransferPageAsync(customerId, form?)`, which makes the one-time reference
- `Task<List<TransactionDto>> ITransferService.GetHistoryAsync(int customerId)`: newest first

- [x] GET shows the customer's accounts, a fresh reference and the history
- [x] POST has `[ValidateAntiForgeryToken]`, calls `SendAsync`, shows the message on refusal, and redirects to GET on success so a refresh cannot send twice
- [x] The popup stays. Its Confirm button submits the real form. Sample values and the "Preview" texts are removed
- [x] Check in the browser: send to the second customer, both histories show it, both balances change. Send more than the balance, see the message. Press Back and Confirm again, refused

Also done in Task 3: the overview page shows the last 3 transactions as recent activity.
