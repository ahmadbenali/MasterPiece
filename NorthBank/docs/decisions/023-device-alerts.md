Status: accepted (2026-12-25)

## Problem
Security listed the logins, but nobody told the customer that a new device logged in.

## Decision
- Every customer login writes a notification, and every other open device asks "Is this you?".
- All open devices ask, not one "primary" device. The new device asks about the older one too: the server cannot know who the owner is.
- "Yes, it's me" is saved only on the login that said it, so a thief cannot answer for the owner.
- "No, log it out" ends that login and opens the password change.
- The page asks the server every 10 seconds. This check does not count as activity, so a quiet login still ends after 30 minutes.

## Rejected
- SignalR: instant, but more code to save 10 seconds.
- A primary device (see decision 013), place, IP address, email and SMS.

## Known limits
- The popup needs an open northBank page. The device name is only a hint.
- A browser closed without logout counts as open for up to 30 minutes, so the popup can ask about the customer's own old login. The same can happen after the automatic logout: the old cookie can end some minutes before the login stops counting as open.
- A thief who opens the bell marks the message as read. It stays in the list and on Security.
- A thief who knows the password can change it first. Then the owner must contact the bank.
