# Risk score and hold (piece 2) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every transfer gets a rule score; High transfers are held (sender debited, receiver not credited) until an Admin or Manager approves or rejects them.

**Architecture:** A pure `RiskScorer` turns facts into a score and reasons. `TransferService.SendAsync` collects facts before any balance update, saves a `Rules` assessment for every transfer, and for High only runs `Take()`. A new `FraudReviewService` approves or rejects held transfers in one conditional-update transaction. Piece 3 (LLMs) gets its own plan later.

**Tech Stack:** ASP.NET Core 10 MVC, EF Core 10 (code first), SQL Server, xUnit (new).

**Spec:** `docs/superpowers/specs/2026-12-06-risk-score-and-hold-design.md`

## Global Constraints

- Levels: Low under 0.40, Medium 0.40 to 0.69, High 0.70 or more. Score = sum of applied signals, capped at 1.
- Weights: unusual amount 0.30, new recipient 0.25, many transfers fast 0.20, high daily total 0.15, wrong passwords 0.15, popular new recipient 0.25.
- Money changes happen in one database transaction, each with a `Transactions` row (`CLAUDE.md`).
- Controllers stay thin; logic in `Services/` behind an interface, registered in `Program.cs`; forms use DTOs; primary constructors; no repository pattern.
- Every POST has `[ValidateAntiForgeryToken]`; roles come from the cookie, never from the form.
- Schema changes: entity class + `Data/Configurations` + migration, checked against `Database/NorthBank.sql`. One allowed difference: `CK_Transactions_Type` also allows `Refund`.
- Tests use a throwaway SQL Server database (`NorthBank_test_<guid>`), never `NorthBank`.
- Commit only when the user asks, only the files of the task.
- Teaching mode: the user may prefer to type the code; show it and explain it in B1-B2 English with Arabic for advanced words, one task at a time, ending with how to test.

## Review Focus

- A new customer with no history must not crash the scorer (no average, no division).
- Double approve, double reject, or approve and reject at the same moment: exactly one wins, money moves once.
- Receiver frozen or closed at approve time: approve fails, the transfer stays `OnHold`, nothing is credited.
- A frozen sender still gets the refund on reject.
- A High transfer to an outside bank (no NorthBank receiver): hold, approve completes without a credit row, reject refunds.
- A held transfer uses the daily limit; a `Blocked` one does not.
- A customer cannot approve or reject (role check), and a posted id of a non-held transfer does nothing.

## File Structure

- Create `tests/NorthBank.Web.Tests/` (xUnit project, added to `MasterPiece.sln`): `RiskScorerTests.cs`, `DbFixture.cs`, `TransferHoldTests.cs`, `FraudReviewTests.cs`.
- Create `Services/RiskScorer.cs`, `Services/IFraudReviewService.cs`, `Services/FraudReviewService.cs`.
- Create `Models/FraudModel.cs`, `FraudAssessment.cs`, `AssessmentFactor.cs`, `FraudAlert.cs`, `AuditLog.cs` and one `Data/Configurations/*Configuration.cs` each.
- Modify `Services/TransferService.cs`, `Services/ITransferService.cs`, `Controllers/CustomerController.cs`, `Controllers/AdminController.cs`, `Data/NorthBankDbContext.cs`, `Data/Configurations/TransactionConfiguration.cs`, `Program.cs`.
- Create `DTOs/HeldTransferDto.cs`, `Views/Admin/Held.cshtml`.

---

### Task 1: Test project and `RiskScorer`

**Files:**
- Create: `tests/NorthBank.Web.Tests/NorthBank.Web.Tests.csproj`, `tests/NorthBank.Web.Tests/RiskScorerTests.cs`, `src/NorthBank.Web/Services/RiskScorer.cs`
- Modify: `MasterPiece.sln` (add the test project)

**Interfaces:**
- Produces:
  - `public record RiskFacts(decimal Amount, decimal? AverageDebit, int PriorTransferCount, bool NewRecipient, int TransfersLast10Min, decimal DailyTotalWithThis, decimal? DailyLimit, int FailedLoginsLast24h, int OtherCustomersSameNewRecipient24h)` (`TransfersLast10Min` includes this transfer)
  - `public record RiskFactor(string Name, decimal Weight)`
  - `public record RiskResult(decimal Score, string Level, IReadOnlyList<RiskFactor> Factors)`
  - `public static class RiskScorer { public static RiskResult Score(RiskFacts f); }` in namespace `NorthBank.Web.Services`
  - Factor names (exact): `UnusualAmount`, `NewRecipient`, `ManyTransfersFast`, `HighDailyTotal`, `RecentWrongPasswords`, `PopularNewRecipient`.

