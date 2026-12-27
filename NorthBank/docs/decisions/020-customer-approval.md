Status: accepted (2026-12-23)

## Problem
Anyone could sign up and use the bank at once, and the bank knew only a name and an email.

## Decision
- Sign-up saves the user as `Pending`, with an `Inactive` account that cannot send or receive money. It no longer logs the customer in.
- Staff (Admin or Manager) decide on `/admin/newcustomers`. Approve makes the user and the account `Active` in one database transaction. Reject needs a reason. Both write `AuditLog`, without the ID number.
- `LoginAsync` returns `LoginResult`. "Waiting" or the reject reason is shown only after the right password, and that try is not counted as a wrong one.
- The new information is in `Customers`; phone and nickname use the existing `Users` columns. The ID number is saved in capitals without spaces or dashes and is unique.
- Reject is folded away from Approve, because two buttons side by side led to a wrong approval before (decision 017).
- Existing customers stay active, with these fields empty.

## Rejected
- Opening the account only at approval: `Program.cs` gives every customer without an account an active one at the next start.

## Known limits
- ID numbers are saved as normal text. Use invented ones in a demo.
- Sign-up says when an email or an ID number is already used, so somebody can test a number.
- No email is sent: the customer must try to log in to see the result.
- A decision is final for staff who approve by mistake: suspend the customer on Customers & accounts.
