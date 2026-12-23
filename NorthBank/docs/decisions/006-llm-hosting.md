Status: accepted (2026-12-05)

## Problem
Piece 3 needs three LLMs that give a score, a level and reasons for medium and high transfers. The brief named Falcon, Llama and Mistral on Ollama (local PC, RTX 3070, 8 GB, one 7-8B model at a time). Where should they run?

## Decision
Groq (cloud API), three models from three different families, so their mistakes differ and disagreement means something:

| Role | Model ID | Family |
|---|---|---|
| Model 1 | `allam-2-7b` | SDAIA ALLaM (replaced Llama on 2026-12-15: Groq no longer lists any Meta chat model; checked with the API key) |
| Model 2 | `openai/gpt-oss-120b` | OpenAI gpt-oss |
| Model 3 | `qwen/qwen3.8-27b` (preview; fallback `openai/gpt-oss-20b`) | Alibaba Qwen |

Model IDs and limits come from Groq's docs read on 2026-12-05. Check them again before building: Groq can remove preview models. Free-account limits are in the Groq console under Settings, Limits.

Rules for the build:
- The service calls an OpenAI-compatible `/chat/completions` endpoint. Base URL, model name and key are config, so Ollama can replace Groq without code changes.
- The API key lives in `dotnet user-secrets`, never in `appsettings.json` or git.
- Send features only (amount against the customer's average, new recipient yes or no, transfers in the last 10 minutes, wrong passwords). Never names or account numbers.
- LLM calls run after the transfer commits, never inside the transfer's database transaction.
- A bad, empty, late or rate-limited (429) reply counts as "no opinion", never as "safe". The rule score is the fallback.

## Rejected
- Ollama with Falcon, Llama, Mistral: keeps all data on the PC and matches the old brief, but small models break JSON more often, reason worse, and are slow because the GPU holds one model at a time. Falcon and Mistral are not on Groq.
- A community fraud fine-tune as one of the three: tiny (1-2B), trained on synthetic data, fixed fraud/not-fraud output, not independently tested. May be added later as a fourth opinion or a baseline.
- Agentic; Each of the three models is one "agent", and each does one job: read the features and give a score, a level and reasons. They don't talk to each other. Our C# code calls all three at the same time (`Task.WhenAll`), collects the replies and saves them. The human fraud agent then compares them in the Admin pages. This is called an independent committee (لجنة مستقلة).
	- **Why I suggest keeping them independent**
		- Independent opinions are the core of your idea. If the models talk to each other, they influence each other and the disagreement you want to show gets weaker.
		- Models that debate or hand work to each other need many more calls per transfer. With about 30 requests/min and 8K tokens/min per model, this would hit the limits fast. Parallel calls use one request per model.
		- More agents means more latency, more cost, and more places for prompt injection (حقن الأوامر) and bad JSON.
		- You don't need a framework (AutoGen, Semantic Kernel and so on). `HttpClient` with a base URL, model name and key is enough, and the same code can call Ollama later.
	- **One optional addition, for later (built 2026-12-23, see decision 018).** A fourth call, a "summarizer", that reads the three opinions and writes two lines for the admin: "two models say high because of a new recipient, one says low". It is one extra call, only for medium and high transfers. It must not decide anything, because a person always makes the final decision.
## Result
The brief's "Falcon, Llama, Mistral" becomes ALLaM, gpt-oss, Qwen (Llama was planned, then removed from Groq). 