- [ ] **Step 1: Create the xUnit project** targeting `net10.0`, referencing `NorthBank.Web`, with packages `Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio`, `Microsoft.EntityFrameworkCore.SqlServer`. Add to the solution. Run `dotnet test` and expect 0 tests, no errors.
- [ ] **Step 2: Write the failing tests** in `RiskScorerTests.cs` (build a `RiskFacts` with all-quiet defaults and change one field each time):
  - `Quiet_transfer_is_Low_with_score_0`
  - `Each_signal_alone_adds_exactly_its_weight_and_is_Low` (theory over the six signals; unusual amount: amount `1000` with `AverageDebit 100`, `PriorTransferCount 5`)
  - `Amount_over_3x_average_triggers_UnusualAmount`; `Amount_exactly_3x_average_does_not`
  - `New_customer_under_3_transfers_uses_1000_dollar_rule` (`PriorTransferCount 2`, `AverageDebit null`: 999.99 no, 1000 yes)
  - `Daily_total_at_80_percent_of_limit_triggers` (2000 of 2500 yes, 1999.99 no); `Null_limit_never_triggers_HighDailyTotal`
  - `Three_fast_transfers_trigger`; `Two_do_not`; `Three_failed_logins_trigger`; `Three_other_customers_trigger`
  - `Border_0_40_is_Medium_and_0_399_is_Low` (new recipient 0.25 + daily 0.15 = 0.40 → Medium)
  - `Border_0_70_is_High` (0.30 + 0.25 + 0.15 = 0.70) and `Score_is_capped_at_1` (all six = 1.30 → 1.000)
  - `Factors_list_names_each_applied_signal_with_its_weight`
- [ ] **Step 3: Run the tests; expect compile failure** (types not defined).
- [ ] **Step 4: Implement `RiskScorer.Score`** with the weights from Global Constraints as `private const decimal` fields. Round the score to 3 decimals (column is `DECIMAL(4,3)`). Level strings: `Low`, `Medium`, `High`.
- [ ] **Step 5: Run the tests; expect all pass.**
- [ ] **Step 6: Commit** (only when the user asks): `git add tests MasterPiece.sln src/NorthBank.Web/Services/RiskScorer.cs`.

### Task 2: New tables and migration

**Files:**
- Create: `Models/FraudModel.cs`, `FraudAssessment.cs`, `AssessmentFactor.cs`, `FraudAlert.cs`, `AuditLog.cs`; matching `Data/Configurations/*Configuration.cs`; `tests/NorthBank.Web.Tests/DbFixture.cs`
- Modify: `Data/NorthBankDbContext.cs` (five `DbSet`s), `Data/Configurations/TransactionConfiguration.cs` (add `Refund` to `CK_Transactions_Type`)
- Generated: migration `AddFraudHold`

**Interfaces:**
- Produces:
  - Entities with the properties and rules of `FraudModels`, `FraudAssessments`, `AssessmentFactors`, `FraudAlerts` (without `RuleId`), `AuditLog` from `Database/NorthBank.sql` lines 369-449 and 578-591 (keys, UNIQUE `(TransactionId, ModelId)`, `UQ_FraudModels (Name, Version)`, unique `FraudAlerts.TransactionId`, CHECKs, sizes, defaults, FKs with `NoAction`, cascade only `AssessmentFactors` → `FraudAssessments`, index `IX_AuditLog_Entity`).
  - Seed row `FraudModel { ModelId = 1, Name = "Rules", Version = "1", ModelKind = "Classifier", Provider = "NorthBank", IsActive = true }` through `HasData`.
  - `DbFixture : IAsyncLifetime` with `string ConnectionString`, `NorthBankDbContext NewContext()`; it creates `NorthBank_test_<guid>`, runs `Database.MigrateAsync()`, and drops the database on dispose. Test classes use `IClassFixture<DbFixture>`.

- [ ] **Step 1: Write the failing test** `DbFixture_migrates_and_seeds_Rules_model` in a `MigrationTests.cs`: after the fixture starts, `FraudModels` has one row named `Rules`, and inserting a `Transactions` row with `TransactionType = "Refund"` succeeds while `"Bogus"` throws.
- [ ] **Step 2: Run it; expect FAIL** (no fixture, no tables).
- [ ] **Step 3: Add entities, configurations, `DbSet`s, the `Refund` CHECK change.** Create the migration: `dotnet ef migrations add AddFraudHold` (from `src/NorthBank.Web`).
- [ ] **Step 4: Read the migration `Up()`** and compare with the SQL script: every UNIQUE, CHECK, FK and default present.
- [ ] **Step 5: Run the test; expect PASS.** Then apply to the real database only after the user agrees: `dotnet ef database update`.
- [ ] **Step 6: Commit** when asked (migration, models, configurations, test files).

