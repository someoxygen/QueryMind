# Workspace knowledge
Creating a workspace seeds eight bilingual business definitions. Upload text through the Knowledge base, or POST a title and Markdown body to /assets/knowledge. Long text is split into overlapping sections. POST /schema/refresh to add current demo table and column descriptions.

Lexical retrieval uses parameterized PostgreSQL full-text queries and workspace predicates. The hybrid endpoint computes a model-specific 768-dimensional embedding, queries pgvector cosine distance and fuses rankings by reciprocal rank. Run the synthetic schema refresh before the embedding index endpoint to include schema. Imported content remains local. Only application-authored synthetic material is eligible for cloud embedding.

The Windows setup installs PostgreSQL and a checksum-pinned community build of pgvector in .local. The published SHA-256 digest is verified before extraction. The pinned binary comes from the [Windows release](https://github.com/andreiramani/pgvector_pgsql_windows/releases/tag/0.8.6_17). The extension source and PostgreSQL license are available from [pgvector](https://github.com/pgvector/pgvector).
