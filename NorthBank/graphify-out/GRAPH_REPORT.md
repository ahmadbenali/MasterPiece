# Graph Report - NorthBank  (2026-12-22)

## Corpus Check
- 492 files · ~234,132 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 26 file(s) not represented in the graph (top: .css 8, .mmd 6, (none) 4)

## Summary
- 1708 nodes · 5101 edges · 113 communities (58 shown, 55 thin omitted)
- Extraction: 86% EXTRACTED · 14% INFERRED · 0% AMBIGUOUS · INFERRED: 695 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- SendResult
- Fact
- Theory
- LlmOptions
- AuthService
- IActionResult
- SecurityTests
- NorthBank.Web.Migrations
- Task
- NorthBank.Web.Models
- NorthBank.Web.DTOs
- NorthBank.Web.Controllers
- CustomerController
- home.js
- LlmAssessmentServiceTests
- FraudReviewService.GetReportAsync()
- TransferService.SendAsync()
- IFraudReviewService
- StaffProfileTests
- HttpPost
- AgentService
- 2026-11-24-transfers-design.md
- Account
- EntityTypeBuilder
- MigrationBuilder
- NorthBank.Web.Data
- DbFixture
- FraudReviewService
- db
- http
- DbFixture.NewContext()
- DbFixture.SeedCustomerAsync()
- Subscription
- Transaction
- User
- CardService
- auth-notes.md
- NorthBank.Web.Tests.csproj
- workspace.js
- Atm
- ConfirmationTests.Customer_answers_once_and_the_money_does_not_move()
- InsightsDto
- NorthBank.Web.Tests
- NorthBankDbContext
- signin.js
- STATUS.md (where we stopped)
- CustomerController.SetLimits()
- AuditLog
- FraudAssessment
- CaseService
- List
- FraudAlert
- Card
- FraudReviewService.GetCaseAsync()
- BodyRoleTagHelper.cs
- Beneficiary
- FraudModel
- LoginSession
- FraudRule
- OverviewDto
- FakeReview
- CustomerConfirmation
- AssessmentFactor
- SubscriptionPlan
- TransferLimit
- AtmService.GetAsync()
- SecurityService.GetAsync()
- SubscriptionService.GetAsync()
- ConfirmationTests
- FlaggedCsv.Build()
- MenuCountsDto
- 20261205171545_OneAccountPerCustomer.Designer.cs
- 20261215170846_AddLlmModels.Designer.cs
- 20261221092116_AddCustomerConfirmations.Designer.cs
- admin-shell.js
- ErrorViewModel
- List<NorthBank.Web.DTOs.AtmDto>
- List<NorthBank.Web.DTOs.PendingConfirmationDto>
- NorthBank.Web.DTOs.CustomerProfileDto
- NorthBank.Web.DTOs.HistoryPageDto
- NorthBank.Web.DTOs.InsightsDto
- NorthBank.Web.DTOs.SecurityPageDto
- NorthBank.Web.DTOs.SubscriptionsPageDto
- NorthBank.Web.DTOs.TransferPageDto
- _CaseQueue.cshtml
- Accounts.cshtml
- Customer/Index.cshtml

## God Nodes (most connected - your core abstractions)
1. `NorthBank.Web.Models` - 82 edges
2. `NorthBank.Web.DTOs` - 80 edges
3. `NorthBank.Web.Services` - 74 edges
4. `NorthBankDbContext` - 70 edges
5. `AdminController` - 49 edges
6. `CustomerController` - 49 edges
7. `Transaction` - 43 edges
8. `Account` - 39 edges
9. `User` - 39 edges
10. `NorthBank.Web.Data` - 36 edges

## Surprising Connections (you probably didn't know these)
- `Constructor injection` --references--> `AccountController`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Controllers/AccountController.cs
- `Step 5: Role protection` --references--> `AdminController`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Controllers/AdminController.cs
- `Step 5: Role protection` --references--> `CustomerController`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Controllers/CustomerController.cs
- `Step 5: Role protection` --references--> `ManagerController`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Controllers/ManagerController.cs
- `Task 1: real accounts (done 2026-11-30)` --references--> `AccountDto`  [EXTRACTED]
  docs/superpowers/specs/2026-11-24-transfers-design.md → src/NorthBank.Web/DTOs/AccountDto.cs

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Cookie auth flow** — docs_auth_notes_login_flow, docs_auth_notes_claims, docs_auth_notes_cookie_setup, docs_auth_notes_role_protection, docs_auth_notes_logout [EXTRACTED 1.00]

