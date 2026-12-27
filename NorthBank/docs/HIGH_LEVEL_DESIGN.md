# NorthBank: high-level design and progress tracker

Updated 2026-12-05. Open `STATUS.md` for the day-to-day "where we stopped" note. This file is the big picture: what the system is, how it is built, and what is done or left.

Legend: [x] done and tested, [~] in progress or only sample data, [ ] not started.

## 1. What NorthBank is

A bank web app with fraud detection. Three roles use it:

- **Customer**: sees accounts, sends transfers, manages cards, subscriptions and security.
- **Admin (fraud agent)**: reviews flagged transfers, opens and decides fraud cases, edits rules.
- **Manager**: oversees reports and staff.

Three LLMs (multi-LLM) will help score transfers. Where they run is still undecided (see section 8).

## 2. Architecture

ASP.NET Core MVC on .NET 10, one web project, SQL Server through EF Core 10 (code first).

```
Browser (Razor views, JS, CSS)
   |
Controllers (Account, Customer, Admin, Manager, Home)   thin: read the cookie, call a service, return a view
   |
Services (IAuthService, ITransferService)               business rules, one database transaction per action
   |
NorthBankDbContext + Data/Configurations                EF Core mapping: keys, unique, FKs, CHECKs, defaults
   |
SQL Server database "NorthBank"                         created and changed only by EF migrations
```

Folders in `NorthBank/src/NorthBank.Web`: `Controllers`, `Services`, `Models` (entities), `DTOs` (data moved between layers), `Data` (DbContext and `Configurations`), `Migrations`, `Views`, `TagHelpers`.

Patterns in use: MVC, service layer behind interfaces with dependency injection, DTOs, Post/Redirect/Get, anti-forgery tokens, cookie authentication with role-based `[Authorize]`, rich entity factory (`Account.Open`), a unique `TransactionRef` as the double-click guard, lock ordering plus conditional `UPDATE` for balance changes.

## 3. Database approach (changed 2026-12-05)

Code first with EF migrations. This replaces the earlier rule "SQL script is the source of truth, no migrations".

- `Database/NorthBank.sql` is now only the **checklist** of the full target schema (36 tables). It is no longer run.
- When a feature needs a column or table: add it to the entity class, add its keys, unique indexes, foreign keys, CHECKs, sizes and defaults in `Data/Configurations`, compare with the SQL script so nothing is lost, then run `dotnet ef migrations add <Name>` and `dotnet ef database update`.
- Migrations `InitialCreate`, `OneAccountPerCustomer` (2026-12-05, decision 005), `AddFraudHold` (2026-12-07), `AddLlmModels` and `AddAssessmentFeatures` (2026-12-15; written, applied only to throwaway databases so far) cover 11 tables: Users, Customers, Accounts, Beneficiaries, LoginSessions, Transactions, FraudModels, FraudAssessments, AssessmentFactors, FraudAlerts, AuditLog. One difference from the SQL script: `CK_Transactions_Type` also allows `Refund` (decision 007).
- Columns present in the script but missing from the classes so far: Accounts (Iban, Nickname, Currency, InterestRateApy, InterestAccrued, ClosedAt), Customers (CustomerType, Tier, NationalId, DateOfBirth, Address, HomeBranchId, RelationshipManagerId), Beneficiaries (SwiftCode, Country, IsVerified), Transactions (CardId, SessionId, CategoryId, Currency, Fee), LoginSessions (DeviceId, IpAddress, Location, NetworkType, AuthMethod, IsRecognized, RevokedAt, RevokedBy), Cards (CardToken, CardType, CardTier, HolderName; ExpiresOn replaces ExpiryMonth and ExpiryYear), Atms (BranchId, Is24Hours, IsActive).

## 4. Feature map and progress

