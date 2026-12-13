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
