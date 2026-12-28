# NorthBank: where we stopped

Updated 2026-12-28. Read this first in a new session, then `NorthBank-Project-Brief.md`.

## Done (all tested by the user, committed in `e28b6d2 Feature Transfare`)

- Auth: cookie login, roles, logout, wrong-password limit, sign-up. See `auth-notes.md`, `decisions/002-cookie-auth.md`.
- Piece 1, accounts and transfers (finished 2026-11-30). See `superpowers/specs/2026-11-24-transfers-design.md` and `superpowers/plans/2026-11-24-transfers.md`.
  - One account per customer, Checking OR Savings, chosen at sign-up (`decisions/003-one-account-per-customer.md`).
  - `TransferService.SendAsync`: one database transaction, conditional UPDATEs, lower AccountId locked first, daily limit $2,500, one-time `TransactionRef`.
  - Transfer page with review popup and history; overview shows real balances and recent activity.

- EF migrations, code first (2026-12-05, `decisions/005-code-first-migrations.md`): `InitialCreate` and `OneAccountPerCustomer` cover the 6 tables in the model. `Database/NorthBank.sql` is now only a checklist. Big picture and tracker: `HIGH_LEVEL_DESIGN.md`.

## Large transfers always wait for a manager (2026-12-28, not committed)

A transfer at or above the manager amount ($2,250, on Fraud rules) is always held, whatever its risk score, and only a manager can decide it. Code: `RiskScorer`. No migration. Decision 022. Claude did it at the user's request. 559 tests pass; it was tried in the browser on a throwaway database.

How to test: restart the app. As a customer, send $10 to another customer, then $2,250 to the same one. The second is on hold, and Case management shows "Manager decides".

Next: the user tests it.

## Companies at another bank (2026-12-28, not committed)

Add company on `/manager/companies` asks for an account number or IBAN again, and the company does not have to be a customer of NorthBank. This replaces the automatic account of the section below. A payment to another bank takes the money from the customer and credits nobody here. Code: `CompanyService.SaveAsync`, `SubscriptionService.PayAsync`. Migration `CompanyAccountNumber` (column `AccountNumber` replaces `AccountId`) is applied the next time the app starts in Development; existing companies keep their account. Decision 011. Claude did it at the user's request.

How to test: restart the app. As manager, add "Gym One" for $20 with account JO94CBJO0010000000000131000302. As a customer, subscribe with today as the first payment; within a minute the balance is $20 lower.

Next: the user tests it.

## Company accounts (2026-12-28, not committed)

Add company on `/manager/companies` opens a new account of type `Company` for the company. Before, the manager typed the account number of a customer. Nobody can log in as a company; it has no card, and customers cannot ask it for money. A new name also changes the name on its account. Code: `CompanyService.OpenAccountAsync`, `Account.Open`. Migration `AddCompanyAccounts` allows the new type and changes the three demo companies; it is applied the next time the app starts in Development. A company that was linked to a person's account before keeps that account. Decision 011. Claude did it at the user's request. 551 tests pass; the migration was tried up and down, and the page in the browser, on throwaway databases.

How to test: restart the app. As manager, open Subscription companies and add "Gym One" for $20. Its account number ends in 03, and Customers & accounts shows it as Company. As a customer, subscribe to it; after the payment its balance is $20.

Next: the user tests it.

## Notification sound (2026-12-28, not committed)

An open page of a customer, agent or manager asks for unread messages every 10 seconds, updates the number on the bell and plays two short tones when a new one arrives. The browser makes the tones, so there is no sound file. Messages that were there at login are silent, and only one tab plays. This check does not count as activity (`Program.cs`, `AsksByItself`), so a quiet login still ends after 30 minutes; a new address that a page asks by itself must be added there. Code: `NotificationController`, `NotificationService.GetUnreadAsync`, `notifications.js`, added to every page by `BodyRoleTagHelper`. No migration. Claude did it at the user's request. 549 tests pass; it was tried on a throwaway database as agent and customer.

How to test: log in as a customer in one browser and as another customer in a second browser. Click once on the first page, then send money to that customer from the second. Within 10 seconds the first page plays the sound and the bell number goes up.

Next: the user tests it.

## ATMs and subscription companies (2026-12-28, not committed)

Two manager pages, in the staff menu and on the homepage menu:

