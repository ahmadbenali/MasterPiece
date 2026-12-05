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
- Migrations `InitialCreate` and `OneAccountPerCustomer` (2026-12-05, decision 005) cover 6 tables: Users, Customers, Accounts, Beneficiaries, LoginSessions, Transactions.
- Columns present in the script but missing from the classes so far: Accounts (Iban, Nickname, Currency, InterestRateApy, InterestAccrued, ClosedAt), Customers (CustomerType, Tier, NationalId, DateOfBirth, Address, HomeBranchId, RelationshipManagerId), Beneficiaries (SwiftCode, Country, IsVerified), Transactions (CardId, SessionId, CategoryId, Currency, Fee), LoginSessions (DeviceId, IpAddress, Location, NetworkType, AuthMethod, IsRecognized, EndedAt, RevokedAt, RevokedBy).

## 4. Feature map and progress

| Area | Backend and database | Screens | Status |
|---|---|---|---|
| Sign-up, login, logout, roles, wrong-password limit | AuthService, Users, LoginSessions | Login, CustomerLogin, Logout | [x] |
| Accounts (one per customer, Checking or Savings) | Accounts, Customers | Customer/Accounts, Customer/Index | [x] |
| Transfers (internal and outgoing) with daily limit, history | TransferService, Transactions, Beneficiaries | Transfer, review popup, history on the page | [x] |
| EF migrations (code first) | Migrations, Configurations | none | [x] baseline |
| Risk score on every transfer (Piece 2) | rules to score, status Completed or OnHold | none yet | [ ] |
| Cash desk (staff deposit and withdraw, AuditLog) | needs its own short design | none yet | [ ] |
| Transaction history page | read from Transactions | Customer/History | [~] sample data |
| Cards | Cards, TransferLimits, FreezeRequests | Customer/Cards | [~] sample data |
| Subscriptions and budgets | Subscriptions, Budgets, SpendingCategories | Customer/Subscriptions | [~] sample data |
| Insights (spending) | SpendingCategories, Transactions | Customer/Insights | [~] sample data |
| ATM locator | Atms, OpeningHours | Customer/Atm | [~] sample data |
| Security page, devices, trusted devices | Devices, SecuritySettings | Customer/Security | [~] sample data |
| Profile | Users, Customers | Customer/Profile | [~] sample data |
| 2FA and verification codes | VerificationCodes, Notifications | Account/Verification | [ ] parked, build when asked |
| Fraud assessment by three LLMs (Piece 3) | FraudModels, FraudAssessments, AssessmentFactors | Admin/Assessment | [ ] LLM hosting undecided |
| Fraud rules management | FraudRules, FraudRuleChanges | Admin/Rules | [~] sample data |
| Flagged transfers, live stream, alerts | FraudAlerts, WatchlistChecks | Admin/Flagged, Admin/Stream | [~] sample data |
| Customer confirmation of suspicious transfers | CustomerConfirmations | Customer/FraudConfirmation | [~] sample data |
| Fraud cases: investigation, evidence, decision | FraudCases, CaseTimelineEvents, CaseEvidence, CaseDecisions | Admin/Cases, Investigation, Decision, CaseSaved | [~] sample data |
| Reports and model performance | Reports, ReportCases, ModelPerformance | Admin/Reports, Manager | [~] sample data |
| Staff and branch management | Staff, Branches | Admin/Management | [~] sample data |
| Audit log | AuditLog | none | [ ] |

"Sample data" means the screen exists as static HTML in `Views` with made-up numbers and no database behind it.

## 5. Tables in the target schema and where each stands

- In the database now (6): Users, Customers, Accounts, Beneficiaries, LoginSessions, Transactions.
- Still only in the SQL script (30): Branches, Staff, Cards, TransferLimits, FreezeRequests, Devices, SecuritySettings, VerificationCodes, Notifications, SpendingCategories, Budgets, Subscriptions, Atms, OpeningHours, FraudModels, FraudRules, FraudRuleChanges, FraudAssessments, AssessmentFactors, FraudAlerts, WatchlistChecks, CustomerConfirmations, FraudCases, CaseTimelineEvents, CaseEvidence, CaseDecisions, ModelPerformance, Reports, ReportCases, AuditLog.

## 6. Suggested order of work

1. Piece 2, risk score: rules produce a score, status becomes Completed or OnHold in `TransferService.SendAsync`. Needs FraudRules, FraudAssessments and FraudAlerts tables, so the first real use of the "add tables with a migration" routine.
2. Admin flagged list and case workflow on real data (FraudCases and the case tables).
3. Customer confirmation of held transfers.
4. Cash desk with AuditLog.
5. Piece 3, LLM assessment, after the hosting decision.
6. Remaining customer pages (history, cards, subscriptions, insights, ATM, security, profile) moved from sample data to real data, one at a time.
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

- Where the three LLMs run: Ollama on the PC or a cloud API. Decide before Piece 3.
- 2FA: designed but parked.
- Cash desk: needs a short design before any code (`decisions/004-cash-desk-staff-only.md`).

## 9. How to keep this file useful

After each finished feature: tick its row in section 4, move tables between the lists in section 5, update `STATUS.md`, and rebuild the graph (`python graphify-out/build_notes.py`, then `python graphify-out/build.py`, from `NorthBank/`).