## Communities (113 total, 55 thin omitted)

### Community 0 - "SendResult"
Cohesion: 0.06
Nodes (19): AccountDto, HistoryFilterDto, Direction, PageNumber, Search, HistoryPageDto, TransactionDto, TransferPageDto (+11 more)

### Community 1 - "Fact"
Cohesion: 0.09
Nodes (9): LlmPrompt, RiskFactor, RiskFacts, RiskResult, RiskScorer, CustomerProfileTests, LlmReplyTests, RiskScorerTests (+1 more)

### Community 2 - "Theory"
Cohesion: 0.08
Nodes (11): FraudRulesFormDto, FastTransfers, HoldScore, LargeAmount, Reason, Version, FraudRulesPageDto, RuleChangeDto (+3 more)

### Community 3 - "LlmOptions"
Cohesion: 0.06
Nodes (22): GroqLlmClient, ILlmAssessmentService, LlmAssessmentWorker, LlmModelOption, ModelId, Name, LlmOptions, ApiKey (+14 more)

### Community 4 - "AuthService"
Cohesion: 0.08
Nodes (6): Step 7: DTO, service layer, dependency injection, Step 5: Role protection, AccountController, UserDto, AuthService, IAuthService

### Community 5 - "IActionResult"
Cohesion: 0.08
Nodes (6): AdminController, StaffId, StaffRole, HomeController, ICaseService, IFraudRuleService

### Community 6 - "SecurityTests"
Cohesion: 0.10
Nodes (13): CardDto, CardSettingsFormDto, Contactless, CurrentPassword, DailyLimit, OnlinePayments, LoginDto, Email (+5 more)

### Community 7 - "NorthBank.Web.Migrations"
Cohesion: 0.12
Nodes (9): NorthBank.Web.Migrations, InitialCreate, AddFraudHold, AddCaseAssignment, AddSpendingCategories, AddSubscriptions, AddCards, AddAtms (+1 more)

### Community 8 - "Task"
Cohesion: 0.08
Nodes (5): IAgentService, IConfirmationService, ICustomerAdminService, ISubscriptionService, System.Security.Claims

### Community 12 - "CustomerController"
Cohesion: 0.08
Nodes (10): Customer ATM page: locations and map (2026-12-22, decision 015), Customer debit card: freeze and settings (2026-12-22, decision 014), CustomerController, CustomerId, Today, CustomerProfileFormDto, DisplayName, Phone (+2 more)

### Community 13 - "home.js"
Cohesion: 0.08
Nodes (33): backdrop, byId(), closeMenu(), closeMobileMenu(), currencyFlags, currencyStrip, desktop, duplicate (+25 more)

### Community 14 - "LlmAssessmentServiceTests"
Cohesion: 0.19
Nodes (8): IFraudLlmClient, LlmAssessmentService, LlmOpinion, LlmTryCounter, FakeLlm, Calls, LastFacts, LlmAssessmentServiceTests

### Community 15 - "FraudReviewService.GetReportAsync()"
Cohesion: 0.12
Nodes (9): AccountRowDto, CustomerRowDto, ManagementDto, ReportDto, ReportModelDto, ReportWeekDto, StaffActionDto, CustomerAdminService (+1 more)

### Community 16 - "TransferService.SendAsync()"
Cohesion: 0.15
Nodes (9): TransferDto, Amount, Bank, CategoryId, Destination, Recipient, Reference, TransferService (+1 more)

### Community 17 - "IFraudReviewService"
Cohesion: 0.06
Nodes (17): List<NorthBank.Web.DTOs.AgentRowDto>, List<NorthBank.Web.DTOs.ConfirmationRowDto>, List<NorthBank.Web.DTOs.StreamRowDto>, NorthBank.Web.DTOs.CasesDto, NorthBank.Web.DTOs.FraudRulesPageDto, NorthBank.Web.DTOs.ManagementDto, NorthBank.Web.DTOs.OverviewDto, NorthBank.Web.DTOs.ProfileDto (+9 more)