- `/manager/atms`: add, edit and delete ATMs and branches. Customers see it at once in the ATM locator. Code: `AtmService`, `AtmFormDto`, `Views/Manager/Atms.cshtml`.
- `/manager/companies`: add a company with its account number (see the section above), change its name or price, stop it or offer it again. A new price is only for new subscribers. Code: `CompanyService`, `CompanyDto`, `Views/Manager/Companies.cshtml`. Migration `AddStoppedPlans` (column `IsStopped`) is applied to the real database the next time the app starts in Development.
- `Program.cs` looks for the demo companies by account now, not by name, so a renamed one is not added again.
- Every change is on Audit log. The popups of both pages use `manager-forms.js`. Help: `manager-atms.md`, `manager-companies.md`. Decisions 011 and 015.
- Known limit: an account linked to a company is hidden from customers' saved recipients, also when the company is stopped.

Claude did it at the user's request. 548 tests pass; it was tried on a throwaway database, in both themes and at phone width.

How to test:

1. Stop and restart the app. As manager, open ATMs & branches and add a location in Amman (31.95, 35.93). As a customer, find it in the ATM locator. Then delete it.
2. As manager, open Subscription companies and add one. As a customer, subscribe to it.
3. As manager, change its price, then choose Stop. The customer keeps the old price, and another customer cannot see the company.
4. As agent, open `/manager/companies`: access is refused.

Next: the user tests it.

## Manager limits and a customer's daily limit (2026-12-28, not committed)

- Fraud rules has two new limits: manager amount ($2,250) and manager score (0.90). A held transfer with this amount or score, or more, needs a manager. They were constants in `FraudAlert`; now they are columns of `FraudRules`, and `FraudRule.NeedsManager` decides. A change applies at once, also to transfers already on hold. Migration `AddManagerLimits` keeps the limits a manager already saved; it is applied to the real database the next time the app starts in Development.
- A manager can change the bank's daily limit (`Accounts.DailyWireLimit`, $1 to $100,000) of one customer on `/admin/customer/{id}`, with a reason. An agent does not see the form and the server refuses them; the user chose "manager only" over requests from agents. Lowering it also lowers the customer's own limits; raising it does not change them. It is logged as `ChangeDailyLimit`. No migration. Code: `CustomerAdminService.SetDailyLimitAsync`, `AdminController.SetDailyLimit`.
- The risk rule "HighDailyTotal" counts 80% of the bank's limit, so it comes later for a customer with a higher limit. The customer gets no message about a new limit.

Claude did it at the user's request. 532 tests pass; it was tried on a throwaway database.

How to test:

1. Stop and restart the app. As manager, open Customers & accounts, choose View, and change the daily limit to 4000 with a reason. Staff actions and Audit log show it.
2. As that customer, Transfer shows the new daily limit. If the customer set their own lower limit, that one still counts.
3. As agent, open the same customer: there is no form.
4. As manager, open Fraud rules and set Manager amount to 2000. A held transfer of $2,000 or more now says "Manager decides" on Case management. Set it back to 2250.

Next: the user tests it.

## Audit log (2026-12-28, not committed)

The manager opens `/manager/audit` ("Audit log" in the staff menu) and sees the logged actions of agents and managers, 25 rows a page, with filters for staff member, action and days (UTC). A transfer links to Investigation, a customer or an account to the customer's page. Customers' own changes (PIN, limits, card) are in the same table but are not shown; Reports listed them under "Latest staff actions" by mistake, and that is fixed. Code: `AuditService`, `AuditDto`, `ManagerController.Audit`, `Views/Manager/Audit.cshtml`, the menu link in `admin-shell.js`, `Help/manager-audit.md`. Case actions are logged since the same day (`CaseService`: `TakeCase`, `ReleaseCase`, `AssignCase`, `AddCaseNote`), in the same database transaction as the change; older ones are not in the log. They have `EntityType` "Transaction", so a query that looks for a decision must filter by `Action` too. Known limit: staff changes to their own details, email or password write no row, and cases that become free because an agent was suspended or deleted show only as `SuspendAgent` or `DeleteAgent`. No migration. Claude did it at the user's request. 525 tests pass; the page was clicked through on a throwaway database. Design: `superpowers/specs/2026-12-28-audit-log-design.md`.

How to test:

