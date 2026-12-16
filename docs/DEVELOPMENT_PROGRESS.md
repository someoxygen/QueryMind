# Development progress — 2026-12-07

| Phase | Current evidence |
|---|---|
| 0 · Planning | Architecture, ADRs, implementation sequence, threat model and free-tier sources recorded. |
| 1 · Foundation | .NET 10 solution, Vue frontend, real PostgreSQL, EF migrations, Identity, workspaces and idempotent commerce seed. |
| 2 · Database | Metadata discovery, foreign keys, constrained SQL compiler, read-only transactions, manual editor and history. |
| 3 · AI | Provider registry, dated free-account/model approvals, quota reservations, token records, bounded fallback and structured parsing. Live credentials absent. |
| 4 · RAG | Real PostgreSQL full-text search and pgvector 0.8.6 installed. Recorded embedding responses verified model separation and reciprocal rank fusion. |
| 5 · Agent | Native tool dispatch, limited corrections, previous turns, SSE, safe events and review-before-execution. Tool loop tested with a fixture client. |
| 6 · MCP | Official SDK HTTP and stdio server/client, scoped expiring grants, revocation, resources, prompts, tool discovery and invocation exercised. |
| 7 · UX | Bilingual dashboard, theme, charts, Monaco editor, authentication, saved queries, reports, dashboard builder, workspace settings and MCP playground. |
| 8 · Hardening | Negative SQL cases, database-role enforcement, tenant isolation, protocol permissions, quota and browser tests. See test reports. |
| 9 · Deployment | Production builds, Docker and hosting configuration, CI workflow and deployment instructions. No remote deployment or Docker daemon available for local image execution. |

## Remaining acceptance work
Verify actual free-account Gemini chat and embedding traffic, GROQ fallback, real token reporting, real-model result equivalence and cloud deployment. Verify a private external PostgreSQL endpoint with IP-valid TLS and a least-privilege account. An administrator must supply server-side account attestations and keys first. Exact provider capabilities, pricing and plan restrictions must be reviewed before activation.

The HTTP server includes six workspace resource templates and seven analytical prompts. An in-host worker processes persisted embedding jobs. Admin controls include account locking and switches for preapproved providers. Remaining coverage includes sustained load, independent accessibility review, real provider limits and live-model quality metrics. The schema explorer currently lists columns and foreign keys. Historical schema comparisons, arbitrary remote MCP registration and per-tool permission customization beyond the two grant levels are outside the verified implementation. The current implementation uses a restricted SQL builder and audited aggregate templates. See docs/AI_EVALUATION.md and docs/SECURITY_TEST_REPORT.md for what was actually exercised.

Run scripts/setup.ps1, scripts/start.ps1 and scripts/test.ps1 to reproduce the local environment. Never report recorded transports as live cloud inference.

## Final local verification

The complete Windows test command passed 34 xUnit cases, two Vitest cases and four Playwright cases. ESLint, TypeScript, the Vite production build and dotnet publish -c Release succeeded. npm audit and the transitive NuGet advisory check reported no known vulnerabilities at verification time. Secret signature scanning passed.

Chromium tested a 390-pixel mobile viewport and axe checked WCAG 2 A/AA and 2.1 AA rules on the overview. Twelve sequential loopback HTTP reads of the warmed, cached overview had a median of 1.5 ms and a maximum of 6.6 ms on this machine. These timings cover the cached local endpoint only. The production build reports size warnings for the lazy-loaded Monaco and chart libraries.

## Hosted CI verification, 2026-12-11

