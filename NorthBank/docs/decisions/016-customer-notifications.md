Status: accepted (2026-12-23)

## Problem
A customer had to open the right page to learn that a held transfer was decided, money arrived or a subscription payment failed.

## Decision
- One table, `Notifications`: user, message, link, created time, read time. A bell on every customer page counts the unread ones, and `/customer/notifications` lists the latest 50.
- The service that causes the event adds the row, in the same database transaction as the money. `NotificationService` only reads and marks as read.
- Opening the page marks everything as read.
- A rejected transfer never gives the reason, because that would teach a fraudster the rules. The receiver hears nothing while a transfer is on hold.

## Rejected
- Working the messages out from `Transactions` on each page: a failed subscription payment has no transaction row.
- SignalR for live updates: a lot of code. It can be added on top of the saved rows.
- The `Channel`, `Recipient` and `Status` columns of the SQL script: nothing sends SMS or email.

## Known limits
- The count changes when a page loads, not live.
- Only the latest 50 are shown, and nothing deletes old rows.
- Customers only. The staff bell still opens Flagged transactions.
- This table cannot send 2FA codes.
