# NorthBank: the idea and what the website does

## 1. The idea

NorthBank is an online banking website with **multi-LLM fraud detection**. It is my master piece project at Orange Coding Academy.

Customers send money as they would at any bank. Every transfer gets a risk score from bank rules before any money moves. A risky transfer is held, and three different AI models (LLMs) each give their own opinion about it. A fraud agent compares the rule score with the three opinions, then approves or rejects the transfer. The AI only advises: a person always makes the final decision.

**Why three AI models?** One model can be wrong or overconfident. When three independent models disagree, that disagreement is itself a warning sign for the agent.

**Stack:** ASP.NET Core 10 MVC, Razor views, Entity Framework Core (code first, with migrations), SQL Server, cookie authentication, xUnit tests, and Groq for the AI models.

## 2. Who uses the website

| Role | What they do |
|---|---|
| **Customer** | Sends money, follows their activity and spending, manages subscriptions and their profile, and answers "Was this you?" when a transfer is held |
| **Admin (fraud agent)** | Watches transfers, investigates held ones, compares the AI opinions, approves or rejects, and can suspend customers or accounts |
| **Manager** | Does everything an agent does, and also changes the fraud limits and manages the agents |

The server decides each user's role from the login cookie. It never trusts a role, user id or price sent by the browser.

## 3. How a transfer works, step by step

```
Customer sends  →  Rules give a score  →  Low / Medium: sent at once
                                       →  High: held  →  3 AI opinions  →  Agent decides  →  Paid or refunded
```

1. **The customer fills the form:** recipient name, bank, account or IBAN, amount, and what the payment is for (shopping, transport, friends & family...). A review popup shows everything before they confirm.
2. **The server checks everything again:** the amount, the account, the daily limit ($2,500) and a one-time reference that stops a double click from sending twice.
3. **The rules score the transfer from 0 to 1**, before any money moves:

| Rule | Points | When |
|---|---|---|
| LargeAmount | +0.40 | $1,000 or more (the manager can change this limit) |
| UnusualAmount | +0.30 | Over 3 times the customer's average |
| NewRecipient | +0.25 | First payment to this account |
| PopularNewRecipient | +0.25 | 3 or more other customers added the same new account in 24 hours |
| ManyTransfersFast | +0.20 | 3 or more transfers in 10 minutes (the manager can change this number) |
| HighDailyTotal | +0.15 | Today's total reaches 80% of the daily limit |
| RecentWrongPasswords | +0.15 | 3 or more failed logins in 24 hours |

4. **The result:**
   - **Low (under 0.40):** sent.
   - **Medium (0.40 to 0.69):** sent, and the AI models review it afterwards.
   - **High (0.70 or more, the manager can change it):** held. The money leaves the sender, but the receiver gets nothing yet.
5. **The AI committee:** a background worker sends only the raw numbers (never names or account numbers) to three models on Groq. Each model answers with a score, a level and its reasons. A failed or late answer counts as "no opinion", never as "safe".
6. **The customer is asked "Was this you?"** They answer "Yes, this was me" or "No, this wasn't me". The answer helps the agent but never moves money.
7. **The agent decides:**
   - **Approve:** the receiver is paid.
   - **Reject:** the sender gets a refund, which appears as its own line in their history.

All money changes happen inside one database transaction, and every balance change has a row in the `Transactions` table.

## 4. The customer website

| Page | What it does |
|---|---|
| **Sign up / Log in** | A new customer chooses a Checking or Savings account (one account per customer). Five wrong passwords lock the login for 15 minutes |
| **Overview** | Real balance and the latest activity |
| **Transfer** | Send money with a review popup. A known recipient gets last time's category already selected |
| **History** | Every transaction, 25 on a page, with search, a money in/out filter, and a category the customer can set or change |
| **Spending insights** | Money in, money out, money saved and the savings rate for this month, a chart of the last 6 months, and spending by category |
| **Subscriptions** | Subscribe to a service, choose the first payment date, pause, turn on again or cancel. A background worker pays what is due through the normal transfer path, so subscription payments are scored too |
| **Fraud confirmation** | Answer "Was this you?" for a held transfer |
| **Profile** | Change display name, phone, photo and password |
| **Security center** | See and end logins on other devices, set own transfer limits |
| **Debit card** | On the overview: freeze, unfreeze and settings. There are no card payments yet |
| **Notifications** | A bell on every page shows how many messages are new: a transfer on hold, approved or refunded, money received, a failed subscription payment, cash in or out |
| **ATM locator** | Find a demo location, see if it is open now, on a real map |

## 5. The staff website (admin and manager)

| Page | What it does |
|---|---|
| **Overview** | Transfers per day, status shares, High and Medium counts, decisions made today, and the riskiest held transfer |
| **Live stream** | The newest money movements |
| **Flagged transactions** | Every Medium and High transfer, with a CSV download |
| **Held transfers** | Transfers waiting for a person, with the rule score and each AI model's opinion. Decide opens the Decision desk |
| **Cash desk** | Record cash a customer brings in or takes out, with a reason. A double click is recorded once, and the latest 20 entries are listed |
| **Investigation, AI assessment, Decision desk** | First a list of cases, then the chosen transfer in three steps: the raw numbers, the rule reasons, the three AI opinions side by side with a short AI-written summary, the customer's answer, and Approve or Reject with a required reason. Staff add notes and files on Investigation; nobody can change or delete them. "Previous" and "Next" move through the held queue |
| **Case management** | Every held transfer is a case. An agent takes a case so others see who is working on it, or releases it. It closes by itself after the decision |
| **Customer confirmations** | Every "Was this you?" answer |
| **Reports** | Fraud found, false alarms, the last 4 weeks, how often the rules and each AI model agreed with staff, and the latest staff actions |
| **Customers & accounts** | Suspend or reactivate a customer (they cannot log in) or an account (it cannot send or receive) |
| **Staff credentials** | The logged-in staff member's badge and latest login tries |
| **Agent settings** | Change your own name, phone, email and password. Email and password changes ask for the current password first |
| **Fraud rules** (manager only) | Change three limits: the hold score, the large amount and the number of fast transfers. Each change needs a reason and is kept in the history |
| **Agent management** (manager only) | Add, edit, suspend, reactivate or delete agents |

Every staff action (approve, reject, suspend, rule change and so on) is written to the `AuditLog` table: who did it, what, and when.

## 6. Security

- Cookie login, with HttpOnly and Secure cookies and a 30-minute sliding session.
- Passwords are stored only as hashes.
- Every page checks the role on the server, and every form is protected by an anti-forgery token.
- Customers can only see and change their own account.
- A suspended user is logged out at their next page, even with a valid cookie.
- The AI models never receive names or account numbers.
- Secrets such as the Groq API key are kept in user-secrets, never in the code.

## 7. How it is built

- **Thin controllers:** the logic is in services (for example `TransferService`, `RiskScorer`, `FraudReviewService`, `SpendingService`), each behind an interface and registered with dependency injection.
- **DTOs:** forms and pages use DTOs, never the database entities.
- **EF Core code first:** each change to the database is a migration.
- **Background workers:** one asks the AI models, and one pays subscriptions.
- **Tests:** an xUnit project with about 293 tests, run against a real throwaway SQL Server database.
- **Design decisions:** recorded in `docs/decisions`, from cookie authentication (002) to the AI summary (018).

## 8. Not built yet

- Card payments (the card and its settings are saved, but nothing uses them).
- Two-factor login (designed, parked).
- Budgets on the Spending insights page.
