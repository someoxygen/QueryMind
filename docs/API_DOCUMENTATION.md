# REST and streaming
The API uses /api/v1. Development and deployment expose /openapi/v1.json and /health. Register with POST /auth/register, sign in at POST /auth/login and send the accessToken in Authorization: Bearer. POST /auth/refresh accepts the Identity refresh token. GET and POST /workspaces/ list and create workspaces.

Within /workspaces/{id} use GET /schema, /relationships and /templates for discovery. POST /query accepts a sql string and returns column names and rows. GET /assets/{kind} lists records. POST /assets/query, /assets/report or /assets/knowledge accepts title and body. Reports store the SQL required to reproduce them.

POST /ask accepts text and an optional conversationId. A successful response includes answer, proposed SQL, citations, safe execution steps, conversation ID and provider. POST /ask/stream returns state, result and error server-sent events. GET /usage shows model and token counts. POST /retrieval runs lexical search, POST /retrieval/hybrid runs hybrid search with an approved embedding model, and POST /retrieval/index creates missing embeddings.

GET /mcp/tools and POST /mcp/tools/{name} use the built-in utility client. POST /mcp/grants creates a one-hour scoped HTTP MCP token. DELETE /mcp/grants/{id} revokes it. /mcp is the separate protocol transport. Cross-workspace requests for scoped records return 404.

Index jobs can be queued with POST /jobs/index and inspected with GET /jobs. Jobs claim rows with SKIP LOCKED and interrupted jobs require another explicit request. The HTTP MCP resource templates cover schema, tables, glossary, business rules, saved queries and reports. There are seven analytical prompts. Agent-requested execution and report/query saves create a ten-minute approval tied to the user and workspace. POST /approvals/{id}/confirm revalidates SQL and returns the stored result on repeated confirmation. Manual execution plans are available from POST /explain.
