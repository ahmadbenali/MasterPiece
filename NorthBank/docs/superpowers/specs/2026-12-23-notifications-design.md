# Customer notifications: design

Status: approved by the user (2026-12-23). Claude builds it at the user's request.

## Why

A customer has to open the right page to learn that a held transfer was decided, money arrived or a subscription payment failed. They should see it from any page.

## What we build

A bell with the unread count in the header of every customer page. It opens `/customer/notifications`: the latest 50, newest first, each with a link.

| Event | Opens |
|---|---|
| Transfer on hold: "Was this you?" | Fraud confirmation |
| Held transfer approved | History |
| Held transfer rejected and refunded | History |
| Money received from another customer | History |
| Subscription payment failed | Subscriptions |
| Cash deposit or withdrawal | History |

## Approaches

- **Save a row when the event happens (chosen):** in the same database transaction as the money, so a rollback leaves no false message.
- Work it out from `Transactions` on each page: a failed subscription payment has no transaction row, so it would be missed.
- SignalR for live updates: a lot of code. It can come later on top of the saved rows.

## Decisions

- Table `Notifications`: user, message, link, created time, read time. The SMS, email and status columns of the SQL script are left out because nothing uses them.
- Opening the page marks everything as read. New ones still show a dot on that visit.
- The count changes when a page loads, not live.
- A rejected transfer never gives the fraud reason.
- No notification for a successful subscription payment or a normal sent transfer.
- Customers only: the staff bell keeps opening Flagged transactions.
- Old events get no notification.

## What would make it a failure

- A message about money that did not move, or no message when it did.
- A customer sees another customer's messages.
- A problem with a notification changes how money moves.
