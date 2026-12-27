Status: accepted (2026-12-25)

## Problem
Visitors could not contact the bank, and the homepage had text about another company.

## Decision
- One shared inbox on `/admin/messages` for Admin and Manager. Anybody handles any message; the page shows who did it.
- "Mark handled" is one conditional UPDATE, so only the first of two people counts. It writes an `AuditLog` row.
- Staff reply from their own email program (`mailto:`), because the app cannot send email.
- The number of new messages is in the staff menu, not on the bell: one visitor's message would write a row for every staff member.
- Spam: 3 tries in 10 minutes for each IP address, and a hidden field for bots. A bot sees "sent", but nothing is saved.
- The homepage says only what the project really does. The currency card stays as an example with a $0.00 fee.

## Rejected
- An owner for each message: it repeats most of Case management.
- Only a notification: nobody knows if a message was answered.
- CAPTCHA and sending email from the app.

## Known limits
- Two people can answer the same message before one of them marks it.
- Behind Docker or a proxy, all visitors can share one IP address and one limit. The app does not trust `X-Forwarded-For`, because anyone can write it.
- Nobody checks that the email address belongs to the visitor.
- The page loads every new message, without pages.
