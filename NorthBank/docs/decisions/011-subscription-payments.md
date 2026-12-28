Status: accepted (2026-12-21)

## Problem
The Subscriptions page showed three invented rows and its switches saved nothing. There is no real company and no real money to pay.

## Decision
- Payments are automatic (user's choice). A company is a `SubscriptionPlans` row that points to a normal NorthBank account. `Program.cs` adds three demo companies in Development only, each a customer with a random password, so nobody can log in as one.
- `SubscriptionWorker` runs every minute and pays what is due through `TransferService.SendAsync`, so the balance check, the daily limit and the fraud rules apply.
- Never twice: the reference is `TX-` + `PaymentKey` + the payment date, and `TransactionRef` is UNIQUE. `PaymentKey` is random, so another customer cannot guess it: the transfer form also sends a reference, and a guessed one could block a payment. Only a row with the same payer, company and amount counts as paid; anything else shows as failed.
- Dates are UTC and counted from the first payment (31 Jan, 28 Feb, 31 Mar). After downtime one payment is made, not one for each missed date. Dates missed while paused are not charged.
- Not enough money: nothing moves, the reason shows on the page, the next try is the next payment date.
- A suspended customer is not charged, because they cannot log in to cancel.
- The price is copied when the customer subscribes, so a later price change does not change it silently.
- Added 2026-12-28: a manager adds and changes companies on `/manager/companies`. The account cannot change later, because current subscribers would silently pay somebody else. Stop (`IsStopped`) means no new subscribers; current ones keep paying until they cancel (user's choice). There is no delete, because subscriptions point to the row.
- Changed 2026-12-28: Add company opens a new account of type `Company` (number ends in 03) instead of asking for the account number of a customer (user's choice). `Accounts` needs a customer, so the company also gets a `Users` and a `Customers` row, with an empty password hash, which no password matches, and an address that ends in `no-login.invalid`. It gets no card and cannot be asked for money. The migration `AddCompanyAccounts` changes the three demo companies and keeps their account numbers. A company that a manager linked to a person's account keeps that account.

- Changed again 2026-12-28: Add company opens no account. The manager types an account number or IBAN, and the company does not have to be a customer of NorthBank (user's choice). `SubscriptionPlans.AccountNumber` replaces `AccountId`; the migration `CompanyAccountNumber` copies the numbers, so existing companies keep their accounts. A number with no NorthBank account is paid like any transfer to another bank (`SWIFT`): the customer is charged and nobody at NorthBank is credited. A number that looks like NorthBank (`NB` and 10 digits) must be an existing active account, because a typing mistake could later be the number of a new customer. The number cannot change later. The type `Company` stays for accounts that already have it.

## Known limits
Whether an IBAN really exists is not checked: there is no other bank to ask. Money leaves a Company account only as a cash withdrawal on Cash desk, because nobody logs in as a company.

A payment held by the fraud rules keeps the text "payment under review" on the Subscriptions page after staff decide. History shows the real result.

## Rejected
- Reminders only: a list, not a payment.
- Weekly and yearly payments, finding repeated payments automatically, email reminders: not asked for.