### Task 3: Score every transfer and hold High

**Files:**
- Modify: `Services/ITransferService.cs`, `Services/TransferService.cs`, `Controllers/CustomerController.cs`
- Test: `tests/NorthBank.Web.Tests/TransferHoldTests.cs`

**Interfaces:**
- Consumes: `RiskScorer.Score`, `RiskFacts`, entities from Task 2, `DbFixture`.
- Produces:
  - `public enum SendOutcome { Sent, Held, Refused }` and `public record SendResult(SendOutcome Outcome, string? Error = null)` in `Services`.
  - `Task<SendResult> SendAsync(int customerId, TransferDto dto)` replaces `Task<string?>`.
  - `Held` also sets nothing else for the caller; the controller shows "under review".

- [ ] **Step 1: Write failing tests** (seed customers and accounts directly in the throwaway DB; build `TransferService(db)`):
  - `Low_transfer_completes_credits_receiver_and_saves_Rules_assessment` (assessment row with `RiskLevel = "Low"` exists for every transfer).
  - `Medium_transfer_completes_and_is_assessed_Medium` (new recipient + 3 fast transfers = 0.45).
  - `High_transfer_debits_sender_only_and_is_OnHold` (sender row `OnHold`, no `Credit` row, receiver balance unchanged, one `FraudAlerts` row `Pending`, factors saved).
  - `High_transfer_to_lower_account_id_receiver_still_not_credited` (receiver id lower than sender id, covers the `receiverFirst` path).
  - `High_transfer_to_outside_bank_is_held`.
  - `Held_amount_counts_toward_daily_limit_but_Blocked_does_not`.
  - `New_customer_with_no_history_does_not_crash`.
  - `Failed_logins_and_other_customers_feed_the_score` (3 failed `LoginSessions` rows, 3 other customers' `Beneficiaries` for the destination created today).
- [ ] **Step 2: Run them; expect FAIL** (signature and behavior missing).
- [ ] **Step 3: Change `SendAsync`.** Order: validate → find accounts → **collect facts with reads only and score** → balance steps (for High run only `Take()`; otherwise as today) → daily-limit check (keep position; its status filter also excludes `Blocked`) → beneficiary → ledger rows. Save the `Rules` `FraudAssessments` row (`ModelId 1`) and its `AssessmentFactors` for every transfer; for High set the sender row `Status = "OnHold"`, skip the receiver `Credit` row, add `FraudAlerts` (`Pending`, `Indicators` = factor names joined by ` · `). Fact definitions: `AverageDebit` = average amount of the sender's `Completed` `Transfer` debits; `PriorTransferCount` = their count; `TransfersLast10Min` = rows in the last 10 minutes + 1; `DailyTotalWithThis` = today's sum (same filter as the limit) + amount; `FailedLoginsLast24h` = `LoginSessions` with `IsSuccessful = false` for the customer; `OtherCustomersSameNewRecipient24h` = distinct other `CustomerId`s in `Beneficiaries` with the same `AccountOrIban` created in the last 24 hours (0 when the recipient is not new to this customer).
- [ ] **Step 4: Update `CustomerController.Transfer`:** `Sent` keeps the current message; `Held` sets `TempData["Message"]` to "{amount} to {recipient} is under review. It will be sent after a check."; `Refused` behaves as before. Keep the existing ModelState error path.
- [ ] **Step 5: Run the new tests and the existing ones; expect all pass.**
- [ ] **Step 6: Commit** when asked.

### Task 4: Approve and reject service

**Files:**
- Create: `Services/IFraudReviewService.cs`, `Services/FraudReviewService.cs`
- Modify: `Program.cs` (register `IFraudReviewService` as scoped)
- Test: `tests/NorthBank.Web.Tests/FraudReviewTests.cs`

**Interfaces:**
- Consumes: held transactions from Task 3.
- Produces:
  - `public record HeldTransferDto(long TransactionId, DateTime CreatedAt, string SenderName, string Recipient, decimal Amount, decimal Score, string Level, string Reasons)` in `DTOs/HeldTransferDto.cs`
  - `Task<List<HeldTransferDto>> GetHeldAsync()` (OnHold, oldest first)
  - `Task<string?> ApproveAsync(long transactionId, int reviewerUserId, string reviewerRole)` and `Task<string?> RejectAsync(...)` with the same parameters; `null` = done, text = why not.

- [ ] **Step 1: Write failing tests:**
  - `Approve_credits_receiver_once_completes_sender_row_clears_alert_and_writes_audit`
  - `Approve_outside_bank_has_no_credit_row`
  - `Approve_when_receiver_frozen_fails_and_stays_OnHold`
  - `Reject_refunds_sender_with_Refund_row_marks_Blocked_confirms_alert_and_writes_audit` (balance back to the start; ref `RV-` + the 12 hex characters)
  - `Reject_refunds_even_when_sender_account_is_frozen`
  - `Second_approve_or_reject_on_same_transfer_does_nothing_and_returns_a_message` (sequential), and `Concurrent_approve_and_reject_exactly_one_wins` (`Task.WhenAll` on two contexts)
  - `Unknown_or_not_held_id_returns_a_message`
  - `Ledger_rule_holds_after_every_scenario` (per account: credits minus debits ignoring `Failed`/`Cancelled` equals the balance minus the opening balance).
- [ ] **Step 2: Run; expect FAIL.**
- [ ] **Step 3: Implement.** Each action: begin a transaction; `ExecuteUpdate` the sender's `Transactions` row `WHERE TransactionId = @id AND Status = 'OnHold' AND TransactionType = 'Transfer' AND Direction = 'Debit'` to the new status; 0 rows = return "Already decided or not found" without committing. Approve then credits the receiver with a conditional `UPDATE ... Status = 'Active'` (0 rows = rollback, return "The receiver cannot receive money"). Reject refunds with an `UPDATE` that does not check `Status` and must change exactly 1 row. Catch `SqlException` 1205 and return "The bank was busy. Please try again." Write the `AuditLog` row (`UserId`, `Action` = `ApproveTransfer` or `RejectTransfer`, `EntityType = "Transaction"`, `EntityId`, `Details` = reviewer role).
- [ ] **Step 4: Run; expect all pass.**
- [ ] **Step 5: Commit** when asked.

### Task 5: Admin page for held transfers

**Files:**
- Modify: `Controllers/AdminController.cs`
- Create: `Views/Admin/Held.cshtml`
- Test: `tests/NorthBank.Web.Tests/HeldControllerTests.cs`

**Interfaces:**
- Consumes: `IFraudReviewService` (Task 4).
- Produces: `GET /admin/held`, `POST /admin/approve` and `POST /admin/reject` (form field `transactionId`), all under the class's `[Authorize(Roles = "Admin,Manager")]`; both POSTs carry `[ValidateAntiForgeryToken]` and redirect back to `Held` with a `TempData["Message"]`.

- [ ] **Step 1: Write failing tests** with fake `IFraudReviewService`: `Approve_passes_cookie_user_id_and_role_not_form_values`; `Approve_and_Reject_have_antiforgery_attribute`; `Held_action_class_requires_Admin_or_Manager` (reflection on the attributes).
- [ ] **Step 2: Run; expect FAIL.**
- [ ] **Step 3: Add the three actions** (`ClaimTypes.NameIdentifier` and `ClaimTypes.Role` from `User`) and `Held.cshtml`: a table (time, sender, recipient, amount, score, level, reasons) with an Approve and a Reject button per row inside a form with `@Html.AntiForgeryToken()`. Reuse the layout and the CSS classes of the existing admin views. Do not use `[AllowAnonymous]`.
- [ ] **Step 4: Run the tests; expect pass.**
- [ ] **Step 5: Manual check** (user): log in as `admin@northbank.test`, open `/admin/held`; as the customer send three transfers within 10 minutes to a new recipient, the last one of $1,000 or more (new recipient 0.25 + fast 0.20 + unusual amount 0.30 = 0.75, High), see that last transfer held, approve one and reject one, and check balances in both accounts.
- [ ] **Step 6: Commit** when asked.

### Task 6: Notes

**Files:** Modify `docs/STATUS.md`, `docs/HIGH_LEVEL_DESIGN.md` (tick piece 2 rows, move the 5 tables to the "in the database" list, note the `Refund` CHECK), `docs/decisions/` (add `007-hold-and-reject-ledger.md`: reversal `Refund` row, `Blocked` rule), `docs/architecture.md` if it lists services.

- [ ] **Step 1: Update those files.** Run `python graphify-out/build_notes.py` then `python graphify-out/build.py` from `NorthBank/`.
- [ ] **Step 2: Run `dotnet test` and `dotnet build`; expect all green.**
