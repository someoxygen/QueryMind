# QueryMind

[![CI](https://github.com/someoxygen/QueryMind/actions/workflows/ci.yml/badge.svg)](https://github.com/someoxygen/QueryMind/actions/workflows/ci.yml)

**Turn your data into answers.** Ask a question in English or Turkish, review the SQL the assistant proposes, run it, and keep the result as a report or dashboard.

**Live demo: [querymind-clx.pages.dev](https://querymind-clx.pages.dev)**

The overview is open to everyone. Create an account to use the assistant, the SQL editor and the rest of the workspace. The demo database holds a year of synthetic sales data, and no real customers appear in it.

![QueryMind overview with sales indicators, a revenue trend, revenue by city and recent orders](docs/overview.png)

## What you can do

- **Ask questions.** The assistant finds the relevant tables, writes PostgreSQL, checks it against the database and shows each step as it works. Follow-up questions keep the conversation's context.
- **Write SQL yourself.** The Monaco editor accepts any PostgreSQL query, including joins, CTEs and window functions. Results export to CSV or JSON.
- **Change data deliberately.** SQL that modifies data or schema never runs straight away. You see the statement and confirm or cancel it.
- **Connect your own PostgreSQL database**, where the server enables it. Each connected database gets a separate workspace.
- **Keep your work.** Save queries and reports, combine reports into dashboards, and return to your query history. Workspaces can be shared with other registered users.
- **Keep a searchable knowledge base.** Store definitions and imported Markdown next to your queries. The assistant does not read imported documents.
- **Use it from other AI tools.** An MCP server gives external clients scoped, expiring access to a workspace.

The interface is available in English and Turkish, with light and dark themes.

## How it works

```mermaid
flowchart LR
    Browser[Vue app<br/>Cloudflare Pages] --> API[ASP.NET Core API<br/>Northflank]
    Client[External MCP client] -->|scoped token| API
    API -->|qm_app| App[(Application database<br/>Neon)]
    API -->|qm_reader: queries| Demo[(Demo database<br/>Neon)]
    API -->|qm_writer: confirmed changes| Demo
    API --> Own[(Connected databases)]
    API --> AI[Gemini, then Groq]
```

### From question to answer

1. **Context.** QueryMind retrieves the relevant table descriptions, built-in business definitions and similar questions from the workspace, using PostgreSQL full-text search and pgvector.
2. **Draft.** The model writes SQL and validates it with tools. Database errors go back to it for a limited number of corrections.
3. **Review.** You see the proposed SQL and decide whether to run it.
4. **Memory.** SQL you run becomes an example for similar questions later.

If Gemini fails or reaches its limit, the request moves to Groq. Without any AI provider, everything except the assistant still works.

### How data is protected

- **Queries are read-only.** They run in a read-only transaction, on the demo as `qm_reader`, a role with no write access. Results stop at 1,000 rows or 2 MB.
- **Changes need confirmation.** A confirmation belongs to one user and workspace and expires after 10 minutes. On the demo, confirmed SQL runs as `qm_writer`, which cannot reach the application database.
- **Workspaces are isolated.** Every workspace request checks the signed-in user's membership.
- **Connected database logins are encrypted** with AES-GCM and never sent to AI providers. Private network addresses are blocked by default.

### What AI providers receive

Gemini and Groq can receive your question, recent conversation turns, table and column names, and SQL from the workspace's history and saved queries. For the demo database, prompts can also include short value lists such as order statuses and cities; set `AI_RAG_SHARE_COLUMN_VALUES=false` to leave the lists out. For a connected database, query results are not sent, but values written into questions or SQL are. Imported documents are never sent. Free-tier providers may use submitted data to improve their products, so do not put confidential information in your questions.

## Built with

| Part | Technology |
|---|---|
| Frontend | Vue 3, TypeScript, Vite, Tailwind CSS, ECharts, Monaco Editor |
| API | .NET 10, ASP.NET Core Identity, Entity Framework Core, Npgsql |
| Data | PostgreSQL 17, pgvector |
| AI | Microsoft.Extensions.AI, Gemini, Groq |
| Integration | Model Context Protocol C# SDK over HTTP and stdio |
| Operations | Docker, GitHub Actions, Serilog, OpenTelemetry |

## Run it locally

You need Windows with PowerShell, Git, the .NET 10 SDK and Node.js 24. The scripts install PostgreSQL and pgvector inside the project's ignored `.local` folder, so Docker and cloud accounts are not required.

```powershell
git clone https://github.com/someoxygen/QueryMind.git
cd QueryMind
./scripts/setup.ps1
./scripts/start.ps1
```

Open <http://127.0.0.1:5173>. The API runs on port 5080 and PostgreSQL on port 55432.

Run the same checks as CI before pushing:

```powershell
./scripts/test.ps1
```

## Configuration

Setup creates `.env` from [.env.example](.env.example), which describes every setting. The main ones are:

| Setting | Purpose |
|---|---|
| `GEMINI_*`, `GROQ_*` | API keys, models and free-plan confirmations. Leave the keys blank to turn AI off. |
| `AI_MAX_USER_REQUESTS_PER_DAY`, `AI_MAX_GLOBAL_REQUESTS_PER_DAY` | Daily AI limits per user and for the whole site. |
| `DEMO_WRITER_DATABASE_CONNECTION_STRING` | Allows confirmed changes to the demo. Leave it unset on a server to keep the demo read-only. |
| `ENABLE_CUSTOM_DATABASE_CONNECTIONS`, `DATA_ENCRYPTION_KEY` | Let users connect their own databases. |
| `ADMIN_USER_ID` | Gives one registered user the administration controls. |

AI runs only on models an administrator has confirmed as free. Each confirmation lasts 30 days: after that, the provider turns off until `GEMINI_VERIFIED_ON` or `GROQ_VERIFIED_ON` is renewed. See [free-tier setup](docs/FREE_TIER_SETUP.md).

Keep secrets out of `VITE_` variables, because they are published with the frontend.

## Deployment

The live demo runs on free plans:

| Part | Service | When idle |
|---|---|---|
| Frontend | Cloudflare Pages | Always available |
| API | Northflank | Keeps running |
| PostgreSQL | Neon | Pauses, then resumes on the next query |

Pushing to `master` rebuilds the API and the frontend. Database migrations are applied separately with `scripts/neon-setup.cjs`. The [deployment guide](docs/DEPLOYMENT_GUIDE.md) covers the full setup.

## Current limits

- Only PostgreSQL is supported.
- Everyone shares the same demo database, so a confirmed change there is visible to all users.
- A connected database cannot be edited or removed from the interface yet.
- Redeploying the API signs everyone out.
- The assistant can misread a question. Check its SQL before relying on the result.

## Documentation

- [API reference](docs/API_DOCUMENTATION.md)
- [MCP guide](docs/MCP_GUIDE.md)
- [AI design](docs/AI_ARCHITECTURE.md) and [evaluation](docs/AI_EVALUATION.md)
- [Security guide](docs/SECURITY_GUIDE.md) and [vulnerability reporting](SECURITY.md)
- [Development progress](docs/DEVELOPMENT_PROGRESS.md)
- [Contributing](CONTRIBUTING.md)

## License

[MIT](LICENSE). Third-party components keep their own licenses; see [dependencies](docs/DEPENDENCIES.md).