1. Stop and restart the app. Log in as manager and choose Audit log at the bottom of the menu.
2. Suspend and reactivate a customer, then open Audit log again: both are on top, with your name.
3. Filter by yourself, by an action and by today. Clear shows everything again.
4. On Case management, assign a case to an agent. As that agent, add a note with a file and release the case. Audit log shows all three, with the names and the file name, and links to the transfer.
5. As a customer, change the PIN. It must not appear on Audit log or on Reports.
6. As an agent, open `/manager/audit`: access is refused, and the menu has no link.

Next: the user tests it. After that: agent performance.

## Customer 360 page (2026-12-28, not committed)

Staff open one customer on `/admin/customer/{id}`: choose View on Customers & accounts, or the sender on Investigation. The page shows balance, pots, limits, card, logins, flagged transfers, recent activity and staff actions. It only reads, except Suspend/Reactivate, which returns to the same page. The ID number shows its last 4 characters. Code: `CustomerOverviewService`, `CustomerOverviewDto`, `AdminController.Customer`, `Views/Admin/Customer.cshtml`, `Help/staff-customer-page.md`. No migration. Claude did it at the user's request. 517 tests pass; it was clicked through on a throwaway database, in both themes and at phone width. Design: `superpowers/specs/2026-12-28-customer-overview-design.md`.

How to test:

1. Stop and restart the app. Log in as manager, open Customers & accounts and choose View beside a customer.
2. Compare the balance and the latest transfers with that customer's own History.
3. Choose Investigate on a transfer, then choose the sender's name: you are back on the customer.
4. Choose Suspend, then Reactivate: you stay on the page, and both appear under Staff actions.
5. As a customer, open the same address: access is refused.

Next: the user tests it. Ideas for this page: freeze the card, reset the PIN.

## Savings pots (2026-12-27, not committed)

A customer puts money aside for a goal on `/customer/pots` (linked from Accounts and Overview): create a pot, move money in and out, see the progress, delete. Money in a pot is not in the balance, so transfers and subscriptions cannot spend it. Every move is one database transaction with one `Transactions` row (`PotIn` or `PotOut`, column `PotId`). Moves are on History under All, but not in Insights, the daily limit, the risk score or the staff pages. Code: `PotService`, `CustomerController` (`Pots`, `MovePot`, `DeletePot`), `Views/Customer/Pots.cshtml`, `pots.js`. A new query on `Transactions` that counts spending needs `PotId == null`. Migration `AddSavingsPots`: applied to the real database the next time the app starts in Development. Claude did it at the user's request. 509 tests pass; it was clicked through on a throwaway database, desktop and phone width. Design: `superpowers/specs/2026-12-27-savings-pots-design.md`, decision 026.

How to test, as a customer with at least $300:

1. Restart the app. Open Accounts, choose "Open savings pots", and create "Laptop" with goal $800.
2. Type $200 and double-click Move in: the pot has $200 (25%), and the balance is $200 lower, not $400.
3. Move out $50, then try to move out $500: it is refused and nothing changes.
4. Open Transfer and try to send more than your balance: the money in the pot is not used.
5. Open History: both moves are there. "Money out" does not show them, and Spending insights did not change.
6. Delete the pot: the $150 is back in your account. As manager, `/admin/management` shows "in savings pots" while a pot has money.

Next: the user tests it.

## Request money (2026-12-27, not committed)

A customer asks another NorthBank customer for an amount on `/customer/requests`, or in the Request money card on Transfer (the same form, `_RequestForm.cshtml`). Quick request in that card shows favorites with a NorthBank account, and fills in the account number. "Add favorite" (top right of Quick send and Quick request) opens one popup, `#favoriteDialog` in `Transfer.cshtml`, with the people already paid and a star for each; it replaced the "People you sent money to" list. The "Request money" button on Overview opens this card. The other customer gets a notification, and accepts with the PIN or declines. Accepting pays through `TransferService.SendAsync`, so limits, risk score and holds still apply. The request is claimed in the same database transaction as the money, so it is paid at most once. Code: `MoneyRequestService`, `SendAsync` (`moneyRequestId`), `FraudReviewService.DecideAsync` (message after a rejection), `CustomerController` (`Requests`, `AcceptRequest`, `DeclineRequest`, `CancelRequest`), `Views/Customer/Requests.cshtml`, `requests.js`. Migration `AddMoneyRequests`: applied to the real database the next time the app starts in Development. Claude did it at the user's request. 478 tests pass; it was clicked through on a throwaway database, desktop and phone width. Design: `superpowers/specs/2026-12-27-request-money-design.md`, decision 025.

