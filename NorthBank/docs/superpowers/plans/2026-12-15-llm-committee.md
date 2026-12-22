# LLM Committee (Piece 3) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** After a Medium or High transfer is saved, three Groq models each give an independent opinion, saved in `FraudAssessments` and shown on `/admin/held`.

**Architecture:** A polling `BackgroundService` calls a scoped `LlmAssessmentService`, which finds transfers missing opinions, asks each missing model through `IFraudLlmClient` (one `HttpClient`, OpenAI-compatible), validates the JSON reply with a pure parser, and saves valid opinions. `TransferService` is not changed. LLMs never move money or change a status.

**Tech Stack:** ASP.NET Core 10, EF Core 10 + SQL Server, `HttpClient`, xUnit (real throwaway SQL Server DB via `DbFixture`), Groq `/openai/v1`.

**Spec:** `docs/superpowers/specs/2026-12-15-llm-committee-design.md`

> **Changed during execution (2026-12-15, decision 008):** `LlmFacts` was replaced by the existing `RiskFacts`, saved as JSON in a new column `FraudAssessments.Features` (migration `AddAssessmentFeatures`, written by `TransferService`), and the prompt shows raw numbers only. `ModelId 2` is `allam-2-7b`. Where the tasks below still say `LlmFacts`, rule score or rule factors in the prompt, this note wins. (hosting: `docs/decisions/006-llm-hosting.md`)

## Global Constraints

- `.cs` files in this repo use CRLF; keep each file's existing line endings (new files: CRLF).
- Primary constructors for dependency injection. Logic in `Services/` behind an interface registered in `Program.cs`. No repository pattern.
- The API key lives only in `dotnet user-secrets` (`Llm:ApiKey`). Never in `appsettings*.json`, tests, docs, chat or git.
- LLM calls never run inside a database transaction and never touch `Accounts` or `Transactions`.
- A bad, empty, late or rate-limited reply is "no opinion": no row is saved. It is never "safe".
- Only features go to the model: no names, account numbers, IBANs or customer-typed text.
- Tests use the throwaway DB from `DbFixture`, never `NorthBank`. Each test uses its own seeded customer and its own destination string.
- Run `dotnet test MasterPiece.sln` from `NorthBank/` after every task (currently 50 pass).
- Commit only when the user asks, and only the files of that task.

## Review Focus

- The model returns HTML or a script tag in `reasons`: stored as text, cut to 150 chars, shown with plain `@` (never `Html.Raw`). Test: parser cut; Held view uses `@`.
- All three models fail or return 429: no rows, transfer and Held page unaffected, at most 3 tries each, no hammering. Test: Task 4.
- No `Llm:ApiKey` set: app starts, worker idles. Test: Task 5.
- A slow call lasts longer than the 5-second tick: no second overlapping run, no duplicate rows. Test: Task 4 (duplicate save ignored) and the worker awaits each pass before the next tick.
- A model answers with `<think>…</think>` or a code fence around the JSON (Qwen, gpt-oss do this): still parsed. Test: Task 1.

---

### Task 1: Options, reply parser, prompt (pure code, no network)

**Files:**
- Create: `src/NorthBank.Web/Services/Llm/LlmOptions.cs`, `LlmOpinion.cs`, `LlmReply.cs`, `LlmPrompt.cs`
- Modify: `src/NorthBank.Web/appsettings.json`
- Test: `tests/NorthBank.Web.Tests/LlmReplyTests.cs`

**Interfaces:**
- Produces:
  - `class LlmOptions { const string Section = "Llm"; string BaseUrl; string ApiKey; int TimeoutSeconds = 20; int PollSeconds = 5; int MaxTries = 3; List<LlmModelOption> Models }`, `class LlmModelOption { int ModelId; string Name }` (a class with settable properties, so the config binder works).
  - `record LlmFacts(decimal Amount, int PriorTransferCount, decimal? AverageAmount, decimal RuleScore, string RuleLevel, IReadOnlyList<string> RuleFactors)`
  - `record LlmOpinion(decimal Score, string Level, string Reasoning)`
  - `static class LlmReply { static LlmOpinion? Parse(string? content) }`
  - `static class LlmPrompt { const string System; static string User(LlmFacts facts) }`

- [ ] **Step 1: Prerequisite, key and model ids (user + Claude).** The user creates a Groq key in the Groq console and runs `dotnet user-secrets set "Llm:ApiKey" "<key>" --project src/NorthBank.Web` themselves. Claude then calls `GET https://api.groq.com/openai/v1/models` with that key (read from user-secrets, never printed) and checks the three ids in the spec exist. If `qwen/qwen3.8-27b` is missing, use `openai/gpt-oss-20b` and update the spec and `decisions/006-llm-hosting.md`. Expected: three ids confirmed.