### Community 18 - "StaffProfileTests"
Cohesion: 0.11
Nodes (16): ChangeEmailDto, CurrentPassword, Email, ChangePasswordDto, ConfirmPassword, CurrentPassword, NewPassword, CustomerProfileDto (+8 more)

### Community 19 - "HttpPost"
Cohesion: 0.14
Nodes (4): Fixed: blank manager page, Step 9: Manager pages, ManagerController, ManagerId

### Community 20 - "AgentService"
Cohesion: 0.14
Nodes (8): AddAgentDto, Password, AgentFormDto, Email, FullName, AgentRowDto, AgentService, AgentServiceTests

### Community 21 - "2026-11-24-transfers-design.md"
Cohesion: 0.14
Nodes (22): Step 8: Sign-up, Done: auth and piece 1 (committed e28b6d2), Next: piece 2 risk score OR cash desk (user chooses), Piece 1: accounts and transfers (done 2026-11-30), Approach B (picked): rules first, AI where needed, Build order, Cash desk: staff only (decided, not built), Core idea: multi-LLM fraud detection (+14 more)

### Community 22 - "Account"
Cohesion: 0.21
Nodes (11): Accounts, Account, AccountId, AccountNumber, AccountType, Balance, CustomerId, DailyWireLimit (+3 more)

### Community 23 - "EntityTypeBuilder"
Cohesion: 0.10
Nodes (15): AccountConfiguration, AtmConfiguration, CardConfiguration, CustomerConfiguration, FraudAssessmentConfiguration, SubscriptionConfiguration, UserPhotoConfiguration, Customers (+7 more)

### Community 24 - "MigrationBuilder"
Cohesion: 0.10
Nodes (5): AddAssessmentFeatures, AddFraudRules, AddFriendsAndFamilyCategory, AddUserPhotos, AddDevicesAndTransferLimits

### Community 26 - "DbFixture"
Cohesion: 0.10
Nodes (8): AdminMenuCountTests, AdminOverviewTests, AdminReportTests, AtmTests, CaseServiceTests, DbFixture, LlmModelsSeedTests, MigrationTests

### Community 27 - "FraudReviewService"
Cohesion: 0.20
Nodes (3): FraudReviewService, AdminCaseTests, AdminStreamTests

### Community 28 - "db"
Cohesion: 0.08
Nodes (24): condition, environment, healthcheck, image, ports, volumes, db, ACCEPT_EULA (+16 more)

### Community 29 - "http"
Cohesion: 0.09
Nodes (22): ASPNETCORE_ENVIRONMENT, ASPNETCORE_URLS, applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, applicationUrl (+14 more)

### Community 33 - "Subscription"
Cohesion: 0.13
Nodes (13): Subscriptions, Subscription, Amount, CreatedAt, CustomerId, LastResult, NextPaymentDate, PaymentKey (+5 more)

### Community 34 - "Transaction"
Cohesion: 0.11
Nodes (18): TransactionConfiguration, Transactions, Transaction, AccountId, Amount, BeneficiaryId, CategoryId, CompletedAt (+10 more)

### Community 35 - "User"
Cohesion: 0.12
Nodes (16): Step 1: User entity, UserConfiguration, Users, User, CreatedAt, DisplayName, Email, FullName (+8 more)

### Community 37 - "auth-notes.md"
Cohesion: 0.20
Nodes (11): BankManagement (old project), Cookie authentication, Step 3: Cookie authentication setup, Database-first decision, JWT (considered, dropped), LoginSessions table, Fixed: missing database crash, Not built: forgot password, email verification, IP limit (+3 more)

### Community 38 - "NorthBank.Web.Tests.csproj"
Cohesion: 0.12
Nodes (12): coverlet.collector (6.0.4), Microsoft.EntityFrameworkCore.Design (10.0.14), Microsoft.NET.Test.Sdk (17.14.1), System.Security.Cryptography.Pkcs (10.0.14), xunit (2.9.3), xunit.runner.visualstudio (3.1.4), Microsoft.NET.Sdk, Microsoft.NET.Sdk.Web (+4 more)

### Community 39 - "workspace.js"
Cohesion: 0.15
Nodes (13): Step 5: Logout, Fixed: cookie stayed after logout, cardFreezeButton, closeNavigation(), dialog, logoutLinks, navigation, scheduleHeaderVisibility() (+5 more)

