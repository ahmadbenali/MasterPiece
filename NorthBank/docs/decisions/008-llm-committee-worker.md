Status: accepted (2026-12-15)

## Problem
Three LLMs should give independent opinions on risky transfers without slowing down or risking the transfer itself.

## Decision
- A background worker (`LlmAssessmentWorker`) polls every 5 seconds. It asks the models that have not answered yet about Medium and High transfers that are on hold or less than 30 minutes old. `TransferService` does not call any LLM.
- The models get raw numbers only, saved by `TransferService` in `FraudAssessments.Features` (JSON of `RiskFacts`) on the Rules row: amount, earlier transfers and their average, new recipient yes/no, transfers in the last 10 minutes, daily total and limit, wrong passwords, other customers with the same new recipient. No names, no accounts, and NOT the rule score or factors.
- Why not the rule score: the first real run (2026-12-15) showed all three models copying the rule score (0.70) and its factor names. With raw numbers only they gave 0.50, 0.45 and 0.35.
- A bad, empty, late or rate-limited reply is "no opinion": no row is saved, the model is asked again later, at most 3 tries per transfer and model (counted in memory; a restart resets it). Transfers scored before `Features` existed are skipped.
- Opinions are saved as `FraudAssessments` rows (ModelId 2 `allam-2-7b`, 3 `openai/gpt-oss-120b`, 4 `qwen/qwen3.8-27b`) and shown on `/admin/held`. They never move money or change a status.
- Llama was planned but Groq no longer lists any Meta chat model (checked 2026-12-15), so ModelId 2 is ALLaM by SDAIA (user's choice).

## Rejected
- Calling the LLMs from `TransferService` or from a queue filled by it: more change in money code, and lost work after a restart. Polling the database needs no extra state.
- Sending the rule score as context: the models just repeat it.
