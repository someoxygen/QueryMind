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
