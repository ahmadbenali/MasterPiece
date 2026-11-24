# Graph Report - NorthBank  (2026-11-24)

## Corpus Check
- 255 files · ~160,111 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 24 file(s) not represented in the graph (top: .css 8, .mmd 6, .ttf 4)

## Summary
- 357 nodes · 502 edges · 69 communities (11 shown, 58 thin omitted)
- Extraction: 96% EXTRACTED · 4% INFERRED · 0% AMBIGUOUS · INFERRED: 20 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- IActionResult
- NorthBank.Web.Models
- AccountController
- User
- home.js
- auth-notes.md
- workspace.js
- http
- 2026-11-24-transfers-design.md
- signin.js
- NorthBank.Web.Controllers
- NorthBank.Web.csproj
- admin-shell.js
- manager.js

## God Nodes (most connected - your core abstractions)
1. `AdminController` - 23 edges
2. `User` - 21 edges
3. `NorthBankDbContext` - 18 edges
4. `CustomerController` - 16 edges
5. `AccountController` - 14 edges
6. `LoginSession` - 11 edges
7. `LoginDto` - 9 edges
8. `NorthBank.Web.Models` - 9 edges
9. `AuthService` - 9 edges
10. `RegisterDto` - 8 edges

## Surprising Connections (you probably didn't know these)
- `Constructor injection` --references--> `AccountController`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Controllers/AccountController.cs
- `Step 5: Role protection` --references--> `AdminController`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Controllers/AdminController.cs
- `Step 5: Role protection` --references--> `CustomerController`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Controllers/CustomerController.cs
- `Database-first decision` --references--> `NorthBankDbContext`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Data/NorthBankDbContext.cs
- `DI scope` --references--> `NorthBankDbContext`  [EXTRACTED]
  docs/auth-notes.md → src/NorthBank.Web/Data/NorthBankDbContext.cs

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Cookie auth flow** — docs_auth_notes_login_flow, docs_auth_notes_claims, docs_auth_notes_cookie_setup, docs_auth_notes_role_protection, docs_auth_notes_logout [EXTRACTED 1.00]

## Communities (69 total, 58 thin omitted)

### Community 0 - "IActionResult"
Cohesion: 0.09
Nodes (3): AdminController, CustomerController, HomeController

### Community 1 - "NorthBank.Web.Models"
Cohesion: 0.06
Nodes (10): NorthBank.Web.DTOs, NorthBank.Web.Data, NorthBank.Web.TagHelpers, NorthBank.Web.Services, NorthBank.Web.Models, ErrorViewModel, RequestId, ShowRequestId (+2 more)

### Community 2 - "AccountController"
Cohesion: 0.10
Nodes (18): Step 4: Login flow, Step 2: Password hashing and test users, Step 7: DTO, service layer, dependency injection, Step 8: Sign-up, 2FA (parked, not in code), AccountController, LoginDto, Email (+10 more)

### Community 3 - "User"
Cohesion: 0.07
Nodes (28): LoginSessions table, Step 1: User entity, Step 6: Wrong-password limit, NorthBankDbContext, Customers, LoginSessions, Users, Customer (+20 more)

### Community 4 - "home.js"
Cohesion: 0.08
Nodes (33): backdrop, byId(), closeMenu(), closeMobileMenu(), currencyFlags, currencyStrip, desktop, duplicate (+25 more)

### Community 5 - "auth-notes.md"
Cohesion: 0.15
Nodes (12): BankManagement (old project), Cookie authentication, Step 3: Cookie authentication setup, Database-first decision, JWT (considered, dropped), Fixed: blank manager page, Step 9: Manager pages, Fixed: missing database crash (+4 more)

### Community 6 - "workspace.js"
Cohesion: 0.14
Nodes (13): Step 5: Logout, Fixed: cookie stayed after logout, cardFreezeButton, closeNavigation(), dialog, logoutLinks, navigation, scheduleHeaderVisibility() (+5 more)

### Community 7 - "http"
Cohesion: 0.13
Nodes (15): ASPNETCORE_ENVIRONMENT, applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, applicationUrl, commandName (+7 more)

### Community 8 - "2026-11-24-transfers-design.md"
Cohesion: 0.26
Nodes (8): Piece 1: accounts and transfers (approved), Approach B (picked): rules first, AI where needed, Build order, Core idea: multi-LLM fraud detection, Open: Ollama or cloud for the LLMs, Three risk levels, Small-amount fraud, Transfer rules that must hold

### Community 9 - "signin.js"
Cohesion: 0.22
Nodes (9): form, modeButtons, pathContainer, requestedRole, roleButtons, roleSelect, setMode(), title (+1 more)

### Community 11 - "NorthBank.Web.csproj"
Cohesion: 0.25
Nodes (5): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), Microsoft.EntityFrameworkCore.SqlServer (10.0.14), System.Security.Cryptography.Pkcs (10.0.14), Microsoft.NET.Sdk.Web

## Knowledge Gaps
- **33 isolated node(s):** `Email`, `Password`, `Remember`, `ReturnUrl`, `Name` (+28 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 173 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **58 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Step 9: Manager pages` connect `auth-notes.md` to `IActionResult`, `NorthBank.Web.Models`, `admin-shell.js`?**
  _High betweenness centrality (0.056) - this node is a cross-community bridge._
- **What connects `Email`, `Password`, `Remember` to the rest of the system?**
  _33 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `IActionResult` be split into smaller, more focused modules?**
  _Cohesion score 0.08902439024390243 - nodes in this community are weakly interconnected._
- **Why does `User` connect `User` to `NorthBank.Web.Models`, `AccountController`, `auth-notes.md`?**
  _High betweenness centrality (0.051) - this node is a cross-community bridge._
- **Should `NorthBank.Web.Models` be split into smaller, more focused modules?**
  _Cohesion score 0.059379217273954114 - nodes in this community are weakly interconnected._
- **Why does `NorthBankDbContext` connect `User` to `2026-11-24-transfers-design.md`, `NorthBank.Web.Models`, `AccountController`, `auth-notes.md`?**
  _High betweenness centrality (0.044) - this node is a cross-community bridge._
- **Should `AccountController` be split into smaller, more focused modules?**
  _Cohesion score 0.1021021021021021 - nodes in this community are weakly interconnected._