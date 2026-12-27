<p align="center"><img src="docs/readme/hero.svg" alt="northBank. Money finds its way. Fraud gets lost. Under northern lights, the star of the logo spins like a compass needle, settles on north, and the letters jump into place." width="100%"></p>

<h3 align="center">
<a href="#journey">🧭 The journey</a>  · 
<a href="#cast">🎭 The cast</a>  · 
<a href="#peek">👀 Peek inside</a>  · 
<a href="#quiz">🧩 Pop quiz</a>  · 
<a href="#spin">🚀 Take it for a spin</a>  · 
<a href="#references">📚 References</a>
</h3>

<p align="center">
<img src="https://img.shields.io/badge/.NET_10-ASP.NET_Core_MVC-0b2545?logo=dotnet&logoColor=white" alt=".NET 10, ASP.NET Core MVC">
<img src="https://img.shields.io/badge/EF_Core_10-code_first-0b2545" alt="EF Core 10, code first">
<img src="https://img.shields.io/badge/SQL_Server-2022-0b2545" alt="SQL Server 2022">
<img src="https://img.shields.io/badge/Groq-3_AI_models-0b2545" alt="Groq, three AI models">
<img src="https://img.shields.io/badge/Docker-compose-0b2545?logo=docker&logoColor=white" alt="Docker compose">
</p>

**northBank is an online bank that thinks twice.** Customers send money, watch their spending and freeze their card. Behind the counter, every transfer gets a risk score before it reaches anyone. Risky ones wait in a safe while three AI models argue about them, and then a real person decides.

Think of the star in the logo as a compass: good money goes north, bad money gets turned around.

> It is a demo bank, built as the master piece project at **Orange Coding Academy**. No real money was moved, lost or hugged.

<a id="journey"></a>

## 🧭 The journey of a suspicious $940

<p><img src="docs/readme/journey.svg" alt="The journey of a risky transfer. A customer sends 940 dollars to someone new. The rules score it 0.80, so the coin waits in a safe. Three AI models give the opinions 0.72, 0.86 and 0.58. The customer says it was not them. A fraud agent stamps it Rejected and the coin rolls back home." width="100%"></p>

| 💸 When this happens                                      | ⭐ northBank does this                                                                |
| --------------------------------------------------------- | ------------------------------------------------------------------------------------- |
| You send $20 to a friend you already paid                 | Sends it. No drama.                                                                   |
| The risk score reaches **0.70**                     | Puts the transfer on hold. The money leaves your balance, but nobody receives it yet. |
| A transfer looks medium or high risk                      | Asks three AI models for an opinion, in the background                                |
| Your transfer is on hold                                  | Asks you: **"Was this you?"**                                                   |
| An agent approves it                                      | Pays the receiver                                                                     |
| An agent rejects it                                       | Gives you the money back, with a refund line in your history                          |
| A held transfer is $2,250 or more, or scores 0.90 or more | Only a **manager** can decide                                                   |
| The AI is down                                            | Nothing breaks. Risky transfers stay on hold until a person looks.                    |

<details>
<summary><b>🧮 How does the score work?</b></summary>
<br>

Plain addition, no magic. The rules live in [RiskScorer.cs](NorthBank/src/NorthBank.Web/Services/RiskScorer.cs):

| What the rules notice                                        | Adds  |
| ------------------------------------------------------------ | ----- |
| Large amount ($1,000 or more)                                | +0.40 |
| Unusual amount (over 3 times your average)                   | +0.30 |
| New recipient                                                | +0.25 |
| New recipient that 3 or more other customers also just added | +0.25 |
| 3 or more transfers in 10 minutes                            | +0.20 |
| 80% of your daily limit is used                              | +0.15 |
| 3 or more wrong passwords in 24 hours                        | +0.15 |

The amount counts once: large or unusual, never both. "Unusual" needs at least 3 earlier transfers. The total stops at 1.00.

Under 0.40 is low, from 0.40 is medium, from 0.70 is high and waits. A manager can change the hold score, the large amount and the number of fast transfers.

The $940 above: unusual amount + new recipient + popular new recipient = **0.80**. Into the safe it goes.

</details>

<p><img src="docs/readme/divider.svg" alt="" width="100%"></p>

<a id="cast"></a>

## 🎭 Meet the cast

<p><img src="docs/readme/cast.svg" alt="The cast: a customer whose phone asks a question, a fraud agent with a magnifying glass, a manager who moves the sliders of the fraud rules, and three small robots." width="100%"></p>

| Who                   | Their superpower                                                                           |
| --------------------- | ------------------------------------------------------------------------------------------ |
| **Customer**    | Sends money with a PIN, sees where it went, freezes the card, answers "Was this you?"      |
| **Fraud agent** | Takes cases, compares the opinions, writes notes, attaches evidence, decides with a reason |
| **Manager**     | Everything an agent does, plus the biggest cases, the fraud rules and the agent team       |
| **The robots**  | Have opinions. Have no buttons.                                                            |

