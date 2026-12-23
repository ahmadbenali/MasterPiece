# NorthBank: where we stopped

Updated 2026-12-23. Read this first in a new session, then `NorthBank-Project-Brief.md`.

## Done (all tested by the user, committed in `e28b6d2 Feature Transfare`)

- Auth: cookie login, roles, logout, wrong-password limit, sign-up. See `auth-notes.md`, `decisions/002-cookie-auth.md`.
- Piece 1, accounts and transfers (finished 2026-11-30). See `superpowers/specs/2026-11-24-transfers-design.md` and `superpowers/plans/2026-11-24-transfers.md`.
  - One account per customer, Checking OR Savings, chosen at sign-up (`decisions/003-one-account-per-customer.md`).
  - `TransferService.SendAsync`: one database transaction, conditional UPDATEs, lower AccountId locked first, daily limit $2,500, one-time `TransactionRef`.
  - Transfer page with review popup and history; overview shows real balances and recent activity.

- EF migrations, code first (2026-12-05, `decisions/005-code-first-migrations.md`): `InitialCreate` and `OneAccountPerCustomer` cover the 6 tables in the model. `Database/NorthBank.sql` is now only a checklist. Big picture and tracker: `HIGH_LEVEL_DESIGN.md`.

## Favorites and transfer PIN (done 2026-12-23, not committed)

The Transfer page has "Quick send" for favorites, and a 4-digit PIN is the last step of a transfer. A customer without a PIN must create one before any other customer page opens; it is changed on Security with the password. Code: `PinService`, `CustomerController` (`OnActionExecutionAsync`, `CreatePin`, `ChangePin`, `SetFavorite`), `TransferService.SetFavoriteAsync`, `Views/Customer/CreatePin.cshtml`, `transfer.js`. Migration `AddPinAndFavorites`: applied to the real database the next time the app starts in Development. Claude did it at the user's request. 316 tests pass; the pages were clicked through on a throwaway database. Design: `superpowers/specs/2026-12-23-favorites-and-pin-design.md`, decision 019.

The PIN is 4 boxes, without React: `Views/Customer/_PinInput.cshtml`, with TypeScript and Tailwind sources in `NorthBank/ui`. The built files `wwwroot/js/pin-input.js` and `wwwroot/css/pin-input.css` are saved in the project, so running the app needs no Node. After a change in `ui` or in the Tailwind classes of `_PinInput.cshtml`: `npm install` once, then `npm run build`, in `NorthBank/ui`.

## Staff page colors and hover (2026-12-23, not committed)

Fixed from the user's screen recording, almost all in `admin-dashboard.css`: link hover color in light theme (`--link-hover`), sidebar hover lighter than the current page, score color by risk level, AI cards in one row, Cash desk form gap, file button, notice box. `RiskFactor.Words` shows `LargeAmount` as "Large Amount". 293 tests pass; 18 staff pages were checked in both themes. Customer pages were not checked.

## Logo and login page for a logged-in user (2026-12-23, not committed)

The logo, `/` and `/account/login` now send a logged-in user to their own home page (`HomeController.Index`, `AccountController.Login`). 292 tests pass, and every role was checked in the running app on a throwaway database.

## Logout by POST (2026-12-23, not committed)

Only a POST with a security token logs a user out. `BodyRoleTagHelper` adds the form to every logged-in page, so no view changed. 288 tests pass, and logout was clicked through on a throwaway database. Details: `auth-notes.md`.

## Decision and case pages fixed after the user's test (2026-12-23, not committed)

- The user wanted to reject a transfer, but the server received Approve. The Reject code was right; the form made the mistake easy (see decision 017). Now the choice is explicit and an unclear choice moves no money. That transfer (id 20018, $2,400, outside bank) stays approved.
- Investigation, AI assessment and Decision desk open a list of cases from the menu (`CaseList.cshtml`, on hold first). One case shows its three steps (`_CaseQueue.cshtml`).
- Held transfers uses the same short table (`_CaseTable.cshtml`); the full reasons of the models are on AI assessment.
- 285 tests pass, and the pages were clicked through on a throwaway database.
- The app's connection string comes from user-secrets and points to SQL Server in Docker (`127.0.0.1:14333`), not to the SQL Server on `localhost`, which has an old `NorthBank` database.