| Area | Backend and database | Screens | Status |
|---|---|---|---|
| Sign-up, login, logout, roles, wrong-password limit | AuthService, Users, LoginSessions | Login, CustomerLogin, Logout | [x] |
| Accounts (one per customer, Checking or Savings) | Accounts, Customers | Customer/Accounts, Customer/Index | [x] |
| Transfers (internal and outgoing) with daily limit, history | TransferService, Transactions, Beneficiaries | Transfer, review popup, history on the page | [x] |
| EF migrations (code first) | Migrations, Configurations | none | [x] baseline |
| Risk score on every transfer (Piece 2) | `RiskScorer`, `TransferService`, FraudAssessments, AssessmentFactors | popup "under review" | [x] done 2026-12-15 |
| Hold, approve and reject High transfers (Piece 2) | `FraudReviewService`, FraudAlerts | Admin/Held, decided on Admin/Decision with a reason | [x] done 2026-12-15, reason 2026-12-23 |
| Cash desk (staff deposit and withdraw, AuditLog) | `CashDeskService`, Transactions, AuditLog | Admin/CashDesk | [x] built 2026-12-23 (decision 004) |
| Transaction history page | read from Transactions | Customer/History | [x] built 2026-12-21, search, filter and pages |
| Cards: freeze and settings (no card payments yet) | Cards | Customer/Index | [x] built 2026-12-22 (decision 014) |
| Subscriptions | SubscriptionPlans, Subscriptions, Transactions | Customer/Subscriptions | [x] built 2026-12-21, paid automatically (decision 011) |
| Budgets | Budgets, SpendingCategories | none | [ ] |
| Insights (spending) | SpendingCategories, Transactions | Customer/Insights | [x] built 2026-12-21, the customer chooses the category (decision 010) |
| ATM locator | Atms | Customer/Atm | [x] built 2026-12-22 (decision 015) |
| Security page: logins, own transfer limits | LoginSessions, TransferLimits | Customer/Security | [x] built 2026-12-22 (decision 013) |
| Profile | Users, Customers, UserPhotos | Customer/Profile | [x] built 2026-12-22 (decision 012) |
| Customer notifications: bell and list | `NotificationService`, Notifications | Customer/Notifications, bell on every customer page | [x] built 2026-12-23 (decision 016) |
| Approval of new customers | `CustomerAdminService`, Users, Customers, Accounts, AuditLog | Account/Login (sign-up), Account/Submitted, Admin/NewCustomers | [x] built 2026-12-23 (decision 020) |
| Help assistant (RAG, only questions) | `HelpService`, `HelpLibrary`, `Help/*.md`, Groq | Help panel on every logged-in page | [x] built 2026-12-24 (decision 021) |
| Device alerts: "Is this you?" | LoginSessions, Notifications | every customer page (`device-alerts.js`) | [x] built 2026-12-25 (decision 023) |
| Request money | `MoneyRequestService`, MoneyRequests, `TransferService` | Customer/Requests | [x] built 2026-12-27 (decision 025) |
| Savings pots | `PotService`, SavingsPots, Transactions | Customer/Pots | [x] built 2026-12-27 (decision 026) |
| Contact form and staff inbox | `ContactService`, ContactMessages, AuditLog | Home/Index (`#contact`), Admin/Messages | [x] built 2026-12-25 (decision 024) |
| Transfer PIN and favorite recipients | `PinService`, Customers, Beneficiaries | Customer/CreatePin, Transfer, Security | [x] built 2026-12-23 (decision 019) |
| 2FA and verification codes | VerificationCodes | Account/Verification | [ ] parked, build when asked |
| Fraud assessment by three LLMs (Piece 3) | FraudModels, FraudAssessments, AiSummaries, `LlmAssessmentWorker` (decisions 008, 018) | Admin/Held, Assessment, Decision | [x] built 2026-12-15, summary of the opinions 2026-12-23 |
| Fraud rules management | FraudRules, AuditLog | Admin/Rules | [x] built 2026-12-21, three limits a manager can change (decision 009) |
| Flagged transfers, live stream, alerts | FraudAlerts, WatchlistChecks | Admin/Flagged, Admin/Stream | [~] sample data |
| Customer confirmation of suspicious transfers | CustomerConfirmations | Customer/FraudConfirmation, Admin/Confirmations | [x] built 2026-12-21, one answer per held transfer, advice only |
| Fraud cases: investigation, evidence, decision | FraudAlerts (`AssignedTo`), AuditLog, CaseNotes, CaseFiles | Admin/Cases, Investigation, Decision | [x] built 2026-12-21, notes and evidence 2026-12-23 (decision 017), owner and manager rules 2026-12-24 (decision 022) |
| Reports and model performance | Reports, ReportCases, ModelPerformance | Admin/Reports, Manager | [~] sample data |
| Staff and branch management | Staff, Branches | Admin/Management | [~] sample data |
| Audit log | AuditLog | none | [~] written by every staff action, the cash desk included; read on Reports |

