# Contact form, staff inbox and a fuller homepage

Approved by the user and built on 2026-12-25. Decision: `decisions/024-contact-inbox.md`.

## Why
The public homepage has no way to contact the bank, and it does not explain the main idea of the project. Some of its text describes another company. A visitor, for example an examiner, should understand what northBank does, and be able to write to the staff.

## Homepage
New order of the sections, with new or changed ones in bold:

```
Hero > Rates > Fraud detection > **How fraud review works** > Security
> **About** > Mission > **FAQ** > **Contact** > Footer
```

- **Menu:** About and Contact links, on desktop and on a phone.
- **How fraud review works**, 3 steps:
  1. Rules score every transfer before money moves.
  2. A high-risk transfer waits. Three AI models give their opinion on every medium-risk and high-risk transfer.
  3. A person makes the final decision on a held transfer. If it is refused, the money goes back to the sender.
- **About:** the four cards stay. One new paragraph: "northBank is the Orange Coding Academy master piece of Ahmad Ben Ali. It shows how a bank can stop risky transfers with clear rules and several AI models, while a person always makes the final decision."
- **FAQ:** native `<details>`, so no JavaScript. The answers come from the articles in `Help`:
  1. Why is my transfer on hold?
  2. Can I cancel a transfer?
  3. Does a transfer cost anything? ($0.00)
  4. I lost my card. What should I do?
  5. Why can I not log in after I sign up? (staff approve new customers first)
  6. Is northBank a real bank? (no, it is a student project)

### Text that is not true today

| Now | Change |
|---|---|
| 4 links to wise.com | Links to sections of this page |
| "18.9 million customers" | Removed |
| "140 countries", "40+ currencies" | Transfers in US dollars, to a northBank account or another bank |
| "70% arrive in 20 seconds", "truly instant", "24/7 support" | "To a northBank account the money arrives at once, unless it is held for a check" |
| "Two-step verification" | A PIN for every transfer, and a question on your other devices when somebody logs in |
| "Millions of daily checks" | Every transfer gets a risk score |
| Discount over 25,000 USD | Note removed: the daily limit is $2,500. The card stays with new text about held transfers |
| Currency calculator with a fee | Stays, because it is the main visual, with the label "Example only" and a $0.00 fee. Its "Send money" button only opens a box that says "static frontend showcase"; now it goes to the login page |
| "Interactive frontend preview" in About and the footer, "frontend recreation" in the page description | "Student project. No real money is moved." |

The hero title, the rate section and the mission section also speak about international transfers. They get the same check while the text is written.

## Contact form
Section `#contact`: name, email, subject, message (up to 1,000 characters). A note says: never send your password, PIN or card number.

- `POST /home/contact` with the security token. JavaScript sends it and shows the answer in place, so nobody loses their text after an error.
- The server checks every field again. `ContactFormDto` is the only thing the form can fill.
- Spam: 3 tries in 10 minutes for each IP address (a try with a mistake counts too), with a friendly message after that. A hidden field catches simple bots: they see "sent", but nothing is saved.
- Only visitors see the form, because `HomeController.Index` sends a logged-in user to their own home page.

## Staff inbox
`/admin/messages`, for Admin and Manager.

```
New (2)
  Sara K. <sara@...>   25 Dec 2026, 10:42
  Cannot log in
  I signed up yesterday and ...
  [Reply by email]  [Mark handled]

Handled (latest 50)
  Omar T. ... handled by Test Admin, 25 Dec 2026, 11:03
```

- New messages: oldest first. Times are UTC, like the other staff pages.
- "Reply by email" opens the staff member's own email program (`mailto:`), because the app cannot send email.
- "Mark handled" is one conditional UPDATE (`HandledAt` is still null). If two people press it, the second one reads "This message was already handled." It writes an `AuditLog` row.
- The menu gets a "Messages" link with the number of new messages. The number is a new field in `MenuCountsDto`. The link is added to the 19 views that hold a copy of the menu.
- No bell message: one visitor's message would write a row for every staff member.

### Parts
- Table `ContactMessages`: `ContactMessageId`, `Name`, `Email`, `Subject`, `Text`, `CreatedAt`, `HandledAt`, `HandledByUserId`. Migration `AddContactMessages`.
- `ContactMessage`, `ContactMessageConfiguration`, `IContactService`, `ContactService` (`SendAsync`, `GetAsync`, `MarkHandledAsync`), `ContactFormDto`, `ContactMessageDto`.
- Actions in `HomeController` and `AdminController`, `Views/Admin/Messages.cshtml`, a second rate limit policy in `Program.cs`.
- `Help/staff-messages.md`, so the Help assistant knows the page.

## Approaches
- **Shared inbox (chosen):** any staff member handles any message. Simple. Two people could answer the same message before one of them marks it.
- Inbox with an owner: no double answers, but it repeats most of Case management.
- Bell only: no new table, but nobody knows if a message was answered.

## Tests
- Saving a message, and refusing empty, too long or wrong fields.
- The hidden field saves nothing.
- Two people mark the same message: only the first one counts.
- The menu number equals the new messages on the page.
- In a browser: the form, the "too many messages" answer, the staff page in both themes, and the homepage at phone width.

## Known limits
- Behind Docker or a proxy, all visitors can have the same IP address and share one limit. The app does not trust `X-Forwarded-For`, because anyone can write it.
- The bank does not check that the email address belongs to the visitor.

## Not included
Sending email from the app, CAPTCHA, attachments, deleting messages, replies inside the app, Arabic homepage, a map or a phone number.

## How we build it
In a scratch copy of the current files first, with a throwaway database. Then the user types the code step by step, or tells Claude to put it in the project. Nothing is committed until the user asks.
