# Customer 360 page: design

Approved by the user on 2026-12-28 ("Yes, you build it").

## Goal

An agent or a manager opens one customer and understands them without visiting five pages. The main question is "is this transfer normal for this person?".

## Approaches

1. **A new page with its own read-only service (chosen).** `CustomerAdminService` stays small, and the service is easy to test.
2. A popup on Customers & accounts. Rejected: too crowded, and Investigation cannot link to it.
3. More cards on Investigation. Rejected: it works only for a customer who has a transfer.

## The page: `/admin/customer/{id}`, Admin and Manager

- Name, status, Suspend or Reactivate, contact details, balance, money in pots.
- Numbers: sent in the last 30 days (completed transfers), flagged transfers (rules said Medium or High), rejected transfers.
- Account, bank limit, the customer's own limits, and the card.
- The last 10 logins, the last 10 flagged transfers, the last 10 money movements in and out, and the last 10 staff actions on this customer or account.
- The way in: a View button in the Action column of Customers & accounts (the user chose this instead of a link on the name), and the sender on Investigation.

## Decisions by Claude, shown to the user before the approval

- Read only, except Suspend/Reactivate: the existing action, which then returns to this page.
- The ID number is masked in the service (last 4 characters). Income, employer and address stay on New customers.
- No PIN or password data. An unknown id, or the id of a staff member, gives 404.
- Moves into and out of pots are left out, as on the other staff pages.
- Staff actions do not repeat transfer decisions: the flagged list shows their result.

## Not included

Card freeze, PIN reset and changing limits. No new table and no migration.
