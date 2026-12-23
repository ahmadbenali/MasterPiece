# Favorites and transfer PIN

Approved by the user 2026-12-23. Decision: `decisions/019-transfer-pin-and-favorites.md`.

## Why
Sending money to the same friend again meant typing everything again. The customer also wanted a last check before money leaves.

## Favorites
- `Beneficiaries.IsFavorite`. The Transfer page has "Quick send" (favorites) and "People you sent money to" with a star for each.
- A click on a favorite fills in name, bank, account and last category. The customer types only the amount.
- Only a person the customer already sent money to can be starred. Subscription companies are not listed.

## PIN
- Four numbers, saved as a hash in `Customers.PinHash`.
- A customer without a PIN can open only `/customer/createpin`. This includes customers from before this feature.
- Sending: Details, Review, PIN, Send. The server checks the PIN before `SendAsync`.
- 5 wrong tries block sending for 15 minutes. The login still works.
- Change it on the Security page with the current password. This is also the way back for a forgotten PIN.

## Approaches
- Check in `PinService`, called by the Transfer action (chosen).
- Check inside `SendAsync`: breaks subscription payments, which have nobody to type a PIN.
- Check in JavaScript only: can be skipped.

## Not included
Nicknames, PIN by email, a PIN for staff, a PIN when subscribing.