[GitHub Actions run 48771475948](https://github.com/someoxygen/QueryMind/actions/runs/48771475948) passed on Ubuntu with PostgreSQL 17. After `dotnet restore` and EF migrations, `dotnet test -c Release` passed all 34 tests. The frontend lint, build, Vitest and npm audit steps passed. The API and MCP smoke tests passed, `node scripts/evaluate.cjs` verified 36 PostgreSQL results, and `npx playwright test e2e` passed all four browser tests. The runner also passed `docker build -t querymind:ci .` and `node scripts/scan.mjs`. Cloud deployment and live provider evaluation remain open.
## Workspace interface refresh, 2026-12-12

Updated the Vue workspace navigation, commerce overview, welcome page, forms, dialogs, tables and chart styling. Removed unused editor and overlay styles and the unused ECharts legend registration. The README preview shows the refreshed overview.

Local verification with the seeded PostgreSQL service:

- After loading `scripts/env.ps1`, `dotnet test -c Release` passed 34 tests.
- In `frontend`, `npm run lint`, `npm run build`, `npx vitest run src` (2 tests) and `npx playwright test e2e --reporter=line` (4 tests) passed. Browser coverage includes mobile accessibility, theme and language switching, the anonymous editor gate, registration, SQL execution, report saving and dashboard creation.
- A separate Chromium pass opened all 13 workspace pages and the welcome page at 360px in Turkish dark mode. No page overflow or runtime errors were observed. The desktop overview was inspected at 1440px.

Independent accessibility review remains open. The production build still reports the previously documented Monaco and chart chunk-size warnings.

## Assistant reliability and provider limits, 2026-12-13

Cause of the "service unavailable" assistant error: date-filtered questions made the model propose SQL with `WHERE`, which `Gateway.Compile` rejected with `sql_rejected`; only `unknown_field` was handled, so the exception escaped the agent loop. Tool exceptions (for example `validate_sql`) failed the same way.

Changes:

- The SQL compiler accepts a constrained filter (up to five `AND`-joined comparisons against numbers, quote-free literals, `TRUE`/`FALSE`, `NULL` or `CURRENT_DATE - INTERVAL 'n unit'`), rebuilds it canonically and accepts its own quoted output.
- Tool errors return to the model as data; rejected final SQL and unreadable answers get up to two corrections. Final answers go through a `final_answer` tool, forced on the last step and after an empty reply. Groq `tool_use_failed` generations are recovered when complete.
- Each provider gets the full step budget. Transient and request-shape errors (400/404/413/422/429/5xx, timeouts) fall back to the next provider. Credential errors still stop. Unexpected exceptions are logged and fall back.
- Quota reservations estimate tokens at four characters each, and the reservation waits up to `AI_MAX_QUOTA_WAIT_SECONDS` for a per-minute window instead of failing. SDK retries: two with backoff, 60 s timeout. Per-provider `*_MAX_INPUT_CHARACTERS` / `*_MAX_OUTPUT_TOKENS`.
- Groq model `openai/gpt-oss-120b`: account headers on 2026-12-12 showed 1000 RPD and 8000 TPM (same as 20b). Gemini text limits are per project and were not readable through the API.

Verification: after loading `scripts/env.ps1`, `dotnet test -c Release` passed 48 tests (new: filter compilation and rejection cases, canonical round trip, agent recovery from rejected SQL). In `frontend`, `npm run lint`, `npm run build` and `npx vitest run src` passed. A live opt-in check on separate local instances asked three Turkish questions. With `gemini-3.5-flash-lite`, all succeeded in 1.6–39 s; the 39 s case was a wait for the 15 RPM window. With Groq only, all succeeded in 60–124 s, bounded by the 8K TPM window. Every returned SQL executed.

Outstanding: confirm Gemini free-tier values at aistudio.google.com/rate-limit; Playwright was not rerun; questions needing aggregates outside the audited templates still end with `unsupported_query`.

## Single-table aggregates in the SQL compiler, 2026-12-13

`Gateway.Compile` now also accepts `COUNT(*)`, `COUNT([DISTINCT] col)`, `SUM`/`AVG([DISTINCT] numeric col)` and `MIN`/`MAX(col)` with optional `AS alias`, `GROUP BY` (up to 8 columns) and up to three `ORDER BY` keys over columns or aliases. With aggregates or `GROUP BY`, plain items must be grouped and ordering is limited to grouped columns and aliases. Every item, alias and key is rebuilt from validated identifiers and quoted; output names must be unique. Joins, expressions, other functions, `HAVING` and subqueries remain template-only. The answer-cache prompt version was raised to 3.

Verification: after loading `scripts/env.ps1`, `dotnet test -c Release` passed 70 tests (new: 17 aggregate rejection cases, 4 aggregate compilation cases, aggregate canonical round trip). Live opt-in check on a separate local instance with `gemini-3.5-flash-lite`: distinct customers in the last year (3.6 s), order count by status (1.9 s) and average order value over 30 days (4.6 s) compiled and executed. "Top 5 customers by spending" needs a join: Gemini exhausted its step budget, and Groq answered with the audited template in 123 s.

Outstanding: foreign-key joins are not in the grammar; Playwright was not rerun.

## Foreign-key joins and a parser-based SQL compiler, 2026-12-13

The regex compiler was replaced by a tokenizer and recursive-descent parser in `src/QueryMind.Api/Commerce/Gateway.cs`, which covers the same subset plus joins: up to three `[INNER|LEFT [OUTER]] JOIN` clauses, each with a single `ON a.col = b.col` that must follow a declared foreign key in either direction, where one side is the newly joined table and the other an earlier one. Columns may be qualified by alias; ambiguous unqualified columns are rejected; unnamed duplicate output columns are renamed `alias_column`. `RIGHT`/`FULL`/`CROSS`/`NATURAL` joins, `USING`, comma joins, derived tables, `OR`, `HAVING` and set operations are rejected. Text literals accept any Unicode letter or digit (for example Turkish names) but still no quotes, backslashes or control characters.

`CommerceDb.Relations` returns the foreign keys plus two pass-through relations of the `commerce.sales` view (`sales.id → orders.id`, `sales.customer_id → customers.id`, per `infrastructure/database/demo.sql`); `CommerceDb.Compile` compiles against schema and relations and is used by execution, approvals, saved assets and MCP tools. The assistant passes the same relations to `validate_sql` and final-answer checks. Private targets still compile without relations, so joins are rejected there.

Verification: after loading `scripts/env.ps1`, `dotnet test -c Release` passed 99 tests (new: foreign-key join compilation, 19 unsafe-join rejections, joins without relations, Unicode literal acceptance and quote/newline rejection, join canonical round trips). Live opt-in check on a separate local instance with `gemini-3.5-flash-lite`: top 5 customers by spending (three-table join, 6.3 s), product count and average price by category (55 s, including a per-minute quota wait), Istanbul orders in the last 6 months (3.3 s), net sales by city in the last year through `sales` (18 s) and the most expensive product and supplier count per category (12.5 s) compiled and executed.

Outstanding: Playwright was not rerun; window functions, `HAVING`, expressions and `OR` remain template-only. The model may write a literal that differs from stored values (for example `'İstanbul'` against stored `'Istanbul'`).

## Unrestricted SQL with confirmation for changes, 2026-12-13

At the owner's request the commerce demo no longer limits SQL to the gateway grammar. This replaces the AGENTS.md rule "Recompile approved query structures before execution" for the commerce demo; private targets still use `Gateway.Compile`.

- Every query (SQL editor, assistant validation, MCP) first runs as `qm_reader` in a read-only transaction with `search_path=commerce,public`, a 30 s statement timeout and a 5 s lock timeout. PostgreSQL rejects any statement that would change data or schema with SQLSTATE 25006, so nothing changes; `CommerceDb` turns that into `WriteApprovalRequiredException`.
- `POST /query` then stores a `write` approval and returns 409 `write_approval_required` with the approval id and SQL. The browser shows a confirmation dialog; `POST /approvals/{id}/confirm` runs the SQL as `qm_writer` in a committed transaction (60 s timeout), and `POST /approvals/{id}/cancel` deletes the approval so it can never run. Approvals remain bound to the creating user and workspace and expire after 10 minutes.
- The assistant may write any PostgreSQL SQL. `validate_sql` reports `read` (columns and row count only, no values) or `write`; database errors go back to the model for up to two corrections. `execute_sql` (formerly `execute_readonly_sql`) creates a `write` approval for changing SQL, which opens the same dialog. MCP execution stays read-only and reports `write_requires_approval`.
- Results return the last result set of a script, capped at 1000 rows or 2 MB with `truncated`, plus `affectedRows`. PostgreSQL errors return 400 `database_error` with PostgreSQL's message.
- Database: `qm_writer` (no superuser, createdb or createrole) owns the `commerce` schema and its objects through `infrastructure/database/writer.sql`, which also grants `qm_reader` SELECT on all current and future commerce tables. `scripts/local-db.cjs` creates the role, writes `DEMO_WRITER_DATABASE_CONNECTION_STRING` to `.local/db.env`, runs `writer.sql` on every start and seeds `demo.sql` only once, so approved deletions are not restored on restart. Docker gets `QM_WRITER_PASSWORD` and the writer connection string.
- `CommerceDb.Schema` lists every table in `commerce`, including tables created through approved SQL.

Verification: after `node scripts/local-db.cjs` and loading `scripts/env.ps1`, `dotnet test -c Release` passed 101 tests (new: any CTE/subquery read runs directly, database errors are reported, writes need confirmation, nothing runs before confirmation, cancelled approvals cannot be confirmed, `COMMIT;` inside SQL cannot let `qm_reader` write, assistant `execute_sql` produces a write approval). In `frontend`, `npm run lint`, `npm run build` and `npx vitest run src` passed (run from `C:\...`; a lowercase drive letter makes Vitest load twice). Live opt-in check with `gemini-3.5-flash-lite`: a window-function read (4.9 s) ran directly; a CREATE TABLE + INSERT returned 409, the table did not exist before confirmation and had one row after it; a DELETE returned 409, was cancelled, could not be confirmed afterwards and left the row in place. Demo row counts remained 5000 orders and 15000 order lines.

Outstanding: Playwright was not rerun and has no case for the confirmation dialog; `scripts/permissions.cjs` asserts seed row counts, which approved writes can change.

## Retrieval with Gemini embeddings, schema context, example memory and stored values, 2026-12-13

- Embeddings use `gemini-embedding-001` (768 dimensions) through the OpenAI-compatible Gemini endpoint, in batches of up to 32 inputs, counted against the Gemini quota under their own model window. Failures fall back to full-text retrieval.
- Schema RAG: `KnowledgeIngestion.SyncSchema` stores one `schema-knowledge` asset per `commerce` table (columns, types, foreign keys, inbound references) before each question. The assistant receives the matching tables first, then the rest within a 6000-character budget.
- Example memory: when a user runs SQL that the assistant proposed (`/query` or a confirmed approval), `Examples.Remember` stores the question and SQL as a `sql-example` asset. Examples are used only when the question embedding is within `AI_RAG_EXAMPLE_MAX_DISTANCE` (default 0.15; measured: paraphrase 0.077, different questions on the same tables 0.23–0.35).
- Value hints: distinct values of text columns (up to 100 values of up to 60 characters, cached for 10 minutes and cleared after approved writes) are matched locally against the question with Turkish-insensitive folding, so "İstanbul" resolves to the stored `Istanbul`. No values are embedded.
- Value lists: for the chosen tables, columns with at most `AI_RAG_MAX_COLUMN_VALUES` (12) values are listed in the prompt, for example order statuses. This sends those values to the chat provider; set `AI_RAG_SHARE_COLUMN_VALUES=false` to stop it.
- Glossary entries remain the only citations.

Verification: `dotnet test -c Release` passed 110 tests (new: value-hint folding and matching, schema sync, a run SQL becomes a retrievable example, batched embedding calls). Live opt-in check with Gemini on a Release build: "İstanbul" (4.3 s, `Istanbul`), cancelled orders from Ankara (4.1 s, `status = cancelled`), card payments (1.7 s, `Card`), distinct customers in the last year (1.9 s) and a paraphrase (1.7 s) each needed one `validate_sql` step, and every proposed SQL ran.

Outstanding: Cloudflare Workers AI fallback for embeddings is not implemented; the example threshold is calibrated on five questions only; Playwright was not rerun.

## Interface refresh, 2026-12-13

- The assistant steps are a timeline (`AgentRun.vue`) with readable step names, durations, provider and tool chips and a running, done or failed status; the answer is a card with inline code and a copyable SQL block.
- Every other page uses the same card language: page icon and subtitle (`sub_*` i18n keys), card titles with icon tiles and count chips, banners for errors, notices and loading, empty states, accordion lists with dates and SQL previews, a schema grid with column types, a two-pane MCP playground, stat tiles and member rows in settings and administration, and checkable report cards for dashboards. Dark-theme colours were added for the overview metric icons.
- No API, routing or data logic changed; button names, headings and labels used by the Playwright specs are unchanged.

Verification: in `frontend`, `npm run lint`, `npm run build` and `npx vitest run src` passed. A Playwright script repeating the `workspace.spec.ts` flow (register, run SQL, save a report, build a dashboard) against a local API and Vite server passed and captured every page in both themes without console errors.

Outstanding: `npx playwright test` itself was not run (it targets port 5173); the mobile layout was not checked visually.

## User-selected PostgreSQL databases, 2026-12-13

- A user connects a PostgreSQL database on the Databases page (host, port, database, login, SSL mode, then a schema chosen from the ones the login can use). The login is checked first and stored with AES-GCM under `DATA_ENCRYPTION_KEY`; it is never sent to AI services.
- Each connected database gets its own workspace (`TargetRegistration` has a unique `WorkspaceId`). Selecting a database selects that workspace, so history, saved queries, reports, dashboards, knowledge, SQL examples, approvals, conversations and the answer cache never mix between databases. Workspaces without a database keep using the synthetic demo; the selection is remembered in the browser.
- `CommerceDb` resolves the database from the request (route `workspaceId`, or the workspace claim of an MCP grant): overview (`GET /workspaces/{id}/database`: tables, estimated rows, sizes, version), schema explorer, relationships, SQL editor, EXPLAIN, approvals, MCP tools and the assistant all work on it. The search path is the chosen schema.
- The model sees only the schema of a connected database: stored-value hints and value lists are off, `validate_sql` returns column names and a row count, the commerce glossary and templates are not offered, and the system prompt tells the model not to guess stored values.
- Reads run in a READ ONLY transaction with the user's login. Because that login can usually write, SQL that could leave or loosen the transaction (COMMIT, BEGIN, SET, RESET, set_config, COPY, DO, CALL, dblink, file and large-object functions…) is treated as a change and needs the same confirmation dialog (`SqlSafety`). Confirmed changes run in a READ WRITE transaction with the same login.
- `CUSTOM_DATABASE_ALLOW_PRIVATE_HOSTS` (default false) decides whether loopback and private network addresses are allowed; the application database can never be connected. The earlier administrator-configured `PrivateEndpoints` and the read-only `/connections` routes were removed; migration `UserDatabases` deletes their old registrations.

Verification: `dotnet tool run dotnet-ef database update --project src/QueryMind.Api` applied the migration. `dotnet test -c Release` passed 132 tests (new: address policy, SqlSafety statement checks, a connected database drives overview, schema, templates and queries, writes and transaction escapes need confirmation, histories stay separate, the application database and private hosts are refused). In `frontend`, `npm run lint`, `npm run build` and `npx vitest run src` passed. A browser walkthrough against a local API connected the demo database through the form as a user database (qm_reader login), showed its overview, schema and query results, and the assistant answered on it with Gemini without seeing values (it filtered with `ILIKE '%cancel%'`); the existing demo flow (register, run SQL, save a report, build a dashboard) still passed.

Outstanding: a connection's login cannot be edited and a connected database cannot be removed from the interface yet; name resolution is checked on every connection, but a DNS answer could still change between the check and the connect; only PostgreSQL is supported; a user-defined function that itself opens connections (for example through dblink) is not detected; Playwright specs were not run; ADR 0001 still describes the demo-only boundary.

Follow-up (same day): shared read-only servers such as the public RNAcentral database deny the type catalog Npgsql reads when connecting ("permission denied for table pg_proc"); such connections are retried without type loading (built-in types only, other types as text), remembered per server, database and login. For large schemas get_schema returns the table list with column counts when the full schema exceeds AI_MAX_TOOL_RESULT_CHARACTERS (default 8000), and every tool result is cut to that size with a note to the model. Verified: 135 tests passed; RNAcentral (297 tables in rnacen) connected, its overview, schema, relationships and a query returned, and the assistant found rnc_database through get_table_details and proposed SQL in 7.6 s.

## CI repair (2026-12-13)

- **Cause.** The GitHub Actions `verify` job failed in `scripts/smoke.mjs`. The script still expected `DELETE FROM orders` to return 400. Since the write-approval change, the API returns 409 `write_approval_required` with an approval id.
- **Fix: smoke check.** `smoke.mjs` now checks the 409 approval. It confirms the row count is unchanged, cancels the approval (204), and checks that confirming the cancelled approval returns 404. It still expects 400 for invalid SQL.
- **Fix: dropped clicks.** The e2e test "anonymous editor requires a session" was flaky. Startup held the busy flag until `/status` answered, so an early navigation click was dropped. Provider status now loads outside `operation()` (`frontend/src/App.vue`).
- **Local check.** `scripts/test.ps1` runs the same chain as `.github/workflows/ci.yml`. It starts the API on 5080 and Vite on 5173 when they are not running, then stops what it started.
- **Verification.** `powershell -File scripts/test.ps1` printed "All CI checks passed locally.":
  - dotnet test: 135 passed.
  - vitest: 2 passed.
  - Playwright: 4 passed.
  - permissions, evaluate, smoke, mcp-smoke and scan all passed.
- **Outstanding.** The CI run on GitHub must be confirmed after the branch is pushed. Docker build and image scan were not run locally.

## Always-on hosting preparation: Northflank + Neon + Cloudflare Pages, 2026-12-14

- **Target.** API on a Northflank Sandbox service (always on), PostgreSQL 17 + pgvector on Neon Free, frontend on Cloudflare Pages. Render's free service sleeps after 15 idle minutes; Oracle Always Free had no A1 capacity for the owner. Northflank requires a payment method for verification, which the owner accepted; FREE_TIER_SETUP.md records this.
- **Idle database traffic.** `IndexWorker` polled `IndexJob` every 15 s, which would keep a Neon compute awake (about 186 CU-hours a month against 100 included). It now waits on `IndexSignal`, which `POST /jobs/index` raises after committing a job. The worker still drains the queue at startup, every six hours, and one minute after a failed check. Generated connection strings use `Connection Idle Lifetime=60`, so the pool closes idle connections.
- **Neon setup.** `scripts/neon-setup.cjs` uses the owner connection string from `NEON_OWNER_URL` and does the following:
  - Creates `qm_app`, `qm_reader` and `qm_writer` with SQL, so they are not members of `neon_superuser`. Their passwords are kept in `.local/neon.json`.
  - Creates both databases, pgvector and the commerce demo (`demo.sql`, `writer.sql`).
  - Applies the EF migrations and `vector.sql` as `qm_app`.
  - Writes the runtime connection strings, with `SSL Mode=VerifyFull`, to `.local/neon.env`.
  - On a rerun it only resets passwords on existing roles, because restating NOSUPERUSER needs a superuser.
- **Other.** `Dockerfile` exposes 8080. `frontend/.node-version` pins Node 24 for Pages. DEPLOYMENT_GUIDE.md describes the three services and the variables, including `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, so the per-IP rate limit sees client addresses behind Northflank's load balancer.

Verification:

- After loading `scripts/env.ps1` with the local database running, `dotnet test -c Release` passed 136 tests. One test is new: `IndexSignalWakesOnceForQueuedJobsAndOtherwiseWaits`. `dotnet build -c Release` reported no warnings.
- `scripts/neon-setup.cjs` ran twice against a throwaway local PostgreSQL 17 cluster. The cluster's owner had LOGIN CREATEROLE CREATEDB and no superuser. For that copy only, SSL was off and the Neon host check was bypassed. pgvector was preinstalled in template1, because the local build does not mark it trusted, while Neon allows it.
  - `qm_reader` read 5000 orders. It was refused INSERT (read-only transaction) and refused CONNECT to `querymind_app`.
  - `qm_writer` could insert into `commerce` and was refused `querymind_app`.
  - `qm_app` owned the 19 tables, including `knowledge_embeddings`, and is neither superuser nor CREATEROLE.
- The Release API ran against that cluster with `log_statement=all`. `/health`, `/api/v1/overview` and `/api/v1/status` returned 200. After the startup queue check and those requests, the log showed no statements for about four minutes, and `pg_stat_activity` showed no open `qm_*` connections.

Outstanding:

- Not yet done on real services: provisioning, the TLS `VerifyFull` connection to Neon, Neon suspend and resume, the Northflank build and memory headroom on a 512 MB plan, Pages build with `VITE_API_ORIGIN`, CORS and `X-Forwarded-For` handling.
- Bearer-token keys are still stored in the container, so each redeploy signs users out.
- Playwright was not rerun.

## CI image source, 2026-12-17

- **Cause.** Both `QM-6` runs on 2026-12-16 stopped at "Initialize containers": Docker Hub answered the pull of the public `pgvector/pgvector:pg17` image with "authentication required - incorrect username or password". The workflow configures no registry credentials, and the same workflow passed on 2026-12-13. No project step ran. Why Docker Hub refused the pulls is not known.
- **Change.** `ci.yml` pulls the image from `mirror.gcr.io`, which needs no login. `docker-compose.yml` is unchanged.
- **Verification.** Anonymous manifest requests to both registries returned 200 with the same digest, `sha256:5b07d56d…0739061`.
- **Outstanding.** The CI run must be confirmed on GitHub after the push.

## Public deployment and README, 2026-12-17

- **Live.** Frontend https://querymind-clx.pages.dev (Cloudflare Pages), API `https://p01--querymindservice--v6x7hvwccsbc.code.run` (Northflank, Europe West, 512 MB), PostgreSQL on Neon.
- **README.** Rewritten for the current behaviour: unrestricted SQL with confirmation for changes, connected databases, the hosted services and the 30-day AI confirmation. DEPLOYMENT_GUIDE.md no longer uses `querymind.pages.dev` as an example, because that site belongs to someone else.

Verification: live `/health`, `/api/v1/status` (Gemini and Groq listed) and `/api/v1/overview` returned 200. A CORS preflight was accepted from the Pages origin and from none of five other origins tried. Chromium loaded the public overview with data and no console errors. All relative README links resolve.

Outstanding: registration, sign-in, queries and the assistant on the live site; Neon suspend and resume; memory use under load; client addresses behind the load balancer. ARCHITECTURE.md and PRIVATE_CONNECTIONS.md still describe the earlier restricted design.
