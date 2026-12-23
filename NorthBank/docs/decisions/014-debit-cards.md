Status: accepted (2026-12-22)

## Problem
The Overview page showed one invented card, and the Freeze button changed only the page.

## Decision
- Every account has one debit card (`Cards`). Sign-up creates it. In Development, the app gives a card to older accounts when it starts.
- Only the last 4 digits exist. There is no full card number to steal.
- Freezing works at once and needs no password, because it only makes the card safer. Unfreezing and changing the settings need the password.
- The customer chooses online payments, contactless payments and a daily limit up to $2,500. Each change is an `AuditLog` row.

## Rejected
- An admin approves the freeze (`FreezeRequests`): a thief does not wait for an approval.
- A demo shop for card payments: chosen for later by the user.

## Known limit
There are no card payments yet, so the status and the settings block nothing. The code for card payments must check the status, the expiry date, online or contactless, and the daily limit.
