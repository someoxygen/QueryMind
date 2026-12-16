# Free-tier verification
Reviewed official documentation on 2026-12-07. Provider pages describe service availability. Individual account billing, jurisdiction, model access and organization limits require administrator review before enabling a model.

| Service | Verification source | Deployment condition |
|---|---|---|
| Gemini | [Pricing](https://ai.google.dev/gemini-api/docs/pricing), [function calling](https://ai.google.dev/gemini-api/docs/function-calling) | In AI Studio create a key for an unbilled project. Check the exact model and modality in the free column. Review free-tier data use before sending synthetic questions. |
| Groq | [Free plan limits](https://console.groq.com/docs/rate-limits), [tool use](https://console.groq.com/docs/tool-use) | Check organization plan, model-specific limits and local tool support in console before creating a key. |
| Neon | [Plan details](https://neon.com/pricing) | Select Free. Current page lists 100 CU-hours monthly per project, 1 GB storage and 5 GB egress per project. Compute suspends after 5 idle minutes; the API must not poll the database. |
| Northflank | [Pricing](https://northflank.com/pricing) | Sandbox: 2 services, 2 jobs, 1 database, always-on compute, resources up to $20 a month (reviewed 2026-12-14). Requires a payment method for verification; the owner accepted this on 2026-12-14. Stay inside the Sandbox allowance. |
| Render | [Free services](https://render.com/docs/free) | Free instance only. Allow idle spin-down, cold starts and ephemeral files. Do not enable paid overages. |
| Cloudflare Pages | [Limits](https://developers.cloudflare.com/pages/platform/limits/) | Static assets and free subdomain. Check build and asset limits before publishing. |

Free tier describes a hosted service's billing terms. Open source describes the rights granted by a software license. Application token limits cannot guarantee provider-side billing. Do not add a payment method except Northflank's account verification, and never enable paid resources. Recheck commercial terms for the intended use before publishing. No account billing status or commercial entitlement has been certified by this research.

## Model and hosting evidence

On the review date, Google listed standard text input and output for gemini-3.5-flash-lite in its free tier. The model page lists function calling, structured output, a 1,048,576-token input limit and a 65,536-token output limit. Actual access, streaming behavior and combined capabilities require verification on the operator's account. The sample environment deliberately leaves the model field blank. [Model card](https://ai.google.dev/gemini-api/docs/models/gemini-3.5-flash-lite) · [Pricing](https://ai.google.dev/gemini-api/docs/pricing#gemini-3.5-flash-lite)

Google also listed standard text input for gemini-embedding-2 as free under the free tier and disclosed product-improvement use of free-tier data. Only synthetic schema and glossary entries are eligible for indexing. Groq documents organization-level limits and limited circumstances where inference inputs can be retained. Its public rate table alone does not establish a model entitlement for an individual free account. [Google embedding pricing](https://ai.google.dev/gemini-api/docs/pricing#gemini-embedding-2) · [Groq rate limits](https://console.groq.com/docs/rate-limits) · [Groq data handling](https://console.groq.com/docs/your-data)

Render describes Free as a preview and hobby environment. Its published limits include 750 instance-hours per workspace per month and spin-down after 15 minutes idle. Cloudflare Pages Free lists one concurrent build and 500 builds monthly. Review each account's bandwidth, build minutes, terms and commercial suitability before deployment. [Render Free](https://render.com/docs/free) · [Pages limits](https://developers.cloudflare.com/pages/platform/limits/)
