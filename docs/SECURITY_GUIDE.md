# Threat model
| Boundary | Control | Evidence |
|---|---|---|
| Browser → workspace | Identity bearer and database membership query | Two-user smoke tests |
| Model → SQL | Approved templates or reconstructed projections, metadata allowlist and size bounds | Gateway unit tests |
| Executor → commerce | Read-only transaction, isolated database, SELECT-only login | Direct UPDATE permission test inside READ WRITE |
| Browser → MCP | Expiring workspace grant, hashed credential, membership recheck and explicit query scope | Protocol smoke suite |
| MCP client → subprocess | Fixed assembly and fixed argument list | Tool discovery and arithmetic invocation |
| Application → cloud | Dated exact-model approval, billed account excluded, daily reservation, finite loop | Quota tests with fixture transport |
| Retrieval → model | Synthetic glossary allowlist and bounded metadata | Vector and retrieval tests |
| Exports → spreadsheet | Quote fields and neutralize leading formula characters | Vitest |

Development secrets live in ignored .local and .env files. Files inherit the current user's filesystem ACLs. Production credentials belong in server-side secret settings. Custom connection strings are never accepted over HTTP. Frontend tokens live in memory and are cleared at sign-out. The system stores no raw provider credentials in the application database. Public deployment requires operator review of the latest plans and a separate security review.