### Community 40 - "Atm"
Cohesion: 0.15
Nodes (12): Atms, Atm, Area, AtmId, City, ClosedOnWeekend, ClosesAt, IsBranch (+4 more)

### Community 41 - "ConfirmationTests.Customer_answers_once_and_the_money_does_not_move()"
Cohesion: 0.27
Nodes (3): ConfirmationRowDto, PendingConfirmationDto, ConfirmationService

### Community 42 - "InsightsDto"
Cohesion: 0.23
Nodes (6): CategorySpendingDto, InsightsDto, Saved, SavingsRate, MonthSpendingDto, SpendingService

### Community 44 - "NorthBankDbContext"
Cohesion: 0.18
Nodes (6): SpendingCategoryConfiguration, NorthBankDbContext, SpendingCategories, SpendingCategory, CategoryId, Name

### Community 45 - "signin.js"
Cohesion: 0.17
Nodes (11): Step 4: Login flow, Step 2: Password hashing and test users, form, modeButtons, pathContainer, requestedRole, roleButtons, roleSelect (+3 more)

### Community 46 - "STATUS.md (where we stopped)"
Cohesion: 0.28
Nodes (12): 2FA (parked, not in code), STATUS.md (where we stopped), Customer Profile page (2026-12-22, decision 012), Fraud rules page: three editable limits (2026-12-21, decision 009), Customer History page (2026-12-21), How we work with the user, Open: LLM hosting, 2FA parked, Customer Security page: logins and own limits (2026-12-22, decision 013) (+4 more)

### Community 47 - "CustomerController.SetLimits()"
Cohesion: 0.21
Nodes (6): TransferLimitsFormDto, CurrentPassword, DailyLimit, PerTransferLimit, ISecurityService, SecurityService

### Community 48 - "AuditLog"
Cohesion: 0.17
Nodes (11): AuditLogConfiguration, AuditLogs, AuditLog, Action, AuditId, CreatedAt, Details, EntityId (+3 more)

### Community 49 - "FraudAssessment"
Cohesion: 0.15
Nodes (13): FraudAssessments, FraudAssessment, AssessedAt, AssessmentId, Confidence, Factors, Features, ModelId (+5 more)

### Community 50 - "CaseService"
Cohesion: 0.29
Nodes (4): CasesDto, ClosedCaseDto, OpenCaseDto, CaseService

### Community 52 - "FraudAlert"
Cohesion: 0.18
Nodes (11): FraudAlertConfiguration, FraudAlerts, FraudAlert, AlertId, AssignedTo, CombinedRiskScore, FlaggedAt, Indicators (+3 more)

### Community 53 - "Card"
Cohesion: 0.17
Nodes (11): Cards, Card, AccountId, CardId, ContactlessEnabled, DailySpendingLimit, ExpiresOn, IssuedAt (+3 more)

### Community 54 - "FraudReviewService.GetCaseAsync()"
Cohesion: 0.29
Nodes (4): ModelOpinionDto, CaseLoginDto, CaseQueueDto, TransferCaseDto

### Community 55 - "BodyRoleTagHelper.cs"
Cohesion: 0.18
Nodes (3): NorthBank.Web.TagHelpers, BodyRoleTagHelper, ViewContext

### Community 56 - "Beneficiary"
Cohesion: 0.20
Nodes (9): BeneficiaryConfiguration, Beneficiaries, Beneficiary, AccountOrIban, BankName, BeneficiaryId, CreatedAt, CustomerId (+1 more)

### Community 57 - "FraudModel"
Cohesion: 0.20
Nodes (9): FraudModelConfiguration, FraudModels, FraudModel, IsActive, ModelId, ModelKind, Name, Provider (+1 more)

### Community 58 - "LoginSession"
Cohesion: 0.20
Nodes (10): LoginSessionConfiguration, LoginSessions, LoginSession, DeviceName, EndedAt, IsSuccessful, LastSeenAt, SessionId (+2 more)

### Community 59 - "FraudRule"
Cohesion: 0.22
Nodes (8): FraudRuleConfiguration, FraudRules, FraudRule, FastTransfers, HoldScore, LargeAmount, RuleId, Version

