Status: accepted (2026-12-23)

## Problem
The bank saved who decided a held transfer, but not why. Staff had no place to share what they learned about a case.

## Decision
- Table `CaseNotes`: case (alert), staff member, text, and `IsDecision` for the reason of an approve or reject. A filtered unique index allows one decision per case.
- Table `CaseFiles`: at most one file per note, separate so the list does not load the files.
- A reason is required to approve or reject. `FraudReviewService.DecideAsync` saves it in the same database transaction as the money. The one-click buttons on Held transfers became a Decide link.
- Notes cannot be edited or deleted. They can still be added after the decision.
- The server checks the first bytes of a file (PNG, JPG or PDF, up to 5 MB), gives the name the matching ending, and always sends it as a download with `nosniff`.
- Customers and the AI models never see notes or files.

## Rejected
- The tables `FraudCases`, `CaseTimelineEvents`, `CaseEvidence` and `CaseDecisions` of the SQL script: they repeat what `FraudAlerts` and `AuditLog` already store.
- Text in `AuditLog.Details`: no files, and it mixes discussion with the log.

## Known limits
- Files are in the database, so many large files would make it big.
- No virus scan.
- A file above about 28 MB is refused by the web server itself, so staff see an error page instead of our message.
- Decisions made before this feature have no reason.