How to test (two customers, A and B, in two browsers). A second customer: sign up, then approve it on `/admin/newcustomers`; a new one starts at $0, so let it be A. B needs at least $2,420, must have sent nothing today and never have paid A.

1. Restart the app. On hold first: as A open Transfer, go to the Request money card, type B's account number (B sees it on Accounts) and $2,400, Send request.
2. As B: open the bell, choose the message, Accept, type the PIN. B sees "Being checked", A still sees "Waiting". Approve it as manager on `/admin/held`: both see "Paid".
3. As A: ask for $20. As B: Accept with a wrong PIN: nothing is paid. Accept again with the right PIN: "Paid", and A gets "You received $20.00".
4. As A: ask again, then Cancel. Ask once more, and B declines: A gets a message.

Next: the user tests it. After that: QR pay.

## Staff theme: light by default, no dark flash (2026-12-27, not committed)

Staff pages open in the light theme unless the person chose dark with the button. Before, every page was painted dark first and `admin-shell.js` made it light afterwards. Now the page has `admin-light-theme` in its `<body>`, and the script tag has `blocking="render"`, so the browser waits for it before the first paint. A new staff page needs both. Claude did it at the user's request, checked frame by frame in a scratch copy.

Next: the user restarts the app and clicks through the staff menu.

## Transaction health donut (2026-12-27, not committed)

The Transaction health card on `/admin` has a new donut: the total is in the middle, every status row shows its count and percent, and pointing at a slice or row shows its number in the middle (a click keeps it, Escape clears it). The look comes from a React component (21st.dev, DonutTotal), rebuilt without React like the PIN boxes. Code: `Views/Admin/Index.cshtml`, `admin-dashboard.js`, `admin-dashboard.css` (`.donut-*`). Claude did it at the user's request, tested in a scratch copy with a throwaway database.

The line chart under it now fills the card at every width, and each point is exactly above its day name.

Next: the user restarts the app and looks at `/admin`.

## Contact form, staff inbox and homepage (done 2026-12-25, not committed)

Visitors write to the bank on the homepage (`#contact`), staff answer from `/admin/messages`. The homepage also has "How fraud review works", a new About text, an FAQ, and only true text (no wise.com links, no invented numbers). Code: `ContactService`, `HomeController.Contact`, `AdminController` (`Messages`, `HandleMessage`), `Views/Admin/Messages.cshtml`, `home.js`, `home.css`. Migration `AddContactMessages`: applied to the real database the next time the app starts in Development. Claude did it at the user's request. 521 tests pass; the pages were clicked through on a throwaway database. Design: `superpowers/specs/2026-12-25-contact-inbox-design.md`, decision 024.

The Personal and Staff menus (desktop and phone) name only real pages. Each link goes to the login and then opens that page (`ReturnUrl`). When a page is renamed or added, change these menus in `Views/Home/Index.cshtml` too.

Next: the user sends a message from the homepage and handles it as an agent.

## Device alerts (done 2026-12-25, not committed)

Every customer login adds a message on the bell. Every other open device of the same customer asks "Is this you?" within about 10 seconds: "Yes, it's me" counts only for the device that said it; "No, log it out" ends that login and opens the password change. Code: `SecurityService` (`GetOtherLoginAsync`, `AnswerLoginAsync`), `AuthService.LoginAsync`, `CustomerController` (`OtherLogin`, `AnswerLogin`), `device-alerts.js`. The 10-second check does not count as activity (`Program.cs`). Migration `AddDeviceAlerts`: applied to the real database the next time the app starts in Development. Claude did it at the user's request. 453 tests pass; it was tried with two logins on a throwaway database, not yet on a real second device. Design: `superpowers/specs/2026-12-25-device-alerts-design.md`, decision 023.

Next: the user tests it with Chrome and Edge, then with the iPhone over Tailscale. After that: Google sign-in, which needs its own design. "No, log it out" must then also unlink Google.

## Sky blue brand color (2026-12-25, not committed)

The green brand is now sky blue on every page: `#a9d0ff` (main) and `#0b2545` (dark), in all files of `wwwroot/css` except Bootstrap, the pictures in `assets/user-heroes`, and `ui/pin-input.css`. The CSS variables keep their old names, so `--lime` is sky blue and `--forest` is navy. Green stays only where it has a meaning: completed, active, approved, low risk and money in. The database diagrams, the Word documentation and the presentation use the same colors. The HTML and Figma prototypes are still green.

