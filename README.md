# QueryMind

**Turn Your Data Into Answers**

QueryMind is a bilingual database analytics workspace built with ASP.NET Core 10, Vue 3 and PostgreSQL. Open the commerce demo to explore a year of synthetic sales. Sign in to inspect the schema, run read-only SQL, save reports and assemble dashboards. AI is optional.

![English commerce workspace with sales indicators, revenue trend, geographical ranking and recent orders](docs/overview.png)

## Run locally on Windows

Install the .NET 10 SDK, a current Node.js LTS with npm, Git and PowerShell. The development scripts provision PostgreSQL 17 and pgvector inside the ignored .local directory. No AI key, Docker Desktop or cloud account is needed for the manual demo.

```powershell
./scripts/setup.ps1
./scripts/start.ps1
```

Open **http://127.0.0.1:5173**. The API listens at http://127.0.0.1:5080 and the local database at 127.0.0.1:55432. For development testing while both servers are running:

```powershell
./scripts/test.ps1
```

Local setup creates separate application and demo databases, generates individual login secrets, applies EF migrations, and seeds 500 customers, 250 products, 5,000 orders and 15,000 items. Re-running setup preserves the deterministic dataset. Use /#/welcome for the landing page. The overview is public and reads only synthetic aggregates and recent synthetic orders.

## Features

- ASP.NET Core Identity registration, sign-in, expiring bearer and refresh tokens. Owners can rename workspaces and add existing registered users.
- Read-only PostgreSQL projections and reviewed analytical templates for aggregation, joins, returns, inventory and customer metrics. The manual editor uses Monaco. Results support CSV and JSON downloads.
- KPI cards, ECharts, editable report collections, shared dashboards, query history, saved queries and EN/TR interface with light and dark themes.
- Captured connection metadata, bilingual definitions, Markdown import, chunking, PostgreSQL full-text retrieval, model-isolated pgvector search and reciprocal rank fusion.
- Microsoft.Extensions.AI chat adapters for Gemini and Groq, native tool dispatch, bounded multi-step orchestration, schema correction, conversation context, SSE events, token tracking and administrator-confirmed free-model routing.
- Official MCP C# SDK for HTTP and stdio. A fixed subprocess provides analytics tools. The HTTP server supports expiring, revocable workspace credentials and a separate query permission.
- Server-side observability with Serilog, OpenTelemetry instrumentation, workspace audits, rate limiting and an in-host cleanup worker.

## Architecture

```mermaid
flowchart LR
    Vue[Vue workspace] --> API[ASP.NET Core modular monolith]
    API --> Identity[(Identity, workspaces and usage)]
    API --> Gateway[Read-only SQL gateway]
    Gateway --> Commerce[(Commerce PostgreSQL)]
    API --> Agent[Bounded AI orchestrator]
    Agent --> Retrieval[Full-text and pgvector retrieval]
    Retrieval --> Identity
    Agent --> Router[Verified free model registry]
    Agent --> Client[MCP client]
    Client --> Utility[Stdio analytics server]
    Inspector[External MCP client] --> Protocol[Scoped HTTP MCP]
    Protocol --> Gateway
```

The API, Data, Commerce, Intelligence and MCP modules share one deployment. Vite serves the frontend locally and emits static files for hosting. The application database owns identity, reports, credentials and AI usage. The commerce role has read-only access to the synthetic target. The [architecture notes](docs/ARCHITECTURE.md) and [decisions](docs/adr) describe the trust boundaries.

## AI, RAG and MCP

The assistant receives the authenticated user's workspace context. It can inspect schema and definitions, retrieve approved SQL examples and ask the MCP utility for calculations. Each round reserves quota before calling a provider. The application validates proposed SQL and presents it for human review. Follow-up requests carry the conversation ID. Open AI usage to inspect the provider, model and token records.

The knowledge index separates workspaces and embedding models. Imported business documents remain local. Cloud embedding is limited to synthetic schema and application-authored definitions. See the [AI configuration](docs/AI_ARCHITECTURE.md), [RAG guide](docs/RAG_GUIDE.md), [MCP guide](docs/MCP_GUIDE.md) and [API reference](docs/API_DOCUMENTATION.md).

## Zero-Cost Mode and configuration

Zero-Cost Mode is always enforced. Blank credentials, missing free-model approvals, expired reviews and unconfirmed billing disable cloud calls. Copy .env.example through setup, then configure only approved services. Gemini chat and embedding use GEMINI_API_KEY. Groq fallback uses GROQ_API_KEY. Never put keys in VITE_ variables. Local SQL, history, reports and dashboards work with both providers disabled.

Application token limits cannot guarantee provider-side billing. Administrators must verify an unbilled account, the exact model, its capabilities, current free quota and data-use terms. The application never creates subscriptions or requests a billing upgrade. Hosting free tiers have separate storage, compute, request and build limits. See the [free-tier review](docs/FREE_TIER_SETUP.md) and [dependency license inventory](docs/DEPENDENCIES.md).

ADMIN_USER_ID can name an existing Identity user by immutable ID. This enables protected account-lock and approved-provider controls in Settings. Private database registrations additionally require development mode, a stable encryption key, an operator-configured endpoint and an eligible read-only role. See [private connections](docs/PRIVATE_CONNECTIONS.md).

## Verification and deployment

The test suite includes xUnit, real PostgreSQL and pgvector, deterministic chat and embedding transports, HTTP and stdio MCP checks, Vitest, Playwright and a 40-question bilingual evaluation corpus. See the [AI evaluation](docs/AI_EVALUATION.md), [security verification](docs/SECURITY_TEST_REPORT.md) and [development status](docs/DEVELOPMENT_PROGRESS.md) for the measured results and outstanding scope.

A multi-stage Dockerfile, Compose, a Render Free blueprint, Cloudflare Pages routing and GitHub Actions are included. Configure Neon, Render and Pages following the [deployment guide](docs/DEPLOYMENT_GUIDE.md). No hosted deployment or paid resource has been created.

## Known limits and roadmap

The manual editor supports a restricted projection grammar plus built-in aggregate templates. Free-form CTEs, arbitrary joins and general PostgreSQL expressions require a verified AST-based extension. The local assistant currently combines bounded conversation history, schema tools and a synthetic glossary. The Gemini and Groq adapters were exercised against recorded HTTP responses. Cloud-provider compatibility and real model accuracy require a live account check. Hosting and ephemeral key behavior require deployment verification. Imported custom documents have local lexical retrieval. External private-target connectivity needs an approved test server.

Post-MVP work includes additional SQL dialects, query optimization, migration assistance, scheduling, GraphRAG, forecasting, anomaly detection, cross-database metrics, user-selected models, advanced team roles and additional MCP integrations.

## License

QueryMind is distributed under the [MIT license](LICENSE). Third-party components retain their respective licenses.
