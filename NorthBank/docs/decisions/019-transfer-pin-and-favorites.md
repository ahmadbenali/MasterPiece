Status: accepted (2026-12-23)

## Problem
Customers typed the same recipient again for every transfer, and anyone at an unlocked screen could send money.

## Decision
- A 4-digit PIN is the last step of a transfer. `PinService.CheckAsync` runs in the Transfer action before `SendAsync`, so subscription payments work without a PIN.
- `CustomerController.OnActionExecutionAsync` sends a customer without a PIN to `/customer/createpin` from every customer page. It asks the database, so it also works for customers who were already logged in.
- `CreateAsync` only writes when there is no PIN. Replacing one needs the password and writes an `AuditLog` row without the PIN.
- A try is counted in one SQL UPDATE before the PIN is checked, so tries at the same moment are all counted. After 5 wrong tries, sending waits 15 minutes.
- The PIN is not in `TransferDto`: that form is shown again after a refusal, and subscriptions use it.
- Favorites are `Beneficiaries.IsFavorite`, only for people already paid. The risk score treats a saved recipient as known, so adding a stranger would skip the "new recipient" check.
- The 4 boxes are one real input under a drawing, so paste, Backspace and screen readers work. Tailwind classes start with `tw:` and its reset is off, because Bootstrap and `workspace.css` use the same class names.

## Rejected
- React and Ark UI for the PIN boxes: the pages are Razor views, and the user asked for HTML, CSS, TypeScript and Tailwind only.
- Counting wrong PINs in `LoginSessions`: it would lock the login and raise the fraud score.
- Checking the PIN in `SendAsync` or only in JavaScript.

## Known limits
- Four numbers are only 10,000 choices. The 5 tries protect the page, but somebody who steals the database can guess the hash.
- Easy PINs such as 1234 are allowed.
- Starting a subscription does not ask for the PIN.