## Who decides a held transfer (done 2026-12-24, not committed)

An agent can approve or reject only a case they took. A manager can decide any case, and can assign a case to an active agent or move it (Case management page). A transfer of $2,250 or more, or with a rule score of 0.90 or more, needs a manager. Code: `FraudReviewService.DecideAsync` (the check), `FraudRule.NeedsManager` (the two numbers, on Fraud rules since 2026-12-28), `CaseService.AssignAsync`, `AdminController.AssignCase`. The agent gets a message in the same database transaction, and so does the old owner when a case is moved: the bell on every staff page (`Views/Shared/_StaffBell.cshtml`, before it was only a link to Flagged) opens `/admin/notifications`. It uses the `Notifications` table of the customers. No migration. See `decisions/022-who-decides-a-case.md`. Claude did it at the user's request, tested in a scratch copy with a throwaway database.

## Help assistant, RAG (done 2026-12-24, not committed)

A Help button on every logged-in page opens a chat that answers questions about the bank. It finds the right articles for the role (`Help/*.md`), the small model `openai/gpt-oss-20b` on Groq answers from them, and C# adds the page link and the person's own numbers. It cannot change anything. Code: `HelpController`, `Services/Help` (`HelpLibrary` = search, `HelpService`, `HelpPrompt`), `GroqLlmClient`, `help.js`, `help.css`. No migration. 442 tests pass; it was tried with the real model on a throwaway database. Claude did it at the user's request. Design: `superpowers/specs/2026-12-24-help-assistant-design.md`, decision 021.

Updated 2026-12-25 (new look, only `help.js` and `help.css`): every page starts with the panel closed, and opening it shows the last 6 questions of this login again. They are kept in this browser tab until logout, without the person's own numbers. Clicked through in a scratch copy for a customer and an agent, in both staff themes and at phone width.

When a page or a rule changes, change its article in `Help` too: Help knows only what is written there.

## Approval of new customers (done 2026-12-23, not committed)

Sign-up asks for more information and no longer logs in: Admin or Manager must approve the customer on `/admin/newcustomers`, or reject with a reason that the login shows. Code: `AuthService.RegisterAsync` and `LoginAsync` (`LoginResult`), `CustomerAdminService` (`GetApplicationsAsync`, `ApproveAsync`, `RejectAsync`), `Views/Admin/NewCustomers.cshtml`, `Views/Account/Submitted.cshtml`, `signin.js`. Migration `AddCustomerApproval`: applied to the real database the next time the app starts in Development. Claude did it at the user's request. 334 tests pass; the flow was clicked through on a throwaway database. The sign-up form is shown in 3 steps (login details, about you, optional) so nobody has to scroll; it is still one form and one POST, and the steps are only in `signin.js`. Design: `superpowers/specs/2026-12-23-customer-approval-design.md`, decision 020.

## Favorites and transfer PIN (done 2026-12-23, not committed)

The Transfer page has "Quick send" for favorites, and a 4-digit PIN is the last step of a transfer. A customer without a PIN must create one before any other customer page opens; it is changed on Security with the password. Code: `PinService`, `CustomerController` (`OnActionExecutionAsync`, `CreatePin`, `ChangePin`, `SetFavorite`), `TransferService.SetFavoriteAsync`, `Views/Customer/CreatePin.cshtml`, `transfer.js`. Migration `AddPinAndFavorites`: applied to the real database the next time the app starts in Development. Claude did it at the user's request. 316 tests pass; the pages were clicked through on a throwaway database. Design: `superpowers/specs/2026-12-23-favorites-and-pin-design.md`, decision 019.

On Security, "Change PIN" and "Change limits" are buttons that open the same kind of popup (2026-12-24): first the password (`CustomerController.CheckPassword`, `_PasswordStep.cshtml`), then the change, with an animation for right and wrong (`security.js`). `ChangePin` and `SetLimits` check the password again, so the first step cannot be skipped.

Long lists show 5 rows and a "Show more" button that opens the whole list in a popup (2026-12-24, `short-lists.js`, added to every logged-in page by `BodyRoleTagHelper`). It works by itself for every `.wise-table`; another kind of list needs `data-short-list="Title"`. History has its own pages, so its table has `data-all-rows` and stays as it is.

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

## Staff menu (done 2026-12-28, not committed)

The groups, their order and one icon per page are in `wwwroot/js/admin-shell.js` (`menu` and `pageIcons`): Monitor, Fraud review, Customers, Bank management (managers only) and My account. The Staff credentials page was removed; its badge and latest login tries are now on My settings (`/admin/settings`).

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

