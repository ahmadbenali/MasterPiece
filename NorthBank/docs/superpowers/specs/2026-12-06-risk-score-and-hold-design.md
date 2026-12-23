# Risk score, hold and LLM review: design for pieces 2 and 3

Status: approved by the user (2026-12-06).
Marks: **(user)** the user decided it. **(my call)** I chose it; the user can change it.

## 1. Why

NorthBank's core idea is fraud detection that a person can trust. Today every transfer ends as `Completed`. We need a fast, explainable risk score on every transfer, a way to stop risky money before it reaches the receiver, and later three independent LLM opinions that a human agent compares. A person always makes the final decision.

## 2. Goals, non-goals, anti-goals

Goals
- Every new transfer gets a score from 0 to 1, a level, and the list of reasons that made the score.
- High transfers are held: the sender is debited, the receiver is not credited **(user)**.
- An Admin can approve or reject a held transfer, and the money ends in the right place **(user: approve/reject belongs in piece 2)**.
- Piece 3: the three LLMs review medium and high transfers after commit, without slowing or blocking the transfer.

Non-goals (later pieces)
- Agent pages with real data (flagged ledger, case files, decision desk): piece 4.
- "Was this you?" customer confirmation: piece 5.
- Admin-editable rules (`FraudRules` table and page): later. Weights live in code for now **(user: option A)**.
- New-device, location and VPN signals: not recorded at login yet.
- 2FA: parked.

Anti-goals (would be a failure even if it works)
- A score that depends only on the amount.
- An LLM call inside the transfer's database transaction.
- A failed or silent LLM treated as "safe".
- Money created or lost on approve, reject, a double click, or two admins at the same time.

## 3. Approach chosen (user: A)

| Option | Trade-off | Result |
|---|---|---|
| A. `RiskScorer` class, weights in code | Pure logic, easy unit tests, one place to change weights | **Chosen** |
| B. Rules in a `FraudRules` table, editable on the Rules page | Flexible, but more work and that page is still sample data | Later, starting from A |
| C. Rules inline in `SendAsync` | Shortest now, but the method is already about 120 lines and hard to test | Rejected |

## 4. Piece 2 design

### 4.1 Flow inside `TransferService.SendAsync` (my call for the order)

```
validate form → find accounts → collect facts (reads only) → RiskScorer
   → money steps (Take / Give, lower AccountId first) → daily-limit check
   Low / Medium : debit sender, credit receiver, Completed (as today)
   High         : only Take() on the sender (one row locked, so no lock-order problem),
                  sender row = OnHold, no credit row, FraudAlerts saved
   Every transfer: one FraudAssessments row (model `Rules`) + its AssessmentFactors
```

Everything stays in the one existing database transaction.

- The score is computed **before the first balance `UPDATE`**, because the decision "High, skip the credit" must be known before `Give()` can run (when the receiver has the lower id, `Give()` runs first today). Collecting facts uses reads only.
- The daily-limit check stays where it is today, after the sender's row is locked. That is what keeps the limit race-safe.
- The velocity and daily-total signals are read without a lock, so two transfers at the same moment can both score a little low. That is fine for a score; it would not be fine for a limit, and the limit is still protected.
- "New recipient" is read before the beneficiary row is saved, so it is still true at that moment.
- **Every** transfer gets a `Rules` assessment row with its factors (Low, Medium and High), as the brief says. Only High creates the hold and the `FraudAlerts` row. Piece 3 finds Medium transfers through their assessment level.
- `ITransferService.SendAsync` today returns `string?` (error or null). It must also tell the controller that the transfer was held. Change it to return a small result (error text, or sent, or held), and change `CustomerController.Transfer` to show "sent" or "under review" instead of always "sent".

### 4.2 Score signals (my call; the numbers are examples and live in one class)

Score is the sum of the signals that apply, capped at 1.

| Signal | Applies when | Points |
|---|---|---|
| Large amount (added 2026-12-21) | Amount is $1,000 or more, to a known or a new recipient | 0.40 |
| Unusual amount | Amount is under $1,000 but more than 3 times the customer's average completed debit, after at least 3 past transfers. Never together with Large amount. | 0.30 |
| New recipient | No `Beneficiaries` row for this destination for this customer | 0.25 |
| Many transfers fast | 3 or more transfers by this customer in the last 10 minutes, including this one | 0.20 |
| High daily total | Today's total including this transfer is 80% or more of the daily limit | 0.15 |
| Recent wrong passwords | 3 or more failed logins for this user in the last 24 hours (`LoginSessions`) | 0.15 |
| Popular new recipient | 3 or more different customers paid the same destination in the last 24 hours | 0.25 |

Levels (from the brief): Low under 0.40, Medium 0.40 to 0.69, High 0.70 or more. One signal alone is Low, except Large amount, which is Medium by itself. Two or three signals make Medium or High, so a normal customer who sends to a new recipient is not blocked.

### 4.3 Money rules for a held transfer

- The sender's balance goes down at once and stays down while the transfer is `OnHold`.
- The sender's `Transactions` row has `Status = OnHold`. There is no `Credit` row for the receiver yet.
- The held amount counts toward the sender's daily limit. The limit query already skips `Failed` and `Cancelled`; it must also skip `Blocked`, so a rejected transfer does not use up the day's limit.
- The wrong-password signal works: `AuthService` saves every failed try as a `LoginSessions` row with the user's id (`IsSuccessful = false`). It only exists for emails that belong to a real user, which is what we need.
- The customer sees `OnHold` in their history. The success message says the transfer is under review.

