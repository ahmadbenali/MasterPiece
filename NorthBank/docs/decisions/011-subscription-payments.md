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

## Known limit
A payment held by the fraud rules keeps the text "payment under review" on the Subscriptions page after staff decide. History shows the real result.

## Rejected
- Reminders only: a list, not a payment.
- Weekly and yearly payments, finding repeated payments automatically, email reminders: not asked for.
