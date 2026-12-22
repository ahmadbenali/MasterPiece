# NorthBank

Online banking app with Multi LLM fraud detection. My Orange Coding Academy master piece.
Stack: ASP.NET Core 10 MVC, Razor views, EF Core, SQL Server, cookie authentication.

## How to work with me
- I'm a junior developer and I'm building this to learn.
- Be clear. Do not use all the time advanced terms, use it when it needed to know it and explain it to me.
- Use B1-B2 English. If you use an advanced word, translate it to Arabic.
- Show the code, explain it in simple English, and I will type it in. Don't edit my source files unless I ask.
- Explain using this approach **Why → How → What** (Simon Sinek's "Golden Circle") is the order of reasons first, then method, then the concrete details.
- One small step at a time. End each step with how to test it, then wait for my result.
- Test code in a separate copy with a throwaway database, never in my project or my database.
- Ask before deciding where users land or which roles can open a page.
- Commit only when I ask, and only the files for that task.

## Where things are
- Notes (Obsidian vault): `NorthBank/docs`
  - Read `architecture.md` before adding a class or folder.
  - Read `decisions/` before proposing a different approach. Don't reopen a decision unless I ask.
  - Read `notes/auth-notes.md` before changing auth.

## Commands
- Build: `dotnet build NorthBank/src/NorthBank.Web`
- Run: `dotnet run --project NorthBank/src/NorthBank.Web --launch-profile https`

## Rules

- Thin controllers: logic goes in `Services/`, behind an interface, registered in `Program.cs`.
- Forms use DTOs from `DTOs/`, never entities.
- No repository pattern. EF Core already is one.
- Use primary constructors for dependency injection.
- Cookie authentication only. JWT was considered and dropped.
- Do unit test after any changes in code
## Don't



## Advisor 

- ask the advisor to review Or check this with the advisor before you finish. used for design choices and money or security code

## Security
- The server decides the role. Never trust a role, user id or price sent by the browser.
- Every new controller needs `[Authorize(Roles = "...")]`. Use `[AllowAnonymous]` on single actions only.
- Every POST form needs `[ValidateAntiForgeryToken]`.
- Customers can only see and change their own accounts.
- Money changes happen in one database transaction, with a `Transactions` row.
- Never commit secrets.

## Always

- Update the Status.md to keep track where we are and what should do next
- After a finished feature, update the notes in `NorthBank/docs`.

## Notes
- 2FA is designed but parked. Don't build it unless I ask.