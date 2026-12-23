Status: accepted (2026-12-23)

## Problem
Staff read three AI opinions and had to find the differences themselves. Decision 006 left a summarizer as an option.

## Decision
- C# writes the comparison line from the saved opinions: how many models answered, their levels, lowest and highest score. It shows even when the AI call fails, and a missing answer never looks like agreement.
- After all configured models have answered, `LlmAssessmentWorker` makes one more call (`Llm:SummaryModel`, now `openai/gpt-oss-120b`) for 2-3 sentences. It gets only model names, levels, scores and reasons.
- The text is stored once per transfer in `AiSummaries` and shown on AI assessment and Decision desk, labelled as written by AI.
- The opinions stay independent: the summary runs after they are saved and is never sent to them. It has its own tries.

## Rejected
- A row in `FraudAssessments`: it needs a score and would count as a fourth model in Reports.
- C# line only: it cannot explain the reasons.
- A "Summarize" button: staff wait, and it can fail in front of them.

## Known limits
- "Never advise to approve or reject" is only an instruction to the model; the code does not check it.
- The writer is also one of the three judges and may favour its own opinion.
- If one model never answers, or the transfer is not on hold and older than 30 minutes, there is only the comparison line.
