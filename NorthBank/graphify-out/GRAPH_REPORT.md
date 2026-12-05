# Graph Report - NorthBank  (2026-12-02)

## Corpus Check
- 272 files · ~165,382 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 24 file(s) not represented in the graph (top: .css 8, .mmd 6, .ttf 4)

## Summary
- 446 nodes · 713 edges · 73 communities (16 shown, 57 thin omitted)
- Extraction: 96% EXTRACTED · 4% INFERRED · 0% AMBIGUOUS · INFERRED: 31 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- IActionResult
- Task
- auth-notes.md
- NorthBank.Web.DTOs
- home.js
- Account
- NorthBank.Web.Models
- workspace.js
- http
- Transaction
- User
- NorthBankDbContext
- signin.js
- LoginSession
- NorthBank.Web.csproj
- Beneficiary
- admin-shell.js
- manager.js
- NorthBank.Web.DTOs.TransferPageDto
- Accounts.cshtml
- Customer/Index.cshtml

## God Nodes (most connected - your core abstractions)
1. `NorthBankDbContext` - 25 edges
2. `AdminController` - 23 edges
3. `Transaction` - 21 edges
4. `User` - 21 edges
5. `CustomerController` - 20 edges
6. `Account` - 16 edges
7. `AccountController` - 14 edges
8. `NorthBank.Web.DTOs` - 13 edges
9. `TransferDto` - 13 edges
10. `NorthBank.Web.Models` - 13 edges

## Surprising Connections (you probably didn't know these)
- `Task 1: real accounts (done 2026-11-30)` --references--> `AccountDto`  [EXTRACTED]
  docs/superpowers/specs/2026-11-24-transfers-design.md → src/NorthBank.Web/DTOs/AccountDto.cs
- `Database-first decision` --references--> `NorthBankDbContext`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Data/NorthBankDbContext.cs
- `DI scope` --references--> `NorthBankDbContext`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Data/NorthBankDbContext.cs
- `Step 6: Wrong-password limit` --references--> `NorthBankDbContext`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Data/NorthBankDbContext.cs
- `Piece 1: accounts and transfers (done 2026-11-30)` --references--> `NorthBankDbContext`  [EXTRACTED]
  docs/superpowers/specs/2026-11-24-transfers-design.md → src/NorthBank.Web/Data/NorthBankDbContext.cs

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Cookie auth flow** — docs_auth_notes_login_flow, docs_auth_notes_claims, docs_auth_notes_cookie_setup, docs_auth_notes_role_protection, docs_auth_notes_logout [EXTRACTED 1.00]

## Communities (73 total, 57 thin omitted)

### Community 0 - "IActionResult"
Cohesion: 0.07
Nodes (8): Fixed: blank manager page, Step 9: Manager pages, Step 5: Role protection, AdminController, CustomerController, CustomerId, HomeController, ManagerController

### Community 1 - "Task"
Cohesion: 0.09
Nodes (28): STATUS.md (where we stopped), Done: auth and piece 1 (committed e28b6d2), How we work with the user, Next: piece 2 risk score OR cash desk (user chooses), Piece 1: accounts and transfers (done 2026-11-30), Approach B (picked): rules first, AI where needed, Build order, Cash desk: staff only (decided, not built) (+20 more)

### Community 2 - "auth-notes.md"
Cohesion: 0.08
Nodes (24): BankManagement (old project), Cookie authentication, Step 3: Cookie authentication setup, Database-first decision, JWT (considered, dropped), Step 4: Login flow, LoginSessions table, Fixed: missing database crash (+16 more)

### Community 3 - "NorthBank.Web.DTOs"
Cohesion: 0.08
Nodes (6): NorthBank.Web.DTOs, NorthBank.Web.Controllers, NorthBank.Web.TagHelpers, NorthBank.Web.Services, BodyRoleTagHelper, ViewContext

### Community 4 - "home.js"
Cohesion: 0.08
Nodes (33): backdrop, byId(), closeMenu(), closeMobileMenu(), currencyFlags, currencyStrip, desktop, duplicate (+25 more)