Next: the user tests the cash desk, notifications, case notes and AI summary, and chooses the next feature (idea: budgets).

## AI summary of the three opinions (done 2026-12-23, not committed)

AI assessment and Decision desk start with a comparison line made by C# (`TransferCaseDto.OpinionComparison`) and 2-3 sentences written by one extra LLM call. Code: `LlmAssessmentService.SummarizePendingAsync`, `GroqLlmClient.SummarizeAsync`, `AiSummary`, `Views/Admin/_OpinionSummary.cshtml`. Config: `Llm:SummaryModel`. Migration `AddAiSummaries`: applied to the real database the next time the app starts in Development. 282 tests pass. The first real Groq summary (transfer 20018) was good: it gave no advice to approve or reject. Design: `superpowers/specs/2026-12-23-ai-summary-design.md`, decision 018.

## Case notes and evidence (done 2026-12-23, not committed)

Staff write notes on the Investigation page, with an optional PNG, JPG or PDF, and must give a reason to approve or reject on the Decision desk. Held transfers has a Decide link instead of the one-click buttons. Code: `CaseNote`, `CaseFile`, `CaseService` (`GetNotesAsync`, `AddNoteAsync`, `GetFileAsync`), `FraudReviewService.DecideAsync`, `Views/Admin/_CaseNotes.cshtml`. Migration `AddCaseNotes`: applied to the real database the next time the app starts in Development. Claude did it at the user's request. 271 tests pass; the pages were checked on a throwaway database. The advisor found one bug, fixed before the code reached the project: a refused reason could appear in the form of the next case, so `Decision.cshtml` reads `TempData["Reason"]` on every visit. Design: `superpowers/specs/2026-12-23-case-notes-design.md`, decision 017.

## Customer notifications (done 2026-12-23, not committed)

A bell with the unread count on every customer page and the list on `/customer/notifications`. Code: `Notification.For(...)` is called in `TransferService`, `FraudReviewService`, `SubscriptionService` and `CashDeskService`; `NotificationService` reads; `Views/Customer/_Bell.cshtml` is the bell. Migration `AddNotifications`: it is applied to the real database the next time the app starts in Development. Claude did it at the user's request. 256 tests pass; the pages were checked on a throwaway database. Design: `superpowers/specs/2026-12-23-notifications-design.md`, decision 016. In `SubscriptionService.PayAsync`, keep `ChangeTracker.Clear()`: without it, rows of a refused transfer could be saved.

## Cash desk (done 2026-12-23, not committed)

`/admin/cashdesk` for Admin and Manager: record a cash deposit or withdrawal with a reason, and see the latest 20. Code: `CashDeskService`, `CashFormDto`, two `CashDesk` actions in `AdminController`, `Views/Admin/CashDesk.cshtml`. No migration. Claude did it at the user's request. 248 tests pass; the pages were checked on a throwaway database. The advisor found one bug, fixed before the code reached the project: a double click on a withdrawal could say "Not enough money" after the money was taken. Design: `superpowers/specs/2026-12-23-cash-desk-design.md`, plan: `superpowers/plans/2026-12-23-cash-desk.md`, decision 004.

Known: admin pages are squeezed on a phone.

## Now: pieces 2 and 3 (design approved 2026-12-06)

Design: `superpowers/specs/2026-12-06-risk-score-and-hold-design.md`. Next: write the step-by-step plan, then build piece 2 (xUnit project, `RiskScorer`, new tables and migration, hold in `SendAsync`, approve/reject for Admin and Manager), then piece 3.

