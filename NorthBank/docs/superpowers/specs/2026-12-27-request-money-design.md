# Request money: design

Approved by the user on 2026-12-27.

## Goal

A customer asks another NorthBank customer for an amount. The other customer accepts with their PIN, which pays, or declines.

## Approaches

1. **Claim the request inside `SendAsync` (chosen).** The request changes from Pending to Accepted in the same database transaction that moves the money. A refused payment undoes both.
2. Mark the request before or after the payment. Rejected: a crash between the two steps leaves an accepted request without money, or money without an accepted request.
3. A second payment path only for requests. Rejected: the limits, the risk score and the hold would exist twice.

## Decisions by the user

- Own page `/customer/requests`, linked from Transfer and from the notification, not in the top menu. Later the same day: the link on Transfer became a card with the form and Quick request.
- The requester can cancel while the request is waiting.
- Requests never expire.

## Decisions by Claude

- One waiting request to the same person at a time (unique index). It stops double clicks and a flood of messages.
- The requester sees the account number, never the payer's name.
- On hold: the payer sees "Being checked", the requester still sees "Waiting" (decision 016: the receiver hears nothing). After a rejection the requester hears "was not paid", without the reason.
- The payment gets the category Friends & family. The payer can change it on History.
- From $0.01 to $1,000,000 for one request. The payer's own limits are checked at the payment.

## Not included

A message with the request, reminders, a link in the top menu.