- [ ] **Step 2: Write failing tests `LlmReplyTests`** (all call `LlmReply.Parse`):
  - `Valid_json_is_parsed`: `{"score":0.8,"level":"High","reasons":["new recipient","big amount"]}` gives `Score 0.8m`, `Level "High"`, `Reasoning "new recipient; big amount"`.
  - `Code_fence_and_think_block_are_ignored`: content `"<think>hmm</think>\n```json\n{...}\n```"` parses the same.
  - `Level_is_case_insensitive`: `"high"` gives `"High"`.
  - `Bad_replies_are_no_opinion` (Theory, each returns null): `null`, `""`, `"not json"`, score `1.5`, score `-0.1`, score as string `"0.8"`, level `"Severe"`, missing `level`, missing `score`.
  - `Reasons_are_cut`: 8 reasons of 300 chars gives at most 5 parts, each at most 150 chars; `<script>x</script>` stays as plain text in `Reasoning`.
  - `Prompt_has_features_only`: `LlmPrompt.User(facts)` contains the amount and each rule factor name, and `LlmPrompt.System` tells the model to answer only with the JSON shape.

- [ ] **Step 3: Run `dotnet test --filter LlmReplyTests`.** Expected: compile FAIL (types missing).

- [ ] **Step 4: Implement the types in the Interfaces block.** `Parse`: strip `<think>…</think>`, take text from first `{` to last `}`, parse with `System.Text.Json` (`JsonDocument`), require number `score` in 0..1 and string `level` in Low/Medium/High/Critical (case-insensitive, returned in canonical case), `reasons` optional array of strings, wrap everything in try/catch returning null. In `appsettings.json` add `"Llm": { "BaseUrl": "https://api.groq.com/openai/v1", "Models": [ {ModelId 2, Name "allam-2-7b"}, {3, "openai/gpt-oss-120b"}, {4, "qwen/qwen3.8-27b"} ] }` (no ApiKey).

- [ ] **Step 5: Run `dotnet test MasterPiece.sln`.** Expected: all pass.

### Task 2: `GroqLlmClient` (HTTP, tested with a fake handler)

**Files:**
- Create: `src/NorthBank.Web/Services/Llm/IFraudLlmClient.cs`, `GroqLlmClient.cs`
- Test: `tests/NorthBank.Web.Tests/GroqLlmClientTests.cs`

**Interfaces:**
- Consumes: `LlmOptions`, `LlmFacts`, `LlmOpinion`, `LlmReply.Parse`, `LlmPrompt`.
- Produces: `interface IFraudLlmClient { Task<LlmOpinion?> AskAsync(string model, LlmFacts facts, CancellationToken ct); }` and `class GroqLlmClient(HttpClient http, IOptions<LlmOptions> options) : IFraudLlmClient`.

- [ ] **Step 1: Write failing tests** with a fake `HttpMessageHandler` that records the request and returns a canned response:
  - `Good_reply_gives_an_opinion`: body `{"choices":[{"message":{"content":"{\"score\":0.7,\"level\":\"High\",\"reasons\":[\"x\"]}"}}]}` gives `Score 0.7m`.
  - `Request_is_correct`: method POST, path ends `/chat/completions`, header `Authorization: Bearer test-key`, JSON body has `model`, `temperature` 0, `response_format.type == "json_object"`, two messages (system, user), and the body does not contain `"Mallory"` or `"GB29"` when the facts hold only numbers and factor names.
  - `No_opinion_cases` (Theory, each returns null and does not throw): HTTP 429, HTTP 500, HTTP 200 with body `"oops"`, HTTP 200 with `choices` empty, handler throws `TaskCanceledException`, handler throws `HttpRequestException`, no `ApiKey` configured (and then no request is sent).

- [ ] **Step 2: Run `dotnet test --filter GroqLlmClientTests`.** Expected: compile FAIL.

- [ ] **Step 3: Implement `AskAsync`.** Build `{model, temperature:0, response_format:{type:"json_object"}, messages:[system,user]}`; set `BaseAddress` and bearer header per call from options (so tests control them); apply `TimeoutSeconds` with a linked `CancellationTokenSource`; return `LlmReply.Parse(choices[0].message.content)`; catch `HttpRequestException`, `TaskCanceledException`, `JsonException` and return null. Never log the key or the reply body.

- [ ] **Step 4: Run `dotnet test MasterPiece.sln`.** Expected: all pass.

### Task 3: Migration `AddLlmModels` (three FraudModels rows)