Plan: `superpowers/plans/2026-12-06-risk-score-and-hold.md`. Mode: the user types the code step by step.
- Task 1 done (2026-12-07): xUnit project `tests/NorthBank.Web.Tests` and `Services/RiskScorer.cs`, 19 tests pass.
- Task 2 done (2026-12-07, Claude did it): five fraud tables, `Refund` allowed in the type CHECK, migration `AddFraudHold`, `DbFixture`; 22 tests pass. The migration is applied to `NorthBank` (2026-12-07).
- Task 3 done (2026-12-15, Claude did it): `SendAsync` scores every transfer before any money moves and holds High ones (sender debited, receiver not credited, `OnHold` row, alert, assessment). New `SendResult`; popup says "Transfer under review". 31 tests pass.
- Task 4 done (2026-12-15, Claude did it): `FraudReviewService` (`GetHeldAsync`, `ApproveAsync`, `RejectAsync`), registered in `Program.cs`. Approve pays the receiver; reject refunds the sender with a `Refund` row; both write `AuditLog`. 40 tests pass.
- Task 5 done (2026-12-15, Claude did it): `/admin/held` for Admin and Manager (list, Approve, Reject), `AdminController` actions, `Views/Admin/Held.cshtml`. Checked end to end with curl on a throwaway database (held, approve, customer refused, missing token gives 400); 48 tests pass. The Reject path is only covered by unit tests, and the page look was not checked in a browser. A "Held transfers" link is in every admin menu and the manager page (the user chose this, 2026-12-15); `Exit` and `Login` have no menu.
- Gap closed: held transfers can now be decided.
- Task 6 done (2026-12-15): `HIGH_LEVEL_DESIGN.md` updated, `decisions/007-hold-and-refund-ledger.md` added.
- Whole-branch review done (2026-12-15, fresh reviewer, no Critical findings). Fixed: a rejected destination counted as "trusted", so a retry was sent at once (now still "new recipient"); rejected tries now count as fast transfers; tests use a unique destination each. 50 tests pass.
- Deferred minors: (1) `AddFraudHold.Down()` fails once a `Refund` row exists; (2) "popular new recipient" counts other customers who added the destination in the last 24 hours, not customers who paid it (the spec says "paid"): pick one wording; (3) the Held page look and the Reject click were not checked in a browser.
- Piece 3 spec and plan written (2026-12-15, waiting for the user to review): `superpowers/specs/2026-12-15-llm-committee-design.md`, `superpowers/plans/2026-12-15-llm-committee.md` (6 tasks). First step needs a Groq key from the user, set with `dotnet user-secrets` (never in chat).
- Piece 3 built (native, here, 2026-12-15, tasks 1-6; 88 tests pass; decision 008). The LLMs now get raw numbers only (new column `FraudAssessments.Features`, saved by `TransferService`): the first real run showed them copying the rule score, with raw numbers they disagree (0.50 / 0.45 / 0.35 against rules 0.70). Real run on a throwaway DB with the real Groq key worked. `/admin/held` shows each model's level, score and reasons. Llama is gone from Groq: ModelId 2 is `allam-2-7b`. Migrations `AddLlmModels` (3 rows) and `AddAssessmentFeatures` (1 nullable column) are written; `Program.cs` calls `Migrate()` at startup, so the next `dotnet run` applies them to the real database and, with the key in user-secrets, starts the worker. No commits. Fresh whole-branch review done: no Critical; Important fixed (retries were 5 s apart and could all be spent inside one rate-limit window: now 60 s apart, test A_failed_model_waits_before_the_next_try, 89 tests pass). Deferred minors: `AddLlmModels.Down()` fails once opinions exist; privacy test assertion in GroqLlmClientTests cannot fail (compare with `LlmPrompt.User`); no test for `TimeoutSeconds`; one unexpected exception in a model call drops the other two opinions of that pass; `LlmTryCounter` grows until restart; unused `llm` variable in `Duplicate_row_is_ignored`; Medium transfers are sent to the LLMs but never shown anywhere (uses quota; consider High only); two config files use LF. User tests it by hand next.

