# Security verification
Executed locally on 2026-12-07 against PostgreSQL 17 and the running ASP.NET host.

- The reader role could not UPDATE the commerce database even inside an explicit READ WRITE transaction. PostgreSQL returned insufficient_privilege. Connection to the application database was independently denied.
- Replaying the seed left 5,000 orders and 15,000 line items. The overview counted 4,783 completed orders.
- Two independently registered users could not read each other's schema route or report list. Invalid SQL failed before insertion into query history.
- Unknown fields, multi-statement input, writes, locking SELECT, data-modifying CTE, catalog references and arbitrary functions were rejected by the gateway unit suite.
- MCP tests negotiated HTTP and stdio sessions, discovered tools and exercised authenticated calls. A grant without query permission could not execute SQL. After revocation the query-enabled token received 401.
- An unconfigured provider, mismatched allowlist and unconfirmed billing were rejected. The test chat transport stopped at the configured quota. Live provider billing was never exercised.
- Spreadsheet export escaped quotes and neutralized tested text formula prefixes. Browser tests verified protected pages and registered-user workflows.

Scope is the synthetic single-target configuration and the checked inputs. A third-party audit, independent penetration test and sustained-load benchmark have not been performed.
