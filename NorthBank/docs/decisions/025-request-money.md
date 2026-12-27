Status: accepted (2026-12-27)

## Problem
A customer could only send money. To get money back from another customer, they had to ask outside the app.

## Decision
- One table, `MoneyRequests`: who asked, who was asked, amount, status (Pending, Accepted, Declined, Cancelled) and the reference of the payment.
- Accepting pays through `TransferService.SendAsync`, so the limits, the risk score and the hold still apply. The amount and the receiver come from the database; the form sends only the request id and the PIN.
- `SendAsync` has an optional `moneyRequestId`. Its transaction starts with one conditional UPDATE, Pending to Accepted, only for the person who was asked. A second click changes 0 rows and is refused. A refused payment undoes the UPDATE, so the request waits again.
- `MoneyRequestService.AcceptAsync` checks the PIN before that transaction. Inside it, a rollback would also erase the count of wrong PINs.
- Whether the payment is on hold is not saved in the request. It is read from the transaction, so the two can never disagree.
- While a payment is on hold, only the payer sees "Being checked". The requester sees "Waiting", because the receiver must hear nothing (decision 016).
- The requester never sees the payer's name, because a transfer does not show whose account number it is either.

## Rejected
- Changing the request before or after the payment: a crash between the two steps leaves them different.
- An end date: the requester can cancel and the payer can decline.

## Known limits
- While a payment is on hold, the requester's Cancel button is gone. Somebody who looks closely can guess that something happened.
- After a decline the requester can ask again at once. There is no way to block a person.
- The requester must know the account number.
- The rule of one waiting request does not count a payment on hold. The requester can then ask the same person again, and both can be paid. Each request is still paid once.