### 4.4 Approve and reject (Admin action)

Both actions run in one database transaction and start with a conditional update `Transactions SET Status = ... WHERE TransactionId = @id AND Status = 'OnHold'`. If that update changes 0 rows, someone else already decided, and nothing else happens. This makes a double click or two admins safe.

- **Approve:** credit the receiver if it is a NorthBank account (conditional `UPDATE` with `Status = 'Active'`) and write their `Credit` row. Sender row becomes `Completed` with `CompletedAt`. Alert becomes `Cleared`. If the receiver cannot receive money (closed or frozen), the approve fails with a message and the transfer stays `OnHold`. For an outside bank (SWIFT) there is nothing to credit.
- **Reject:** add the amount back to the sender's balance with a conditional `UPDATE` that does **not** require the account to be `Active` (a frozen sender must still get their money back) and must change exactly 1 row. The original debit row becomes `Blocked`. **(my call)** A new reversal `Credit` row is added for the sender (type `Refund`, reference `RV-` plus the 12 hex characters of the original), so every balance change has its own `Transactions` row, as the project rule says. Alert becomes `Confirmed`.
- Ledger rule for tests: an account's balance equals the sum of all its `Credit` rows minus the sum of all its `Debit` rows, ignoring rows that are `Failed` or `Cancelled`. An `OnHold` debit counts as a debit. A rejected debit (`Blocked`) still counts, and its `Refund` credit cancels it.
- Each decision writes an `AuditLog` row (who, action, transaction id).
- **Deadlocks:** approve locks the sender's debit row and then the receiver's account row, while a new transfer locks accounts first and then reads `Transactions` for the limit sum. SQL can stop one of them (error 1205). Approve and reject catch error 1205 the same way `SendAsync` does, return "busy, try again", and never commit on an early return.
- Admin and Manager can open the page and post the actions **(user)**. Customers cannot. The controller action uses `[Authorize(Roles = "Admin,Manager")]`. The audit row stores the user's id and role, so we can see who decided.
- POST forms have `[ValidateAntiForgeryToken]`. The transaction id comes from the form, the role from the cookie.

### 4.5 Database changes (one migration, from `Database/NorthBank.sql`)

New tables with all keys, uniques, CHECKs and defaults copied from the script: `FraudModels`, `FraudAssessments`, `AssessmentFactors`, `FraudAlerts`, `AuditLog`.

Left out for now: the column `FraudAlerts.RuleId`, because it points to `FraudRules`, which we do not have yet. `AuditLog.UserId` is kept, because `Users` exists.

One change from the script: the CHECK `CK_Transactions_Type` gets a new allowed value `Refund`, for the reversal row on reject. Update `TransactionConfiguration` and the migration, and note it in `HIGH_LEVEL_DESIGN.md`.

`FraudModels` gets one seeded row for the rule score: name `Rules`, `ModelKind = Classifier`. Piece 3 adds the three LLM rows (`ModelKind = LLM`).

### 4.6 Code shape (follows `CLAUDE.md`)

- New: `Services/RiskScorer.cs` (pure, no database), `Services/IFraudReviewService` + implementation for approve and reject, DTOs for the admin page, entity classes and `Data/Configurations` for the new tables.
- Changed: `TransferService.SendAsync` (collect facts, call scorer before any money step, skip `Give()` and write the hold records for High, save the `Rules` assessment for every transfer, skip `Blocked` in the limit query); the return type of `SendAsync` and `CustomerController.Transfer` (sent or held message); `AdminController` (one small action pair and a list of held transfers).
- Controllers stay thin; logic stays in services behind interfaces, registered in `Program.cs`.

### 4.7 Tests

A new xUnit project, as `CLAUDE.md` requires tests after code changes.
- `RiskScorer`: each signal alone, the 0.40 and 0.70 borders, the cap at 1, a new customer with no history.
- `TransferService` and approve/reject on a throwaway SQL Server database: High is debited but the receiver is not credited; approve credits once; reject refunds once; double approve is refused; balances plus held amounts always add up.

## 5. Piece 3 design (summary; its own plan comes later)

Decision 006: Groq, three families, independent committee.

- After a transfer commits with Medium or High, a background job calls the three models at the same time (`Task.WhenAll`). Nothing waits for them. **(my call: a `BackgroundService` that finds flagged transfers with no LLM assessments yet and handles them, so a restart does not lose work.)**
- Input is features only: amount against the customer's average, new recipient yes or no, transfers in the last 10 minutes, wrong passwords, and the rule score. No names, no account numbers.
- Each model must reply with JSON: score, level, confidence and short reasons. The reply is validated. A bad, empty, late or 429 reply is stored as no opinion, never as safe.
- Each answer is one `FraudAssessments` row per model with its `AssessmentFactors`. The agent compares them in piece 4. A model's answer can raise a Medium transfer to an alert, but never changes balances.
- Groq key in `dotnet user-secrets`. Model names and base URL in config, so Ollama can replace Groq.
- Unit tests use a fake HTTP handler (no real Groq calls).

## 6. What is left to the builder

Exact SQL column types beyond the script, class and file names, the layout of the admin hold page, and the size of the first test set.

## 7. Open questions

None. The user chose Admin and Manager for approve and reject (2026-12-06). Waiting for the user to approve this document.