- Admin pages on real data (Claude did it, not committed): Live stream and Flagged (2026-12-15). On 2026-12-21: the sidebar numbers beside them come from `GetMenuCountsAsync` on every admin page and the manager page, and a new rule `LargeAmount` (+0.40 at $1,000 or more) puts large transfers to known recipients on Flagged. Old transfers keep the score they were given. Overview (`/admin`, 2026-12-21): `GetOverviewAsync` gives counts per UTC day, status shares, High/Medium counts, decisions made today (from `AuditLog`), the riskiest held transfer and the newest 5 rows; the invented numbers with no data behind them (analysts on duty, SLA, average response, open cases) were removed. Investigation, AI assessment and Decision (`/admin/investigation/{id}` and so on, 2026-12-21) show one sent transfer through `GetCaseAsync`; without an id they open the riskiest held transfer, else the newest flagged one, else Flagged. Decision posts to the existing `Approve` and `Reject`. While a transfer is on hold, `_CaseQueue.cshtml` shows Previous, "2 of 5 on hold" and Next (highest rule score first), and a decision on the Decision page opens the next one. Checked in a browser as manager. Dropped from the Decision page because nothing saves them: the written reason and "lock account access". The old sample pages (`*2048`, `CaseSaved`) were deleted on 2026-12-21. Customers & accounts (`/admin/management`, 2026-12-21): `CustomerAdminService` lists real customers and accounts and switches them between Active and Suspended (Admin and Manager, logged in `AuditLog`). A suspended customer cannot log in, and `OnValidatePrincipal` in `Program.cs` ends an open session at the next page; a suspended account cannot send or receive, but a refund of a rejected transfer still arrives. Delete and "View activity" were removed. Reports (`/admin/reports`, 2026-12-21): `GetReportAsync` counts flagged, rejected (fraud) and approved (false alarm) transfers, the last 4 weeks, how often the rules and each AI model agreed with staff, and the newest 20 `AuditLog` rows; `/admin/flaggedcsv` downloads the flagged transfers. The sample SAR XML, the duty summary and the officer card were removed. Customer confirmations (2026-12-21, migration `AddCustomerConfirmations`): a customer with a held transfer sees a notice on Overview, Transfer and Security, and answers once on `/customer/fraudconfirmation` ("Yes, this was me" or "No, this wasn't me"). Staff see every answer on `/admin/confirmations` and on the Decision page. The answer never moves money; a person still approves or rejects. Case management (`/admin/cases`, 2026-12-21, migration `AddCaseAssignment`): one case per held transfer, and the case is its `FraudAlerts` row (no `FraudCases` table). Staff take a case (`AssignedTo`) and release it; a manager can release any case. It closes by itself on approve or reject. Taking a case only shows who works on it: other staff can still decide. SLA and escalation were removed. Agent settings (`/admin/settings`, 2026-12-21): the logged-in admin or manager changes their own name, phone, login email and password (`AuthService`); email and password change in a popup that asks for the current password first (the server checks it again when saving), and wrong tries count toward the login limit. The initials in the top bar come from the login cookie. Agent management (`/manager`, managers only, 2026-12-21): `AgentService` adds, edits, suspends, reactivates and deletes users with the Admin role, each change logged in `AuditLog`. Delete sets the status to Deleted and keeps the row. Suspend and Delete free the agent's open cases. There is no password reset by the manager yet. Fraud rules (`/admin/rules`, managers only, 2026-12-21, migration `AddFraudRules`, decision 009): `FraudRuleService` saves three limits (hold score, large amount, fast transfers) in the one-row table `FraudRules`; `SendAsync` reads them for every transfer, and each change is an `AuditLog` row shown as the history. The points of each rule stay in `RiskScorer`. Staff credentials (`/admin/credentials`, Admin and Manager, 2026-12-21): `AuthService.GetBadgeAsync` shows the logged-in person's name, role, staff number (`ST-` + user id), email, status, date added and latest 10 login tries. Read only; the security key, clearance level, signature and station were removed because nothing saves them. 156 tests pass.
- Customer History (`/customer/history`, 2026-12-21, not committed): was a redirect to the Transfer page. Now `TransferService.GetHistoryPageAsync` shows every transaction of the customer, 25 on a page, with search (description or reference) and money in / money out. Overview and the Transfer page link to it; it is not in the top menu. 161 tests pass.
- Spending insights (`/customer/insights`, 2026-12-21, migrations `AddSpendingCategories` and `AddFriendsAndFamilyCategory`, decision 010, not committed): the customer chooses a category on the transfer form (required, remembered per recipient) and can change it on History. `SpendingService` gives money in, money out, saved, savings rate, the last 6 months and this month's categories. The budget cards were removed: no budget is saved. 166 tests pass.
- Subscriptions (`/customer/subscriptions`, 2026-12-21, migration `AddSubscriptions`, decision 011, not committed): subscribe to a demo company, pause, turn on, cancel. `SubscriptionWorker` pays what is due every minute through `SendAsync`. To test a next month, set `Subscriptions.NextPaymentDate` to yesterday in SQL. 184 tests pass.
- Customer Profile (`/customer/profile`, 2026-12-22, migration `AddUserPhotos`, decision 012, not committed): display name, phone, photo and password are saved in the database; full name, email and customer number are read only. The code is in `AuthService`. 195 tests pass.
- Customer Security (`/customer/security`, 2026-12-22, migration `AddDevicesAndTransferLimits`, decision 013, not committed): where the customer is logged in, log out other devices, the latest 10 logins, own transfer limits inside the bank's limit. A new password logs out every other device, for staff too. Cookies from before this change stop working once. 214 tests pass.
- Customer card (`/customer#cards`, 2026-12-22, migration `AddCards`, decision 014, not committed): one debit card per account, freeze at once, unfreeze with the password, online/contactless/daily limit saved. Nothing uses the settings yet, because there are no card payments. 225 tests pass.
- Customer ATM page (`/customer/atm`, 2026-12-22, migration `AddAtms`, decision 015, not committed): 8 demo locations from the database, search, "Open now" in Jordan time, a real map, nearest to me. 234 tests pass. No customer page shows sample data now.

