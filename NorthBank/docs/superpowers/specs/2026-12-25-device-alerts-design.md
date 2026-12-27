# Device alerts

Status: approved by the user and built (2026-12-25). Decision: `../../decisions/023-device-alerts.md`. Google sign-in is a separate feature, after this one.

## Why
If somebody else logs in to a customer's account, the customer should know at once and be able to stop it. Today the logins are listed on Security, but nobody tells the customer to look there.

## What the customer sees
1. **A notification for every login**, on the bell: "New login: Chrome on Windows. If this was not you, log it out and change your password." It opens Security.
2. **A popup on every other device that is logged in**, within about 10 seconds:

```
+--------------------------------------+
|  Is this you?                        |
|  Another device is logged in to      |
|  your account.                       |
|                                      |
|  Safari on iPhone                    |
|  Logged in 25 Dec, 14:05 UTC         |
|                                      |
|  [Yes, it's me]  [No, log it out]    |
+--------------------------------------+
```

- **Both devices ask.** The new device also asks about the older one that is still open. The server cannot know which one is the owner, and this is how the owner sees a thief who logged in first.
- **Yes** closes the popup. This device does not ask about that login again.
- **No** ends that login at once and opens the password change on Profile. A new password logs out every other device (this already works).
- **No other device was open?** At the next login, the popup asks about every login that is still open. For a login that is already closed, the notification stays on the bell.
- The device that was logged out goes to the login page within about 10 seconds.

## How it works
- `LoginSessions` gets one new column, `ReviewedUpTo`: the newest login this device already answered about. One migration.
- `AuthService.LoginAsync` saves the notification in the same `SaveChanges` as the login, only when the role is Customer: staff use the same method, and the link opens a customer page.
- `SecurityService` finds the oldest login to ask about: same customer, not this login, still open, active in the last 30 minutes, and newer than `ReviewedUpTo`.
- `CustomerController` gets two actions: a GET that returns that login (or nothing), and a POST with the anti-forgery token for the answer. The customer and the current login come from the cookie, never from the request. The login in the answer must belong to this customer and must not be the current one. `ReviewedUpTo` only moves forward.
- `device-alerts.js` asks the server every 10 seconds while the page is visible, and at once when the person comes back to the tab. `BodyRoleTagHelper` adds it to customer pages, except the page that creates the PIN. The script waits while another popup is open (transfer PIN, password), closes its popup when another tab already answered, and goes to the login page when this login was ended.
- The password change is a popup on Profile that only a button opens. The Profile page and its script get a link that opens it directly.
- The check must not count as activity, and both effects happen before the controller runs. So `Program.cs` sets `ShouldRenew = false` in `OnCheckSlidingExpiration` for this address, and `IsActiveAsync` gets an option that does not write `LastSeenAt`. It still refuses an ended login.

## Rules that keep it safe
- **An answer counts only for the device that gave it.** A thief who logs in twice cannot press "Yes" for the owner: the owner's devices still ask.
- **Checking for alerts is not activity.** The 10-second check must not renew the cookie or change `LastSeenAt`. Without this rule, an open tab would never log out after 30 quiet minutes.
- Only a login of the same customer can be ended.
- The device name is shown as text, never as HTML, because it comes from the browser.

## Approaches
| Way | Good | Bad |
|---|---|---|
| **Ask every 10 seconds (chosen)** | small, no new package, works through Tailscale and Docker | up to 10 seconds late, some extra small requests |
| SignalR (a connection that stays open) | instant | more code and more to learn, for 10 seconds |
| Only when a page opens | almost no code | an open page never shows the alert |

## Not included
- A "primary" device: every open device is asked, so losing one device is not a problem (decision 013).
- Place and IP address (decision 013).
- Email or SMS: there is no sender.
- Messages on a locked phone or with the browser closed. The popup needs an open northBank page.
- Staff: they have no Security page. Their logins are on their profile.

## Known limits
- The device name is what the browser says, so it is only a hint.
- The popup does not stop a login; it helps to end it fast. The transfer PIN still protects the money.
- Closing the browser without logging out leaves that login open for up to 30 minutes, so the popup can ask about the customer's own old login. The device name and the time help to recognize it. The same can happen after the automatic logout: the old cookie can end some minutes before the login stops counting as open.
- A thief who opens the bell marks the message as read for everybody. It stays in the list, and Security still shows the login.
- A thief who knows the password can also log the owner out, or change the password first. Then the owner must contact the bank.

## Tests
- Unit: a login writes one notification, a wrong password or a staff login writes none; the popup finds only open logins of the same customer; "Yes" from one device does not answer for another; "No" ends only that login; the check does not change `LastSeenAt` and refuses an ended login.
- By hand: Chrome and Edge on one PC, then the PC and the iPhone with Tailscale. Leave a tab open for more than 30 minutes: it must be logged out.

## Also to update
- Help articles `customer-devices.md` and `customer-notifications.md`, then `HelpSearchTests`.
- Decision note 023, `auth-notes.md` and `STATUS.md`.
- The migration is applied to the real database the next time the app starts in Development.
