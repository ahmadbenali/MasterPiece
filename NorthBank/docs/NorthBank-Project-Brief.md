# NorthBank: project brief and high-level design

For developers joining the project. Status on 30 November 2026.

## 1. What we are building

NorthBank is an online banking web app. Customers manage their account and send money. Fraud agents and managers watch transfers for fraud.

**The core idea is multi-LLM fraud detection.** Every transfer gets a risk score from rules, and suspicious transfers also get an opinion from three LLMs (Llama, gpt-oss, Qwen on Groq; see decision 006). An agent compares the scores and the reasons, sees where the models disagree, and **a person always makes the final decision.** The customer can confirm a flagged transfer ("Was this you?").

It is the Orange Coding Academy master piece project, built by a junior developer to learn, so the code must stay simple and readable.

### Goals

- Money is never created, lost, sent twice or taken below zero.
- Risky transfers are stopped before the money leaves; normal customers do not wait.
- Agents can see why each model scored a transfer and record a decision with a reason.
- The bank keeps working when the AI is down: risky transfers simply stay on hold.

### Not in scope

- A real connection to other banks: external transfers are simulated.
- A mobile app or a public API (this is why there is no JWT).
- Training our own fraud model: there is no fraud data yet, so the score comes from rules.

## 2. Users and roles

The role is stored in the database and in the login cookie. The server checks it on every page; the browser is never trusted.

| Role | What they do | Pages |
|---|---|---|
| Customer | Sign up, see their one account, send money, answer "Was this you?" | `/customer/…` |
| Admin (fraud agent) | Watch the live stream and flagged transfers, compare AI assessments, decide on cases, cash desk | `/admin/…` (not Fraud rules) |
| Manager | Everything an agent does, plus fraud rules and agent management | `/admin/…`, `/admin/rules`, `/manager` |

After login every role lands on its own home page. A user who opens a page for another role is sent back to their home page. So is a logged-in user who opens the public home page (the logo) or the login page.

## 3. Features and status

| Feature | Status | Notes |
|---|---|---|
| Login, roles, logout | Built | Cookie authentication; 5 wrong passwords lock the account for 15 minutes |
| Sign-up | Built | Creates the user, the customer and one account (Checking or Savings, chosen on the form) |
| Customer account and balances | Built | Accounts and overview pages show real data |
| Transfers and history | Built | Piece 1 done: transfer page with review popup, history, overview recent activity |
| Cash desk (deposit and withdraw) | Built | Staff only, with a reason in `AuditLog` (23 December 2026) |
| Multi-LLM fraud detection | Planned | Core idea; pieces 2 to 4 |
| Live fraud monitoring, cases, decision desk | Built | A case is the alert of a held transfer, with staff notes, files and a reason for each decision |
| Customer fraud confirmation | Built | Piece 5: the customer answers once, staff still decide |
| Two-factor login (email code) | Parked | Designed and tested in a copy; build only when asked |
| Spending insights, subscriptions | Done | Real data (decisions 010 and 011) |
| Security center | Done | Logins and own limits (decision 013) |
| Debit card | Done | Freeze and settings are saved (decision 014); no card payments yet |
| Customer notifications | Done | A bell on every customer page and a list (decision 016) |
| Request money | Done | Another customer accepts with the PIN or declines (decision 025) |
| Savings pots | Done | Money put aside for a goal; it cannot be spent until it is moved back (decision 026) |
| Help assistant (RAG) | Done | Answers questions from articles for each role; cannot change anything (decision 021) |
| Contact form and staff inbox | Done | Visitors write on the homepage, staff answer by email (decision 024) |
| ATM finder | Done | Demo locations from the database, real map (decision 015) |

## 4. High-level architecture

One ASP.NET Core MVC application with server-rendered Razor pages and one SQL Server database.

```
Browser  →  Controller  →  Service (interface)  →  NorthBankDbContext  →  SQL Server
Razor       thin: form       business rules          EF Core, one           NorthBank.sql
pages       in, view out                             class per table
```

