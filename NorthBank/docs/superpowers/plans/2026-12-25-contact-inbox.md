# Contact form, staff inbox and homepage Implementation Plan

**Goal:** Visitors write to the bank from the homepage, staff read and handle the messages on `/admin/messages`, and the homepage explains the project with true text.

**Architecture:** A new `ContactService` behind `IContactService` saves and reads `ContactMessages`. `HomeController` receives the form as a `fetch` call and answers with JSON. `AdminController` shows the inbox. The homepage gets static sections in Razor and CSS.

**Tech Stack:** ASP.NET Core 10 MVC, EF Core, SQL Server, xUnit. No new package.

**Spec:** `docs/superpowers/specs/2026-12-25-contact-inbox-design.md`

**How:** done 2026-12-25. Claude built and tested it in a separate copy, then added it to the project at the user's request.

## Global Constraints

- Only `Admin` and `Manager` open the inbox. The staff id comes from the cookie.
- Name 150, email 255, subject 150 and message 1,000 characters at most. All are required.
- 3 messages in 10 minutes for each IP address.
- Every POST has the security token.
- Commit only when the user asks.

## Review Focus

- A message with many new lines, exactly 1,000 characters in the browser: accepted (step 2).
- Two staff members mark the same message: the second one reads "This message was already handled." (step 2).
- An email address with `?` or `&` in it: the reply link gets no extra fields (step 3).
- HTML in a message: shown as text (step 3).
- An error or the message limit: the visitor keeps the text they typed (step 4).

Each step builds and can be tested alone.

## Step 1: the table

- [x] `Models/ContactMessage.cs` (`MaxLength` = 1000), `Data/Configurations/ContactMessageConfiguration.cs`, a `DbSet` in `NorthBankDbContext`.
- [x] Migration: `dotnet ef migrations add AddContactMessages`. Expected: one new table with two indexes, and no change to another table.

## Step 2: the service

- [x] `DTOs/ContactDto.cs`: `ContactFormDto` (`Name`, `Email`, `Subject`, `Message`, and `Code`, the hidden field), `ContactMessageDto` with `ReplyLink`, `ContactInboxDto(New, Handled)`.
- [x] `Services/IContactService.cs`: `Task SendAsync(ContactFormDto dto)`, `Task<ContactInboxDto> GetAsync()`, `Task<string?> MarkHandledAsync(long id, int staffUserId, string staffRole)` (null = done).
- [x] `Services/ContactService.cs`, registered in `Program.cs`. The log row: `Action` = `HandleMessage`, `EntityType` = `ContactMessage`.
- [x] `ContactTests.cs`, without the menu test.

## Step 3: the staff page

- [x] `AdminController`: `Messages` (GET), `HandleMessage(long id)` (POST), and the tests that create an `AdminController`.
- [x] `Views/Admin/Messages.cshtml` and its CSS.
- [x] `MenuCountsDto.Messages`, the "Messages" link in 19 views, the icon in `admin-shell.js`, the menu test.
- [x] `Help/staff-messages.md`, with a question in `HelpSearchTests`.

## Step 4: the contact form

- [x] `HomeController.Contact` (POST): JSON `{ error }`, null = saved. The test in `LogoutTests` that creates a `HomeController`.
- [x] Rate limit policy `contact` in `Program.cs`, by IP address. Every try counts, also one with a mistake.
- [x] Section `#contact`, the send code in `home.js`, the look in `home.css`.

## Step 5: the homepage

- [x] "How fraud review works", the About paragraph, the FAQ, the menu links on desktop and phone.
- [x] The true text from the table of the spec. The third hero card stays with new text, because the layout needs three cards. The example fee is $0.00.

## After the last step

- [x] All tests pass. Decision `024-contact-inbox.md`, `STATUS.md`, the brief, and the graphify graph.
