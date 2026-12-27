# Approval of new customers and a longer sign-up form

Approved by the user 2026-12-23. Decision: `decisions/020-customer-approval.md`.

## Flow
Sign up -> waiting page -> staff approve -> log in -> create PIN. If staff reject, the login shows the reason. Approval happens once, not at every login.

## Fields
- Required: full name, email, password, account type, phone, date of birth (18 or older), ID or passport number (used once), address, city.
- Optional: nickname, occupation, employer, monthly income.

The form is shown in 3 steps, at the user's request: 1 login details, 2 about you, 3 optional. Next checks the fields of the step. Create account sends everything in one POST, and the server checks it all again.

## Staff
`/admin/newcustomers`, for Admin and Manager: the information of each waiting customer, Approve, and Reject with a reason. A rejected customer stays on the page and can be approved later, because the email is already used.

## Approaches
- `Users.Status` = Pending or Rejected (chosen): every login and every page already needs `Active`.
- A separate applications table, copied to `Users` on approval: two places for a password hash and an email.
- Let the customer log in to a limited page while they wait: every customer page needs one more check.

## Not included
Photo of the ID, emails, editing these fields on Profile, asking existing customers for them.