| Layer / folder | Rule |
|---|---|
| `Controllers/` | Read the form, call a service, return a view. No database or business logic. Every controller has `[Authorize(Roles = …)]`. |
| `Services/` | All business logic, behind an interface (`IAuthService`, `ITransferService`), registered in `Program.cs`. |
| `DTOs/` | What forms send in and what pages get out. Forms never bind to entities, so a user cannot set a role or a balance. |
| `Models/` | One class per SQL table, matching the columns. Factories such as `Account.Open` create new rows the same way everywhere. |
| `Data/` | `NorthBankDbContext`. No repository pattern: EF Core already is one. |
| `TagHelpers/` | `BodyRoleTagHelper` writes the role on `<body>` so scripts show the right menu links. |
| `database/NorthBank.sql` | Checklist of the full target schema, not run. Code first with EF migrations since 2026-12-05 (decision 005). |

### Technology

- ASP.NET Core 10 MVC, Razor views, EF Core 10, SQL Server.
- ASP.NET cookie authentication (HttpOnly, HTTPS only, 30 minutes sliding). JWT was considered and dropped.
- Built-in `PasswordHasher` for passwords; dependency injection with primary constructors.
- LLMs: Groq cloud API, three model families (decision 006). Ollama on the developer PC stays as a config switch.

## 5. Data model (main tables)

| Area | Tables and key rules |
|---|---|
| Users and roles | `Users` (role: Customer, Admin, Manager; status), `Customers`, `Staff` |
| Money | `Accounts`: one per customer, Checking OR Savings, enforced by a unique index. `Transactions`: every balance change has a row. `SavingsPots`: money put aside, not part of the balance. `Beneficiaries`: who a customer pays. |
| Security | `LoginSessions` (every login try, used for the lock and for ending a login), `TransferLimits`, `VerificationCodes` (2FA, parked) |
| Fraud detection | `FraudModels`, `FraudRules`, `FraudAssessments` (one row per model per transfer), `AssessmentFactors`, `AiSummaries`, `FraudAlerts`, `CaseNotes`, `CaseFiles`, `CustomerConfirmations` |
| Contact | `ContactMessages`: what visitors wrote on the homepage, and who handled it |
| Reports and audit | `ModelPerformance`, `Reports`, `AuditLog` |

Money is `DECIMAL(18,2)` in SQL and `decimal` in C#, never `double`. Account numbers look like `NB0000000101` (NB, customer id, 01 Checking or 02 Savings).

## 6. Key flows

### Login

1. The customer posts email and password (anti-forgery token checked).
2. `AuthService` saves the try as failed, counts failed tries in 15 minutes, then checks status and password hash.
3. A new customer (Pending) or a rejected one is refused here with a message (decision 020).
4. On success the controller writes the role and user id into the encrypted cookie and sends the user to their home page.

### Transfer (built in `TransferService.SendAsync`)

Before `SendAsync`, the Transfer action checks the customer's 4-digit PIN (`PinService`, decision 019). Subscription payments have no PIN.

All steps run in one database transaction; any refusal undoes everything.

1. Check the form again: amount 0.01 or more with two decimals, account number or IBAN 6–34 characters, recipient and bank.
2. Find the sender's only account from the cookie, and the receiver if the number is a NorthBank account.
3. Change both balances with one SQL `UPDATE` each (owner, Active, enough money), always locking the lower account id first so two people paying each other cannot deadlock.
4. Check the daily limit ($2,500) while the account row is locked.
5. Save the beneficiary, the Debit row and, for a NorthBank receiver, the Credit row. A unique reference stops double clicks.

### Fraud check (pieces 2 to 5, agreed design)

```
Transfer  →  Rules score  →  LLMs                →  Agent              →  Customer
confirmed    instant, 0–1    only medium and high    compares, decides     Was this you?
```