## Other options (not chosen now)

- **Piece 2, risk score:** every transfer gets a score from rules; low is Completed, medium is Completed and reviewed later, high is OnHold. The status is chosen in `TransferService.SendAsync` (comment "piece 2 decides the status here").

## Open decisions

- Decided 2026-12-05: the LLMs run on Groq with three families (Llama, gpt-oss, Qwen). See `decisions/006-llm-hosting.md`. Still to do before piece 3: create a Groq key and put it in user-secrets.
- Order agreed: test the app on the new database (done), short design for pieces 2 and 3, a unit test project, piece 2 (rules), then piece 3 (LLMs).
- 2FA is designed but parked: build only when asked.

## How we work

- The user is a junior developer. Explain simply (Why, How, What), one step at a time, end with how to test.
- For tasks the user hands over ("you add it"): test in a scratch copy with a throwaway LocalDB database first, then apply to the project keeping line endings and BOM, then tell the user exactly how to test. Never test in the user's project or database.
- Design before code: approaches, a short design the user approves, then a plan.
- Commit only when the user asks.
- After a finished feature: update `docs` notes, this file, and graphify (`python graphify-out/build_notes.py`, then `python graphify-out/build.py`, from `NorthBank/`).

## Still sample data

The admin and manager pages (except the admin Overview, Investigation, AI assessment, Decision, Customers & accounts, Reports, Customer confirmations, Case management, Agent settings, Agent management, Fraud rules, Staff credentials, Live stream, Flagged, Held and the sidebar numbers).
