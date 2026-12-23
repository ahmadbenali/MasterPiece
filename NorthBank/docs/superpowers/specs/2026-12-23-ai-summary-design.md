# AI summary of the three opinions (design)

Status: approved by the user (2026-12-23). Planned as an option in decision 006.

## Why
Staff read three opinions and must find the differences themselves. The disagreement between the models is the useful part, so the page should show it first.

## What staff see
On AI assessment and Decision desk, above the opinions:
- A comparison line made by C# from the saved rows: how many models answered, same or different levels, how many of each, lowest and highest score. It shows even when the AI call fails.
- 2-3 sentences written by an LLM: where the models agree, where they differ, what to check. Labelled as written by AI. No score and no advice to approve or reject, because a person decides.

## How it works
- `LlmAssessmentWorker` runs a second step after the opinions: transfers that have all configured opinions and no summary get one extra call. The opinions stay independent, because the summary is made after they are saved and is never sent to them.
- Same transfers as the opinions: Medium or High, on hold or less than 30 minutes old.
- Input: model name, level, score and reasons. Never customer names, accounts, the rule score, case notes or files.
- Writer: `Llm:SummaryModel` in `appsettings.json`, now `openai/gpt-oss-120b`. Empty = no summary.
- A bad, empty or late reply saves nothing and is tried again, at most 3 times, with its own counter.
- Table `AiSummaries`: one row per transfer (text, model, time). Not in `FraudAssessments`, which needs a score and feeds the reports.
- Roles do not change (Admin and Manager).

## Approaches
- Picked: C# line plus one stored AI text.
- C# line only: free, but it cannot explain the reasons.
- A "Summarize" button: fewer calls, but staff wait and it can fail in front of them.

## Known limits
- If one model never answers, only the comparison line shows. Older transfers too.
- The writer is also one of the three judges and may favour its own opinion.
- One more Groq call for each transfer with three opinions.