| Rule                     | Points | Matches when                                                                                              |
| ------------------------ | ------ | --------------------------------------------------------------------------------------------------------- |
| **LargeAmount**          | +0.40  | The amount is $1,000 or more, to anyone, known or new.                                                    |
| **UnusualAmount**        | +0.30  | The amount is under $1,000 but over 3 times the customer's average, after at least 3 completed transfers. |
| **NewRecipient**         | +0.25  | The customer has never sent to this account, or an earlier transfer to it was rejected.                   |
| **PopularNewRecipient**  | +0.25  | The recipient is new, and at least 3 other customers also added that account in the last 24 hours.        |
| **ManyTransfersFast**    | +0.20  | This is at least the 3rd transfer in 10 minutes. Rejected ones count too.                                 |
| **HighDailyTotal**       | +0.15  | Today's total, including this transfer, reaches 80% of the daily limit ($2,000 of $2,500).                |
| **RecentWrongPasswords** | +0.15  | At least 3 failed logins in the last 24 hours.                                                            |

| Risk level | Score | What happens |
|---|---|---|
| Low | under 0.40 | Completed. |
| Medium | 0.40–0.69 | Completed; the LLMs review it afterwards and can raise an alert. |
| High | 0.70 or more | On hold. The money leaves the balance and returns if the agent rejects the transfer. |

The score adds points for behaviour, not only the amount: large amount, unusual amount, new recipient, many transfers in 10 minutes, a high daily total, recent wrong passwords, and many customers paying the same new recipient. The points are fixed in code. A manager can change three limits on `/admin/rules`: the hold score (0.70), the large amount ($1,000) and the number of fast transfers (3). The tables above show the starting limits.

## 7. Security rules

- The server decides the role. Never trust a role, user id, account owner or price sent by the browser.
- Every controller has `[Authorize(Roles = …)]`; `[AllowAnonymous]` only on single actions.
- Every POST form has `[ValidateAntiForgeryToken]`.
- Customers can only see and change their own account.
- Money changes happen in one database transaction, always with a `Transactions` row.
- Only staff can deposit or withdraw cash.
- Store password and code hashes only. Never commit secrets.
- Text from customers (for example a recipient name) must be treated as data when it is sent to an LLM, never as instructions.

## 8. Roadmap

| Piece | Build | Done when |
|---|---|---|
| 1 | Accounts and transfers | Done (30 November 2026) |
| — | Cash desk | Done (23 December 2026) |
| 2 | Risk score and hold | Every transfer has a score and a level; high transfers are on hold with an alert |
| 3 | Three LLMs | Each model writes a score, a level and its reasons for medium and high transfers |
| 4 | Agent pages with real data | Flagged ledger, AI assessment and decision desk work end to end |
| 5 | Was this you? | The customer answers and the case uses the answer |

## 9. Open decisions and known limits

- **Where the LLMs run:** decided 2026-12-05: Groq, three families. See `decisions/006-llm-hosting.md`.
- **Missing signals:** location and VPN/Tor are not recorded at login, and the device name is only a hint, so the score cannot use them.
- **Account lock:** someone who knows an email can lock that account with wrong passwords. One password tried on many accounts is not blocked.
- **Email is not verified** at sign-up; 2FA is parked.
- **Unknown NorthBank number:** the transfer error says the number does not exist, so account numbers can be checked one by one.
- Some pages still show sample data (staff pages only).

## 10. Getting started

| Step | How |
|---|---|
| Database | Run `database/NorthBank.sql` in SSMS on localhost |
| Build | `dotnet build NorthBank/src/NorthBank.Web` |
| Run | `dotnet run --project NorthBank/src/NorthBank.Web --launch-profile https` |
| Test users (Development only) | `customer@` / `admin@` / `manager@northbank.test`, password `Test@12345`, created on first start |
| Notes | `NorthBank/docs`: `Architecture.md`, `decisions/`, `auth-notes.md`, `superpowers/specs` and `plans` |
