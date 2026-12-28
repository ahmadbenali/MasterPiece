# Audit log page: design

Approved by the user on 2026-12-28 ("Yes, you build it").

## Goal

The manager answers "who did this, when, and why?" for every logged staff action, not only the newest 20.

## Approaches

1. **An own page and service, filtered in the database (chosen).** It works with thousands of rows and follows the pattern of the customer's History page.
2. A longer table on Reports. Rejected: agents can open Reports too, and the page is already long.
3. Load everything and filter in JavaScript. Rejected: slow as the log grows.

## The page: `/manager/audit`, Manager only

- Filters: staff member, action, from and to (UTC days, both included). 25 rows a page, newest first.
- Columns: time, staff member and role, action, on what, details.
- "On" links a transfer to Investigation, and a customer or an account to the customer's page.

## Decisions by Claude, shown to the user before the approval

- Only staff actions. The customers' own changes (PIN, limits, card) are in the same table and are left out. Reports showed them under "Latest staff actions" by mistake; that is fixed too.
- Read only. Suspended and deleted agents stay in the staff filter, because their history matters.
- The reason of a transfer decision is a case note, one click away on Investigation.
- `IpAddress` is never filled, so it is not shown.

## Not included

CSV export. Known limit, found after the approval: staff changes to their own details, email or password write no `AuditLog` row, so the page cannot show them. Taking, releasing and assigning a case, and case notes, were not logged either; the user asked for that on the same day, and `CaseService` logs them now. The text of a note stays in the case; the log has only the file name. No new table and no migration.

## Plan

1. `IAuditService.GetAsync(AuditFilterDto)` with tests: every filter, pages, no customer actions, names of customers and agents.
2. `ManagerController.Audit`, `Views/Manager/Audit.cshtml`, the menu link in `admin-shell.js`, the Reports fix.
3. Help article, `STATUS.md`, all tests, click-through as manager and agent. No commit until the user asks.