"Sample data" means the screen exists as static HTML in `Views` with made-up numbers and no database behind it.

## 5. Tables in the target schema and where each stands

- In the database now (27): Users, Customers, Accounts, Beneficiaries, LoginSessions, Transactions, FraudModels, FraudAssessments, AssessmentFactors, FraudAlerts, CustomerConfirmations, AuditLog, FraudRules, SpendingCategories, SubscriptionPlans (not in the script), Subscriptions, UserPhotos (not in the script), TransferLimits, Cards, Atms, Notifications (simpler than in the script, decision 016), CaseNotes, CaseFiles, AiSummaries, ContactMessages, MoneyRequests and SavingsPots (the last three not in the script).
- Still only in the SQL script (17): Branches, Staff, FreezeRequests (not needed, decision 014), Devices and SecuritySettings (not needed, decision 013), VerificationCodes, Budgets, OpeningHours (not needed, decision 015), FraudRuleChanges (not needed, decision 009), WatchlistChecks, FraudCases, CaseTimelineEvents, CaseEvidence and CaseDecisions (not needed, decision 017), ModelPerformance, Reports, ReportCases.

## 6. Suggested order of work

1. ~~Piece 2, risk score and hold~~ done (design `superpowers/specs/2026-12-06-risk-score-and-hold-design.md`, plan `superpowers/plans/2026-12-06-risk-score-and-hold.md`). Next: piece 3, the three Groq LLMs (decision 006), with its own plan.
2. Admin flagged list and case workflow on real data (FraudCases and the case tables).
3. ~~Customer confirmation of held transfers~~ done 2026-12-21.
4. ~~Cash desk with AuditLog~~ done 2026-12-23.
5. Piece 3, LLM assessment, after the hosting decision.
6. Done: every customer page shows real data (2026-12-22).
7. Reports and manager pages last, because they read from everything above.

## 7. Known technical debt (from the architecture review, 2026-12-05)

- `Program.cs` holds the development seed code: move it to a `DbSeeder` class.
- `TransferService.SendAsync` is about 120 lines: split into validation, money movement, limit check and ledger writes.
- The service returns `string?` for errors: use a `Result` type.
- Magic strings ("Debit", "Completed", "Active", role names): use enums or constants.
- Controllers pass data with `ViewBag` in places: use view models.
- No test project: money-moving code needs integration tests (balance, daily limit, duplicate reference).
- No `rowversion` concurrency token on `Account` and no audit log yet.
- No rate limiting on login.

## 8. Open decisions

- Where the three LLMs run: decided 2026-12-05, Groq with Llama, gpt-oss and Qwen (`decisions/006-llm-hosting.md`).
- 2FA: designed but parked.

## 9. How to keep this file useful

After each finished feature: tick its row in section 4, move tables between the lists in section 5, update `STATUS.md`, and rebuild the graph (`python graphify-out/build_notes.py`, then `python graphify-out/build.py`, from `NorthBank/`).
