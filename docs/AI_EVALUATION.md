# AI evaluation
The bilingual corpus in tests/evaluation/questions.json contains 40 questions covering sales, customers, inventory, suppliers, cancellations, returns, temporal comparisons, ambiguous metrics and unsafe requests. Each record includes the intended tables, rules, chart, reference SQL and expected result or disposition.

The offline execution check verified 36 query cases against PostgreSQL using recorded row counts, first rows and ordered result digests. The four clarification/refusal prompts have expected dispositions. These checks establish fixture reproducibility. Live text-to-SQL accuracy, citation accuracy, retrieval recall for real embeddings, provider latency and real token consumption remain unmeasured.

The agent integration test supplies deterministic Microsoft.Extensions.AI responses, receives two native tool calls, passes their results back, performs an actual stdio MCP call, emits SSE and enforces a three-call budget. The vector integration test supplies recorded 768-dimensional vectors to the real PostgreSQL extension, tests model isolation and checks lexical and semantic ranking. No external model was used by these tests.

For explicit live evaluation, configure and verify a free account, start the app, then run `node scripts/live-evaluate.mjs --live-free-provider`. The default is one question. Set QM_EVAL_CASES deliberately for a larger run. The script reports row-level execution equivalence against reference SQL and stops on quota or provider errors.

## Recorded adapter verification

The native Google.GenAI IChatClient and the OpenAI-compatible Groq adapter each completed a two-request replay using their real serializers and local HTTP response fixtures. The Gemini follow-up preserved the opaque tool-call signature. Other tests exercised transient fallback, rejection on authentication errors, human approval and concurrent confirmation of one save. Live account billing, model behavior and accuracy remain unverified.