**Files:**
- Modify: `src/NorthBank.Web/Data/Configurations/FraudModelConfiguration.cs` (add 3 `HasData` rows)
- Create: migration via `dotnet ef migrations add AddLlmModels --project src/NorthBank.Web`
- Modify: `tests/NorthBank.Web.Tests/NorthBank.Web.Tests.csproj` (link `appsettings.json` of the web project into the test output as `web-appsettings.json`)
- Test: `tests/NorthBank.Web.Tests/LlmModelsSeedTests.cs`

**Interfaces:**
- Produces: `FraudModels` rows `(2,"allam-2-7b","1","LLM","Groq")`, `(3,"openai/gpt-oss-120b","1","LLM","Groq")`, `(4,"qwen/qwen3.8-27b","1","LLM","Groq")`, all active.

- [ ] **Step 1: Write failing test `Every_configured_model_exists_in_the_database`.** Read `web-appsettings.json` with `ConfigurationBuilder`, bind `Llm` to `LlmOptions`, migrate a `DbFixture` DB, and assert each configured `(ModelId, Name)` is a `FraudModels` row with `ModelKind == "LLM"`. Also assert exactly 4 rows exist (Rules + 3).
- [ ] **Step 2: Run it.** Expected: FAIL (no rows).
- [ ] **Step 3: Add the seed rows and the migration.** Review the generated migration: it must only insert 3 rows (no table changes). `Down()` deletes them.
- [ ] **Step 4: Run `dotnet test MasterPiece.sln`.** Expected: all pass. Then the user applies the migration to the real database (`dotnet ef database update`) only after the user says yes.

### Task 4: `LlmAssessmentService` (finds work, asks models, saves opinions)

**Files:**
- Create: `src/NorthBank.Web/Services/Llm/ILlmAssessmentService.cs`, `LlmAssessmentService.cs`
- Test: `tests/NorthBank.Web.Tests/LlmAssessmentServiceTests.cs`

**Interfaces:**
- Consumes: `NorthBankDbContext`, `IFraudLlmClient`, `IOptions<LlmOptions>`.
- Produces: `interface ILlmAssessmentService { Task<int> AssessPendingAsync(CancellationToken ct); }` (returns how many opinions were saved) and `class LlmAssessmentService(NorthBankDbContext db, IFraudLlmClient client, IOptions<LlmOptions> options)`. The in-memory try counter must live in a singleton (`LlmTryCounter` with `bool CanTry(long transactionId, int modelId, int max)` and `void Record(...)`), registered as a singleton and passed to the service constructor.

- [ ] **Step 1: Write failing tests.** Helper: seed a customer, add a `Transfer` debit row, a Rules assessment (ModelId 1) with a chosen level and factors (use `TransferService` is NOT needed). Fake `IFraudLlmClient` returns a canned opinion per model name and counts calls.
  - `Medium_transfer_gets_three_opinions`: 3 calls, 3 rows with ModelIds 2,3,4, `Reasoning` saved, returns 3.
  - `Low_transfer_is_never_sent`: 0 calls.
  - `Second_pass_asks_nobody`: run twice, still 3 calls total.
  - `A_failed_model_is_asked_again_alone`: model 3 returns null on pass 1 (2 rows); pass 2 calls only model 3.
  - `Tries_stop_after_MaxTries`: a model that always returns null is called exactly `MaxTries` times over 5 passes.
  - `Old_completed_transfer_is_ignored`: `CreatedAt` 2 hours ago and `Completed` gives 0 calls; the same age but `OnHold` is still asked.
  - `Facts_hold_features_only`: the `LlmFacts` the fake received has `Amount`, `PriorTransferCount`, `AverageAmount` computed from this account's earlier `Completed` debits (not counting this transfer), `RuleLevel`, and `RuleFactors` names; it has no customer text (type has no such field).
  - `Duplicate_row_is_ignored`: pre-insert a row for (tx, model 2); the pass does not throw and keeps one row.

- [ ] **Step 2: Run `dotnet test --filter LlmAssessmentServiceTests`.** Expected: compile FAIL.

- [ ] **Step 3: Implement `AssessPendingAsync`.** Candidates: Rules assessments (ModelId 1) with level Medium or High whose transaction is `Direction == "Debit"` and (`Status == "OnHold"` or `CreatedAt >= UtcNow - 30 min`). For each, the missing = configured models without a row and with `CanTry`. Build facts from reads, call all missing models with `Task.WhenAll`, `Record` every try, save each non-null opinion as `FraudAssessment { ModelId, RiskScore, RiskLevel, Reasoning, AssessedAt = UtcNow }` one `SaveChanges` per transfer; catch `DbUpdateException` with SQL 2601/2627 and ignore it (detach the entity). No transaction around the HTTP calls.

- [ ] **Step 4: Run `dotnet test MasterPiece.sln`.** Expected: all pass.

### Task 5: Worker, registration, first real run

