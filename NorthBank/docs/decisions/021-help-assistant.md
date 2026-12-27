Status: accepted (2026-12-24)

## Problem
Customers, agents and managers need to understand the system: why a transfer is on hold, what a risk factor means, how to change a limit. Help must never do anything in the bank.

## Decision
- RAG: search our own articles (`Help/*.md`, inside the program, not in `wwwroot`), then let a model answer only from them.
- The role from the cookie decides which articles are searched, before the search. A customer can never reach the fraud rules.
- The search is keyword search (BM25) in C#. Groq has no embedding model, and 35 short articles do not need a vector database.
- The model is `openai/gpt-oss-20b` on Groq (`Llm:HelpModel`), a smaller one that the fraud checks do not use.
- The model gets no tools and no data from the database. It returns a text and an article number; C# adds the link and the person's own numbers.
- Arabic answers are texts that we wrote, not the model. In tests it told a customer with an active account that the account was suspended, and it answered "my card was stolen" with "add a card". For Arabic it only helps to search.
- Without the AI (limit reached, no key, error) Help shows the best article. When the match is weak it shows links to the nearest articles and does not guess.
- Emails, long numbers and PINs are hidden before a question goes to Groq. Questions are not saved or logged.

## Rejected
- A local model (Ollama): the user chose Groq.
- Tools for the model ("freeze my card"): a wrong or tricked answer could then change something.

## Known limits
- The free Groq plan showed 10 requests a minute and 100 a day for this model on 2026-12-24, for all users together. One question uses 1 or 2. Suggested questions use none, and an answer is kept for 12 hours.
- Names typed in a question are not hidden. The panel warns about it.
- The staff articles have no Arabic text, so an Arabic question from staff gets the English article.
- An AI answer can still be wrong. It shows which article it came from.