- Admin pages on real data (Claude did it, not committed): Live stream and Flagged (2026-12-15). On 2026-12-21: the sidebar numbers beside them come from `GetMenuCountsAsync` on every admin page and the manager page, and a new rule `LargeAmount` (+0.40 at $1,000 or more) puts large transfers to known recipients on Flagged. Old transfers keep the score they were given. Overview (`/admin`, 2026-12-21): `GetOverviewAsync` gives counts per UTC day, status shares, High/Medium counts, decisions made today (from `AuditLog`), the riskiest held transfer and the newest 5 rows; the invented numbers with no data behind them (analysts on duty, SLA, average response, open cases) were removed. Investigation, AI assessment and Decision (`/admin/investigation/{id}` and so on, 2026-12-21) show one sent transfer through `GetCaseAsync`; without an id they open the riskiest held transfer, else the newest flagged one, else Flagged. Decision posts to the existing `Approve` and `Reject`. While a transfer is on hold, `_CaseQueue.cshtml` shows Previous, "2 of 5 on hold" and Next (highest rule score first), and a decision on the Decision page opens the next one. Checked in a browser as manager. Dropped from the Decision page because nothing saves them: the written reason and "lock account access". The old sample pages (`*2048`, `CaseSaved`) were deleted on 2026-12-21. Customers & accounts (`/admin/management`, 2026-12-21): `CustomerAdminService` lists real customers and accounts and switches them between Active and Suspended (Admin and Manager, logged in `AuditLog`). A suspended customer cannot log in, and `OnValidatePrincipal` in `Program.cs` ends an open session at the next page; a suspended account cannot send or receive, but a refund of a rejected transfer still arrives. Delete and "View activity" were removed. Reports (`/admin/reports`, 2026-12-21): `GetReportAsync` counts flagged, rejected (fraud) and approved (false alarm) transfers, the last 4 weeks, how often the rules and each AI model agreed with staff, and the newest 20 `AuditLog` rows; `/admin/flaggedcsv` downloads the flagged transfers. The sample SAR XML, the duty summary and the officer card were removed. Customer confirmations (2026-12-21, migration `AddCustomerConfirmations`): a customer with a held transfer sees a notice on Overview, Transfer and Security, and answers once on `/customer/fraudconfirmation` ("Yes, this was me" or "No, this wasn't me"). Staff see every answer on `/admin/confirmations` and on the Decision page. The answer never moves money; a person still approves or rejects. Case management (`/admin/cases`, 2026-12-21, migration `AddCaseAssignment`): one case per held transfer, and the case is its `FraudAlerts` row (no `FraudCases` table). Staff take a case (`AssignedTo`) and release it; a manager can release any case. It closes by itself on approve or reject. Taking a case only shows who works on it: other staff can still decide. SLA and escalation were removed. My settings (`/admin/settings`, 2026-12-21): the logged-in admin or manager changes their own name, phone, login email and password (`AuthService`); email and password change in a popup that asks for the current password first (the server checks it again when saving), and wrong tries count toward the login limit. The initials in the top bar come from the login cookie. Agent management (`/manager`, managers only, 2026-12-21): `AgentService` adds, edits, suspends, reactivates and deletes users with the Admin role, each change logged in `AuditLog`. Delete sets the status to Deleted and keeps the row. Suspend and Delete free the agent's open cases. There is no password reset by the manager yet. Fraud rules (`/admin/rules`, managers only, 2026-12-21, migration `AddFraudRules`, decision 009): `FraudRuleService` saves three limits (hold score, large amount, fast transfers) in the one-row table `FraudRules`; `SendAsync` reads them for every transfer, and each change is an `AuditLog` row shown as the history. The points of each rule stay in `RiskScorer`. Staff credentials (`/admin/credentials`, Admin and Manager, 2026-12-21): `AuthService.GetBadgeAsync` shows the logged-in person's name, role, staff number (`ST-` + user id), email, status, date added and latest 10 login tries. Read only; the security key, clearance level, signature and station were removed because nothing saves them. 156 tests pass.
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

The admin and manager pages (except the admin Overview, Investigation, AI assessment, Decision, Customers & accounts, Reports, Customer confirmations, Case management, My settings, Agent management, Fraud rules, Live stream, Flagged, Held and the sidebar numbers).