**Files:**
- Create: `src/NorthBank.Web/Services/Llm/LlmAssessmentWorker.cs`
- Modify: `src/NorthBank.Web/Program.cs` (add after the `IFraudReviewService` line)
- Test: `tests/NorthBank.Web.Tests/LlmWorkerTests.cs`

**Interfaces:**
- Consumes: `ILlmAssessmentService`, `IOptions<LlmOptions>`, `IServiceScopeFactory`.
- Produces: `class LlmAssessmentWorker(IServiceScopeFactory scopes, IOptions<LlmOptions> options, ILogger<LlmAssessmentWorker> log) : BackgroundService` and these registrations: `Configure<LlmOptions>(GetSection("Llm"))`, `AddSingleton<LlmTryCounter>()`, `AddHttpClient<IFraudLlmClient, GroqLlmClient>()`, `AddScoped<ILlmAssessmentService, LlmAssessmentService>()`, `AddHostedService<LlmAssessmentWorker>()`.

- [ ] **Step 1: Write failing tests.** `Worker_does_nothing_without_a_key` (empty `ApiKey`: `ExecuteAsync` returns quickly, the fake service is never called). `Worker_survives_an_exception` (the fake service throws on the first pass, is called again on the next tick, cancel stops the loop). Use `PollSeconds` small via options.
- [ ] **Step 2: Run them.** Expected: compile FAIL.
- [ ] **Step 3: Implement the worker.** Loop: create a scope, `await AssessPendingAsync`, catch and log (type name only, never the key or reply), then `await Task.Delay(PollSeconds)` (so passes never overlap). Register everything in `Program.cs`.
- [ ] **Step 4: Run `dotnet test MasterPiece.sln` and `dotnet build src/NorthBank.Web`.** Expected: all pass, 0 errors.
- [ ] **Step 5: Real run on a throwaway DB (Claude, scratch copy).** Set `ConnectionStrings__NorthBank` to a throwaway DB, run the app, create a held transfer (first $2,000 transfer to a new recipient), wait about 10 seconds, then `SELECT ModelId, RiskLevel, Reasoning FROM FraudAssessments`. Expected: rows for ModelId 1 plus up to 3 LLM rows. Drop the DB afterwards. If a model returns nothing, record which one and why (log line) before continuing.

### Task 6: Show opinions on `/admin/held`, notes

**Files:**
- Modify: `src/NorthBank.Web/DTOs/HeldTransferDto.cs` (add `IReadOnlyList<ModelOpinionDto> Opinions` as the last parameter, default `[]`), `src/NorthBank.Web/Services/FraudReviewService.cs` (`GetHeldAsync`), `src/NorthBank.Web/Views/Admin/Held.cshtml`
- Create: `src/NorthBank.Web/DTOs/ModelOpinionDto.cs` (`record ModelOpinionDto(string ModelName, decimal Score, string Level, string Reasoning)`), `docs/decisions/008-llm-committee-worker.md`
- Modify: `docs/STATUS.md`, `docs/HIGH_LEVEL_DESIGN.md` (tick Piece 3 row), `docs/decisions/006-llm-hosting.md` only if a model id changed
- Test: `tests/NorthBank.Web.Tests/FraudReviewTests.cs` (add)

**Interfaces:**
- Consumes: `FraudAssessments` rows with `ModelId` 2..4 and `FraudModels.Name`.

- [ ] **Step 1: Write failing tests.** `GetHeld_lists_llm_opinions`: held transfer plus two LLM rows (ModelIds 2 and 4) gives `Opinions` with those two, ordered by ModelId, with the model names from `FraudModels`. `GetHeld_without_llm_rows_has_no_opinions`: `Opinions` is empty and `Reasons` is unchanged. `Held_view_encodes_opinion_text`: render is not unit-tested; instead assert in the view source that no `Html.Raw` appears (a test that reads `Views/Admin/Held.cshtml` as text and asserts `DoesNotContain("Html.Raw")`).
- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement the DTO, the query (one extra query, `ModelId > 1`), and the view.** In each row's Risk cell list one line per opinion: `@o.ModelName: @o.Level (@o.Score.ToString("0.00")) @o.Reasoning`, plain `@` only.
- [ ] **Step 4: Run `dotnet test MasterPiece.sln`.** Expected: all pass.
- [ ] **Step 5: Notes.** Write `decisions/008-llm-committee-worker.md` (polling worker instead of changing `TransferService`; no row = no opinion; 3 tries in memory), update `STATUS.md` and `HIGH_LEVEL_DESIGN.md`, then run `python graphify-out/build_notes.py` and `python graphify-out/build.py` from `NorthBank/`.
- [ ] **Step 6: Whole-branch review.** A fresh reviewer on the most capable model reviews Piece 3 (focus: key never in git or logs, no names or IBANs in the request, no money path touched, duplicate rows, worker overlap).
