Status: accepted (2026-12-22)

## Problem
The customer Profile page saved the name, phone and photo only in the browser, and the password change did nothing.

## Decision
- The customer can change the display name (`Users.DisplayName`), the phone, the photo and the password. The display name is only shown on their own Profile page.
- The full name is read only, because the people they pay see it ("Transfer from ..."). A free change would let a customer pretend to be somebody else.
- The email is read only on this page. Staff can change theirs on Agent settings.
- The photo is a row in `UserPhotos`. The browser cuts it to a 256 x 256 PNG, which also removes hidden data such as the GPS place. The server checks the size and the first bytes, and `/customer/photo` returns only the logged-in customer's own photo.
- The password change uses the same code as staff: the current password is needed, and wrong tries count toward the login limit.

## Rejected
- Photo as a file on disk: it is lost when the Docker container is replaced. `Users.ProfilePhotoUrl` stays unused.

Since decision 013 a new password also logs out every other device.