### 🤖 About those robots

| Robot   | Runs as                 |
| ------- | ----------------------- |
| ALLaM   | `allam-2-7b`          |
| GPT-OSS | `openai/gpt-oss-120b` |
| Qwen    | `qwen/qwen3.8-27b`    |

- 🙈 **They see numbers only.** No names, no accounts, and not the bank's own score. In the first test they saw the score and all three copied it, like students in an exam. With raw numbers only, they started to disagree, and disagreement is the useful part.
- 📝 **A summary** tells the agent where they agree and where they do not. It never says approve or reject.
- 💬 **A Help assistant** on every logged-in page answers questions from [the bank&#39;s own articles](NorthBank/src/NorthBank.Web/Help/). It can explain things, not change them.

<p><img src="docs/readme/divider.svg" alt="" width="100%"></p>

<a id="peek"></a>

## 👀 Peek inside

<p><img src="docs/readme/peek.svg" alt="A slideshow of seven real northBank screens, each on a computer and on a phone: overview, transfer PIN, spending insights, Was this you, AI assessment, decision desk and fraud rules. All names and amounts are sample data." width="100%"></p>

<p align="center"><sub>Real screens. All names, accounts and amounts in them are sample data.</sub></p>

| For customers                                                 | For staff                                         |
| ------------------------------------------------------------- | ------------------------------------------------- |
| 💸 Transfers with a 4-digit PIN and favorite people           | 📡 Live stream, flagged and held transfers        |
| 📊 Spending insights by category                              | 🔎 Investigation, AI assessment and decision desk |
| 🔁 Subscriptions that pay themselves                          | 🗂️ Cases with notes, files and an owner         |
| 💳 A debit card you can freeze in one click                   | 🏧 Cash desk for deposits and withdrawals         |
| 🛡️ Your logins, your limits, "Is this you?" on a new device | 🪪 Approval of new customers                      |
| 📍 ATM finder on a real map                                   | 📈 Reports, and an audit log of staff actions     |
| 🔔 Notifications                                              | ✉️ Inbox for messages from the homepage         |

<a id="quiz"></a>

## 🧩 Pop quiz

Four questions. No cheating with the source code.

<details>
<summary><b>You send $1,200 to someone new. It is your only transfer today and nothing else is odd. Is it held?</b></summary>
<br>

No! Large amount (0.40) + new recipient (0.25) = **0.65**, just under 0.70. The money goes, but the transfer is flagged and the robots still get to gossip about it.

</details>

<details>
<summary><b>All three AI models shout "Critical!". Is the transfer rejected?</b></summary>
<br>

No. The models never move money and never change a status. A **person** decides, and must write a reason.

</details>

<details>
<summary><b>You answer "Yes, this was me". Is your transfer released?</b></summary>
<br>

Not yet. Your answer helps, but staff still make the decision. A thief with your phone would also say yes.

</details>

<details>
<summary><b>You double-click "Send money". Do you pay twice?</b></summary>
<br>

No. Every transfer has a unique reference, and the database refuses the second one.

</details>

<p><img src="docs/readme/divider.svg" alt="" width="100%"></p>

<a id="hood"></a>

## 🔧 Under the hood

```mermaid
flowchart LR
    B([🧑 Browser<br>Razor pages]) --> C[Controllers<br>thin, check the role]
    C --> S[Services<br>all the bank's rules]
    S --> D[(SQL Server<br>EF Core)]
    W[🤖 AI worker<br>looks every 5 seconds] <--> D
    W <-->|numbers only| G{{Groq<br>3 models}}
    S <-->|Help questions| G
    P[🔁 Subscription worker] --> S
```

One web app, one database. The transfer code never waits for the AI: a background worker picks up risky transfers and saves the opinions when they arrive.

| Folder                                                | What it holds                                                                              |
| ----------------------------------------------------- | ------------------------------------------------------------------------------------------ |
| 🏛️ [src/NorthBank.Web](NorthBank/src/NorthBank.Web/) | The bank: controllers, services, views, migrations and the help articles                   |
| 🧪 [tests](NorthBank/tests/NorthBank.Web.Tests/)       | More than 400 automated tests (xUnit), many against a real SQL Server                      |
| 🗄️ [database](NorthBank/database/)                   | ER diagram, schema diagrams and the full target schema in SQL                              |
| 🔢 [ui](NorthBank/ui/)                                 | TypeScript source of the PIN boxes. The built files are included, so you do not need Node. |
| 📚 [docs](NorthBank/docs/)                             | Design, status, and every big decision with its reason                                     |

<a id="spin"></a>

## 🚀 Take it for a spin

```powershell
git clone https://github.com/ahmadbenali/MasterPiece.git
cd MasterPiece/NorthBank
```

All commands below run from the `NorthBank` folder. Pick one road.

<details>
<summary><b>🐳 The easy road: Docker</b></summary>
<br>

You need Docker Desktop. Create a file named `.env` in `NorthBank` with a strong password that you choose (8 or more characters, with capital and small letters, numbers and symbols, but no `$`, `;` or quotes):

```
SA_PASSWORD=<your password>
```

Then start the bank and its database:

```powershell
docker compose up --build
```

Open http://localhost:8080 in Chrome, Edge or Firefox. The robots sleep on this road, because no AI key is passed to the container. The rest of the bank does not need the key.

</details>

<details>
<summary><b>🛠️ The scenic road: .NET and your own SQL Server</b></summary>
<br>

You need the .NET 10 SDK and SQL Server on `localhost` with Windows login. For another server, set `ConnectionStrings:NorthBank` with `dotnet user-secrets`.

```powershell
dotnet run --project src/NorthBank.Web --launch-profile https
```

Open https://localhost:7186. The first start creates the `NorthBank` database, its tables and the test accounts.

If the browser does not trust the page, run this once:

```powershell
dotnet dev-certs https --trust
```

</details>

<details>
<summary><b>🤖 Wake up the robots</b></summary>
<br>

This is for the .NET road. Get an API key from [Groq](https://console.groq.com/keys) and keep it outside git:

```powershell
dotnet user-secrets set "Llm:ApiKey" "<your Groq key>" --project src/NorthBank.Web
```

Restart the app. The model names are in [appsettings.json](NorthBank/src/NorthBank.Web/appsettings.json). Without a key, the bank works and Help shows its articles without AI.

</details>

<details>
<summary><b>🔑 Test accounts</b></summary>
<br>

| Email                       | Role                               | Lands on      |
| --------------------------- | ---------------------------------- | ------------- |
| `customer@northbank.test` | Customer, with $8,250 to play with | `/customer` |
| `admin@northbank.test`    | Fraud agent                        | `/admin`    |
| `manager@northbank.test`  | Manager                            | `/manager`  |

They are created only in Development, when the database is empty. Their password is in [Program.cs](NorthBank/src/NorthBank.Web/Program.cs). The customer creates a PIN at the first login.

Want to see the safe close? Log in as the customer and send **$2,100** to a new recipient at another bank (any made-up bank name and account number): 0.40 + 0.25 + 0.15 = 0.80. Then log in as the agent, open the transfer on the Decision desk, press **Take this case**, and decide.

</details>

<details>
<summary><b>🧪 Tests</b></summary>
<br>

They need SQL Server on `localhost` with Windows login (not the Docker one). They make their own temporary databases and delete them at the end.

```powershell
dotnet test tests/NorthBank.Web.Tests
```

</details>

## 🚧 Still under construction

- Transfers to other banks are simulated, and the card has no payments yet.
- The ATMs and the subscription companies are demo data.
- Two-factor login is designed, not built. Budgets are not built either.
- There is no fraud data to train on, so the score comes from rules, not from a trained model.

<a id="references"></a>

## 📚 References

**From this project**

| Read this                                                                                                                     | To find out                                                                                                                            |
| ----------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------- |
| [Overview](NorthBank/docs/NorthBank-Overview.md)                                                                               | The idea and what every page does                                                                                                      |
| [High-level design](NorthBank/docs/HIGH_LEVEL_DESIGN.md)                                                                       | How the parts fit together                                                                                                             |
| [Decisions](NorthBank/docs/decisions/)                                                                                         | Why things are the way they are, for example [why the AI works in the background](NorthBank/docs/decisions/008-llm-committee-worker.md) |
| [ER diagram](NorthBank/database/diagrams/svg/er-diagram.svg) and [schema](NorthBank/database/diagrams/Schema-Diagram.md)        | The tables and their relations                                                                                                         |
| [Documentation (Word)](NorthBank-Project-Documentation.docx) and [presentation (PowerPoint)](NorthBank-graduation-project.pptx) | The graduation version                                                                                                                 |
| [Figma](https://www.figma.com/design/ojggj0TUKzrJqHQw44QqO4/NorthBankProject?node-id=8-2&t=d1LW325A58Shpoao-0)                 | Wireframes, mockups and prototype                                                                                                      |

**From the outside world**

- Built with [ASP.NET Core](https://learn.microsoft.com/aspnet/core/), [EF Core](https://learn.microsoft.com/ef/core/), [SQL Server](https://learn.microsoft.com/sql/sql-server/) and [xUnit](https://xunit.net/)
- AI models served by [Groq](https://groq.com/)
- Maps from [OpenStreetMap](https://www.openstreetmap.org/copyright)
- Fonts [Manrope](https://github.com/googlefonts/manrope) and [Inter](https://github.com/rsms/inter)
- The look is inspired by [Wise](https://wise.com/). northBank has no connection with them.
- This README is inspired by [RoadNa](https://github.com/WadeaYH/RoadNa)

<p align="center">💸 ➜ 🧮 ➜ 🤖 ➜ 🧑‍⚖️ ➜ ⭐<br><sub>Made at Orange Coding Academy. Always check which way is north.</sub></p>
