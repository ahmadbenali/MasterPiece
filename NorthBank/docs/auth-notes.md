# NorthBank auth: what we built and why

Written 2026-11-24 from the "Auth and JWT in Northbank" conversation and its side conversation, checked against the code on that date.

## Decisions

- **Old project:** BankManagement is Spring Boot, a Node/Express login service and React. Node issued a 24h JWT (only claim: `sub` = username), Spring checked it in a `OncePerRequestFilter`, and React kept it in `localStorage`. It had no roles, refresh token or logout.
- **JWT was considered, then dropped.** The first plan was a JWT in an HttpOnly cookie. The user switched to cookie authentication before any JWT code was added, so NorthBank has no JWT package, key or `JwtService`.
- **Why cookie authentication:** NorthBank is MVC with Razor views. The browser loads pages directly and sends cookies automatically, but never `localStorage`. ASP.NET encrypts the ticket, so there is no signing key to manage.
- **Code first (since 2026-12-05, decision 005):** C# classes and `Data/Configurations` define the schema, EF migrations change it. Old rule was: SQL script is the source of truth, no migrations, because a migration would create only the mapped tables and lose the `CHECK` constraints.

## What is built (all tested by the user)

| Step | What it does | Where |
|---|---|---|
| 1 | Maps the `Users` table | `Models/User.cs`, `Data/NorthBankDbContext.cs` |
| 2 | Hashes passwords with `PasswordHasher`, seeds 3 test users in Development | `Program.cs` |
| 3 | Turns on cookie authentication (30 min sliding, HttpOnly, HTTPS only, `NorthBank.Auth`) | `Program.cs` |
| 4 | Login: checks the form, calls `AuthService.LoginAsync`, creates the cookie, allows only local return URLs | `AccountController.Login`, `Services/AuthService.cs`, `Views/Account/Login.cshtml`, `wwwroot/js/signin.js` |
| 5 | Role protection, access denied, logout | `[Authorize(Roles = ...)]`, `AccountController.AccessDenied`, `AccountController.LogoutPost`, `BodyRoleTagHelper` (adds the logout form to every logged-in page), `wwwroot/js/workspace.js` |
| 6 | Wrong-password limit: 5 failed tries per account in 15 minutes. The try is saved as failed first and then counted, so simultaneous tries cannot skip it | `AuthService.LoginAsync`, `Models/LoginSession.cs` |
| 7 | Patterns: DTOs, service layer behind an interface, dependency injection. No repository pattern, because EF Core already is one | `DTOs/`, `Services/` |
| 8 | Sign-up: a `Users` row and a `Customers` row in one transaction, role fixed to Customer, duplicate email refused by the SQL UNIQUE rule. Since 2026-12-23 the user starts as Pending and staff must approve them before the first login (decision 020) | `AuthService.RegisterAsync`, `AccountController.Register`, `Models/Customer.cs` |
| 9 | Manager pages: the server checks the role for `/admin/rules`; a TagHelper writes `data-role` on every `<body>` so scripts show the right menu links | `TagHelpers/BodyRoleTagHelper.cs`, `AdminController.Rules`, `wwwroot/js/admin-shell.js` |

Roles: `CustomerController` = Customer, `AdminController` = Admin or Manager (its `Login` is `[AllowAnonymous]`, its `Rules` is Manager only), `ManagerController` = Manager. After login each role goes to its own home: the role name is the controller name.

Flow: login form -> check hash -> `SignInAsync` creates the cookie. Every page -> `UseAuthentication` (who are you?) -> `UseAuthorization` (are you allowed?). Logout -> POST with a security token -> the `LoginSessions` row ends -> `SignOutAsync` deletes the cookie -> `/account/loggedout`.

## Problems we fixed

- **App crashed at startup:** the `NorthBank` database did not exist. Fix: run `database/NorthBank.sql`.
- **"The service collection cannot be modified because it is read-only":** `AddAuthentication` was after `builder.Build()`. Rule: `builder.Services.Add...` before `Build()`, `app.Use...` after it.
- **Cookie stayed after logout:** the Log out button had two click handlers, so the jump to `/account/login` cancelled `/account/logout`. Fix: keep one handler in `workspace.js`.
- **Another site could log a user out (CSRF, fixed 2026-12-23):** logout was a GET link, and the browser sends the cookie when a user follows a link from another site. Fix: logout is a POST with an anti-forgery token; GET `/account/logout` only goes to the home page. `[Authorize]` runs before the token check, so an ended session goes to the login page, not to a 400 error. Known limit: after a change of user in another tab, an old tab gets a 400 until it is refreshed.
- **The logo seemed to log the user out (fixed 2026-12-23):** the public home page and the login page never checked the login, so they always showed "Log in". Fix: `HomeController.Index` and GET `Login` send a logged-in user to their own home page (the user chose this). To change user, log out first.
- **Manager page was blank:** it reloaded forever. `manager-access.js` sent `/manager` to `/admin`, and the server sent the manager back. Fix: delete `manager-access.js`; the server checks the role.
- **Preview pages put the password in the URL:** `signin.js` is shared with two preview pages. Fix: only forms with `method="post"` are sent.

## Parked

**2FA (2026-11-24):** designed and tested in a separate copy, not in the code. A 6-digit email code after the password, a short "pending" cookie, 3 tries per code, 5 minutes, and an `ICodeSender` that prints the code in Development. Parked by the user to build the core idea first.

**Wrong-password limit, known limits:** an account can be locked on purpose by someone who knows its email, and one password tried on many accounts is not blocked.

## Device alerts (2026-12-25)

- `GET /customer/otherlogin` runs every 10 seconds on an open customer page. It must not keep the login alive: `OnCheckSlidingExpiration` does not renew the cookie for it, and `IsActiveAsync(isActivity: false)` does not change `LastSeenAt`. Another automatic request needs the same rule.
- The answer "it's me" is saved on the login that gave it (`LoginSessions.ReviewedUpTo`), never for the whole customer.

## Not built

- 2FA (parked), forgot password, email verification, a limit per IP address.
- `/account/customerlogin` and `/admin/login` are still preview pages.
- Page content is still sample data.
- Next: accounts and transfers, then fraud detection. See `docs/superpowers/specs/2026-11-24-transfers-design.md`.

## Concepts learned

- **HTTP is stateless:** every request must carry proof of who you are.
- **Cookie vs localStorage:** the server sets a cookie (`Set-Cookie`) and the browser sends it back in the `Cookie` header. `localStorage` is filled by JavaScript and never sent automatically.
- **HttpOnly:** the cookie travels with requests but JavaScript cannot read it.
- **JWT:** header, payload, signature. The payload is readable by anyone; the secret key signs it.
- **Password hashing:** store a salted hash, never the password.
- **Claims:** facts inside the cookie; `[Authorize(Roles)]` reads the role claim.
- **Authorize and AllowAnonymous:** `[AllowAnonymous]` always overrides `[Authorize]`, so put it on single actions only.
- **DI scope:** controllers get one DbContext per request. Startup code has no request, so it uses `CreateScope()` and `GetRequiredService`.
- **Constructor injection:** primary and classic constructors do the same job; NorthBank uses primary constructors.

## Security reminder

The public BankManagement repo has a hardcoded JWT secret and DB password. Change that password anywhere else it is used. Never commit secrets.
