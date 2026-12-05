# NorthBank: where we stopped

Updated 2026-12-02. Read this first in a new session, then `NorthBank-Project-Brief.md`.

## Done (all tested by the user, committed in `e28b6d2 Feature Transfare`)

- Auth: cookie login, roles, logout, wrong-password limit, sign-up. See `auth-notes.md`, `decisions/002-cookie-auth.md`.
- Piece 1, accounts and transfers (finished 2026-11-30). See `superpowers/specs/2026-11-24-transfers-design.md` and `superpowers/plans/2026-11-24-transfers.md`.
  - One account per customer, Checking OR Savings, chosen at sign-up (`decisions/003-one-account-per-customer.md`).
  - `TransferService.SendAsync`: one database transaction, conditional UPDATEs, lower AccountId locked first, daily limit $2,500, one-time `TransactionRef`.
  - Transfer page with review popup and history; overview shows real balances and recent activity.

- EF migrations, code first (2026-12-05, `decisions/005-code-first-migrations.md`): `InitialCreate` and `OneAccountPerCustomer` cover the 6 tables in the model. `Database/NorthBank.sql` is now only a checklist. Big picture and tracker: `HIGH_LEVEL_DESIGN.md`.

## Next: the user chooses

- **Piece 2, risk score:** every transfer gets a score from rules; low is Completed, medium is Completed and reviewed later, high is OnHold. The status is chosen in `TransferService.SendAsync` (comment "piece 2 decides the status here").
- **Cash desk:** staff deposit and withdraw cash for a customer, with a reason in `AuditLog` (`decisions/004-cash-desk-staff-only.md`). Needs its own short design first.

## Open decisions

- Where the three LLMs run (Ollama on the PC or a cloud API): decide before piece 3.
- 2FA is designed but parked: build only when asked.

## How we work

- The user is a junior developer. Explain simply (Why, How, What), one step at a time, end with how to test.
- For tasks the user hands over ("you add it"): test in a scratch copy with a throwaway LocalDB database first, then apply to the project keeping line endings and BOM, then tell the user exactly how to test. Never test in the user's project or database.
- Design before code: approaches, a short design the user approves, then a plan.
- Commit only when the user asks.
- After a finished feature: update `docs` notes, this file, and graphify (`python graphify-out/build_notes.py`, then `python graphify-out/build.py`, from `NorthBank/`).

## Still sample data

Overview cards, the History page (`/customer/history`), the admin and manager pages, and the other customer pages (insights, subscriptions, security, ATM).
