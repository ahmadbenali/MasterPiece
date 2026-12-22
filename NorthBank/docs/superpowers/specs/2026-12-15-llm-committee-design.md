# Piece 3: three LLM opinions on risky transfers (design)

Status: draft for the user's review (2026-12-15). Hosting is already decided: `decisions/006-llm-hosting.md` (Groq, three families, independent committee).

## Why
A person who decides a held transfer sees only the rule score. Three independent LLM opinions give a second view, and disagreement between them is useful.

## What the user sees
On `/admin/held`, under each held transfer's rule score: one line per model with its level, score and short reasons. A model that gave no opinion shows nothing, never "safe". The LLMs change no money and no status. A person still decides.

## How it works
- Which transfers: every transfer whose rule assessment (ModelId 1) is Medium or High. Low transfers are never sent to an LLM.
- When: after the transfer is committed. A background worker (`BackgroundService`) wakes every 5 seconds, finds such transfers from the last 30 minutes (or still `OnHold`) that miss an opinion, and asks only the models that are missing. `TransferService` never calls an LLM; its only change is saving the raw numbers (`Features`).
- Input (raw numbers only, changed 2026-12-15 after the first real run, see decision 008): the `RiskFacts` that `TransferService` saves as JSON in `FraudAssessments.Features` on the Rules row (amount, earlier transfers and average, new recipient, transfers in the last 10 minutes, daily total and limit, wrong passwords, other customers with the same new recipient). NOT the rule score, level or factors: models that saw them just repeated them. Never names, account numbers, IBANs or text typed by the customer. Rule assessments without `Features` (older transfers) are skipped.
- Call: OpenAI-compatible `POST {BaseUrl}/chat/completions`, `response_format: json_object`, `temperature: 0`, one call per model, the three run at the same time (`Task.WhenAll`). Base URL, key and model names are config.
- Reply must be JSON `{"score": 0..1, "level": "Low|Medium|High|Critical", "reasons": ["..."]}`. Anything else (bad JSON, score outside 0..1, unknown level, empty, HTTP error, 429, timeout) = no opinion: nothing is saved and the model is asked again on a later tick, at most 3 tries per transfer and model, at least 60 seconds apart (`RetryGapSeconds`, so a 429 can clear; counted in memory, a restart resets it).
- Saved as a `FraudAssessments` row (ModelId 2, 3 or 4) with `Reasoning` = reasons joined by "; " (each reason cut to 150 characters, at most 5). The unique index (TransactionId, ModelId) stops duplicates.
- Models (FraudModels rows seeded by a migration, Kind `LLM`, Provider `Groq`): 2 `allam-2-7b` (SDAIA; Llama is no longer on Groq, user chose ALLaM), 3 `openai/gpt-oss-120b`, 4 `qwen/qwen3.8-27b` (both ids verified on Groq 2026-12-15).
- Key: `dotnet user-secrets set "Llm:ApiKey" ...`. No key = the worker does nothing and the app still starts.

## Not in this piece
Summarizer call, combined LLM score in `FraudAlerts`, Admin/Assessment page, "Was this you?", a fourth fraud-fine-tune model, metrics (`ModelPerformance`).
