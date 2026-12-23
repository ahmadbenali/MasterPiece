# Case notes and evidence: design

Status: approved by the user (2026-12-23). Claude builds it at the user's request.

## Why

The bank saves who decided a held transfer, but not why. Staff also have no place to share what they learned about a case.

## What we build

- **Investigation page:** a list of notes, newest first, and a form to add one. A note can carry one file.
- **Decision desk:** a required reason to approve or reject, and the same list without the form.
- **Held transfers:** the one-click Approve and Reject buttons become one Decide link to the Decision desk.

## Rules

- Admins and managers can add notes to any case, open or closed. Only a transfer that was on hold has a case.
- A note has 1 to 1,000 characters. A file is optional and always comes with a note.
- A file is PNG, JPG or PDF, up to 5 MB. The server checks its first bytes. It always downloads and never opens inside the site.
- Nobody can edit or delete a note.
- The reason is saved in the same database transaction as the money.
- Customers and the AI models never see notes or files.

## Approaches

- **Two tables, `CaseNotes` and `CaseFiles` (chosen):** the reason is a note marked as a decision. Files are separate, so the list does not load them.
- The four case tables of the SQL script: they repeat what `FraudAlerts` and `AuditLog` already store.
- Text in `AuditLog.Details`: no files, and it mixes discussion with the log.

## Known limits

- Files are in the database, so many large files would make it big.
- One file per note. No virus scan.
- Decisions made before this feature have no reason.

## What would make it a failure

- A decision without a reason, or a reason for a decision that did not happen.
- A customer can read a note or download a file.
- An uploaded file runs as a page of our site.