### Community 5 - "Account"
Cohesion: 0.11
Nodes (22): Step 8: Sign-up, Fixed: only one account could exist, One account per customer (user decision), Task 1: real accounts (done 2026-11-30), Customers, RegisterDto, AccountType, Email (+14 more)

### Community 6 - "NorthBank.Web.Models"
Cohesion: 0.13
Nodes (5): NorthBank.Web.Data, NorthBank.Web.Models, ErrorViewModel, RequestId, ShowRequestId

### Community 7 - "workspace.js"
Cohesion: 0.14
Nodes (13): Step 5: Logout, Fixed: cookie stayed after logout, cardFreezeButton, closeNavigation(), dialog, logoutLinks, navigation, scheduleHeaderVisibility() (+5 more)

### Community 8 - "http"
Cohesion: 0.13
Nodes (15): ASPNETCORE_ENVIRONMENT, applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, applicationUrl, commandName (+7 more)

### Community 9 - "Transaction"
Cohesion: 0.13
Nodes (15): Transaction, AccountId, Amount, BeneficiaryId, CompletedAt, CounterAccountId, CounterpartyName, CreatedAt (+7 more)

### Community 10 - "User"
Cohesion: 0.15
Nodes (13): User, CreatedAt, DisplayName, Email, FullName, LastLoginAt, PasswordHash, PhoneNumber (+5 more)

### Community 11 - "NorthBankDbContext"
Cohesion: 0.18
Nodes (5): Step 1: User entity, NorthBankDbContext, Accounts, Transactions, Users

### Community 12 - "signin.js"
Cohesion: 0.22
Nodes (9): form, modeButtons, pathContainer, requestedRole, roleButtons, roleSelect, setMode(), title (+1 more)

### Community 13 - "LoginSession"
Cohesion: 0.25
Nodes (6): LoginSessions, LoginSession, IsSuccessful, SessionId, StartedAt, UserId

### Community 14 - "NorthBank.Web.csproj"
Cohesion: 0.25
Nodes (5): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), Microsoft.EntityFrameworkCore.SqlServer (10.0.14), System.Security.Cryptography.Pkcs (10.0.14), Microsoft.NET.Sdk.Web

### Community 15 - "Beneficiary"
Cohesion: 0.25
Nodes (8): Beneficiaries, Beneficiary, AccountOrIban, BankName, BeneficiaryId, CreatedAt, CustomerId, FullName

## Knowledge Gaps
- **71 isolated node(s):** `CustomerId`, `Email`, `Password`, `Remember`, `ReturnUrl` (+66 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 214 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **57 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `NorthBankDbContext` connect `NorthBankDbContext` to `Task`, `auth-notes.md`, `Account`, `NorthBank.Web.Models`, `Transaction`, `User`, `LoginSession`, `Beneficiary`?**
  _High betweenness centrality (0.081) - this node is a cross-community bridge._
- **What connects `CustomerId`, `Email`, `Password` to the rest of the system?**
  _71 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `IActionResult` be split into smaller, more focused modules?**
  _Cohesion score 0.07137254901960784 - nodes in this community are weakly interconnected._
- **Why does `Transaction` connect `Transaction` to `Task`, `Account`, `NorthBank.Web.Models`, `NorthBankDbContext`, `LoginSession`?**
  _High betweenness centrality (0.048) - this node is a cross-community bridge._
- **Should `Task` be split into smaller, more focused modules?**
  _Cohesion score 0.09306122448979592 - nodes in this community are weakly interconnected._
- **Why does `Step 9: Manager pages` connect `IActionResult` to `admin-shell.js`, `auth-notes.md`, `NorthBank.Web.DTOs`?**
  _High betweenness centrality (0.047) - this node is a cross-community bridge._
- **Should `auth-notes.md` be split into smaller, more focused modules?**
  _Cohesion score 0.08233117483811286 - nodes in this community are weakly interconnected._