# Architecture and trust boundaries
```mermaid
flowchart LR
 Browser --> API
 API --> Identity[(Application PostgreSQL)]
 API --> Gateway --> Reader[(Synthetic commerce PostgreSQL)]
 API --> Router --> Provider[Approved free AI]
 API --> MCP[Analytics tools]
```
The API hosts application modules in one process. Workspace membership controls every personal asset read or write. The server chooses the target database. The SQL gateway accepts a bounded grammar and audited aggregate templates. Database permissions provide a second boundary. Treat every model response and tool argument as user input. Protect session tokens against script injection and keep provider keys server-side. Public endpoints may return only aggregates over synthetic data.