### Community 61 - "FakeReview"
Cohesion: 0.53
Nodes (3): AdminHeldTests, FakeReview, Calls

### Community 62 - "CustomerConfirmation"
Cohesion: 0.25
Nodes (7): CustomerConfirmationConfiguration, CustomerConfirmations, CustomerConfirmation, ConfirmationId, RespondedAt, Response, TransactionId

### Community 63 - "AssessmentFactor"
Cohesion: 0.29
Nodes (7): AssessmentFactorConfiguration, AssessmentFactors, AssessmentFactor, AssessmentId, FactorId, FactorName, Weight

### Community 64 - "SubscriptionPlan"
Cohesion: 0.29
Nodes (7): SubscriptionPlanConfiguration, SubscriptionPlans, SubscriptionPlan, AccountId, Amount, Name, PlanId

### Community 65 - "TransferLimit"
Cohesion: 0.29
Nodes (7): TransferLimitConfiguration, TransferLimits, TransferLimit, CustomerId, DailyLimit, PerTransferLimit, UpdatedAt

### Community 67 - "SecurityService.GetAsync()"
Cohesion: 0.46
Nodes (3): ActiveSessionDto, RecentLoginDto, SecurityPageDto

### Community 68 - "SubscriptionService.GetAsync()"
Cohesion: 0.46
Nodes (3): PlanDto, SubscriptionRowDto, SubscriptionsPageDto

### Community 76 - "ErrorViewModel"
Cohesion: 0.50
Nodes (3): ErrorViewModel, RequestId, ShowRequestId

## Knowledge Gaps
- **247 isolated node(s):** `StaffId`, `StaffRole`, `CustomerId`, `Today`, `ManagerId` (+242 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 461 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **55 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `NorthBankDbContext` connect `NorthBankDbContext` to `Theory`, `AuthService`, `NorthBank.Web.Models`, `LlmAssessmentServiceTests`, `FraudReviewService.GetReportAsync()`, `TransferService.SendAsync()`, `AgentService`, `2026-11-24-transfers-design.md`, `Account`, `EntityTypeBuilder`, `FraudReviewService`, `DbFixture.NewContext()`, `DbFixture.SeedCustomerAsync()`, `Subscription`, `Transaction`, `User`, `CardService`, `auth-notes.md`, `Atm`, `ConfirmationTests.Customer_answers_once_and_the_money_does_not_move()`, `InsightsDto`, `CustomerController.SetLimits()`, `AuditLog`, `FraudAssessment`, `CaseService`, `FraudAlert`, `Card`, `Beneficiary`, `FraudModel`, `LoginSession`, `FraudRule`, `CustomerConfirmation`, `AssessmentFactor`, `SubscriptionPlan`, `TransferLimit`, `AtmService.GetAsync()`?**
  _High betweenness centrality (0.070) - this node is a cross-community bridge._
- **What connects `StaffId`, `StaffRole`, `CustomerId` to the rest of the system?**
  _247 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `SendResult` be split into smaller, more focused modules?**
  _Cohesion score 0.061057692307692306 - nodes in this community are weakly interconnected._
- **Why does `NorthBank.Web.Services` connect `NorthBank.Web.DTOs` to `SendResult`, `Fact`, `LlmOptions`, `NorthBank.Web.Controllers`, `NorthBank.Web.Tests`, `NorthBank.Web.Data`?**
  _High betweenness centrality (0.043) - this node is a cross-community bridge._
- **Should `Fact` be split into smaller, more focused modules?**
  _Cohesion score 0.08806963645673323 - nodes in this community are weakly interconnected._
- **Why does `NorthBank.Web.Models` connect `NorthBank.Web.Models` to `SendResult`, `Fact`, `Theory`, `User`, `NorthBank.Web.DTOs`, `NorthBank.Web.Controllers`, `ErrorViewModel`, `NorthBankDbContext`, `NorthBank.Web.Tests`, `AuditLog`, `NorthBank.Web.Data`, `EntityTypeBuilder`, `Beneficiary`, `FraudModel`, `FraudRule`, `CustomerConfirmation`?**
  _High betweenness centrality (0.035) - this node is a cross-community bridge._
- **Should `Theory` be split into smaller, more focused modules?**
  _Cohesion score 0.0750151240169389 - nodes in this community are weakly interconnected._