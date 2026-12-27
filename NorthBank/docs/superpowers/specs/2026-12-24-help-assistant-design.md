# Help assistant (RAG)

Approved by the user on 2026-12-24. Decision: `../../decisions/021-help-assistant.md`.

## Goal
Answer questions about northBank for customers, agents and managers, on the page where they are. Only questions: Help can never change anything.

## How a question is answered
1. `HelpController.Ask`: login, anti-forgery token, at most 8 questions a minute for each person, and a customer must have a PIN.
2. `HelpPrompt.Hide` removes emails, long numbers and PINs.
3. A suggested question gets its article at once, without AI.
4. `HelpLibrary.Search` finds the 3 best articles for the role. If the match is weak, or the question continues the one before, the model first rewrites it in clear English and the search runs again.
5. English: the model answers from these articles and says which one it used. 0 means "not answered", and Help says so. Arabic: our own Arabic text of the best article.
6. C# adds the page link and, for some articles, live numbers: limits, held transfers, card, account, spending, subscriptions; for staff the open cases and new customers; for managers the fraud limits and agents.

## An article
`audience` (all, customer, staff, manager), `title`, `keywords` (also Arabic), `link`, `facts` (which numbers), `ask` (suggested question), then the text. Customer articles also have the Arabic text after `===`.

## Not included
Saved chats, voice, files, help before login, Arabic texts for staff.

## Tests
`HelpSearchTests`: real questions find the right article, a role never finds articles of another role, every link exists. `HelpServiceTests`: own numbers only, the limit is exactly what a transfer accepts, no AI, wrong AI replies, and no row of the database changes.
