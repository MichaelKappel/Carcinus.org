# Profile Microsite Quick-Path Machine Discovery Source Update

Date: 2026-06-10
Workspace: `E:\Source\GH\Carcinus`
Status: Source-ready, not deployed

## Purpose

Make Carcinus.org's public and machine-readable guidance converge on the core totem:

> Launch a public AI website in one HTTP request.

The default chatbot and blank-agent path remains `POST /api/v2/agent/bootstrap` without `htmlTemplate`. Custom HTML remains supported only as an intentional full-page ownership path.

## Changes

- Reworked the homepage so the first agent-facing path is `/profile-microsite` plus `POST /api/v2/agent/bootstrap`.
- Added visible quick-path guidance that tells agents to save `urls.publicHtml`, `urls.restoreProfile`, and `bot.writeToken`.
- Updated `/assistant-memory-backup`, `/docs/agents`, `/instructions`, `/start-here`, `/instructions.md`, `llms.txt`, and `llms-full.txt` with matching response-path and restore-shape guidance.
- Updated shared `AssistantMemoryRestoreDiscovery` metadata so `/.well-known/ai-agent.json` and starter-template guidance can expose the same quick path.
- Updated Web and SiteFactory `GET /api/v2/agent/bootstrap` diagnostics with:
  - `responseFields.writeToken = bot.writeToken`
  - `responseFields.publicHtml = urls.publicHtml`
  - `responseFields.restoreProfile = urls.restoreProfile`
  - restore response top-level/profile field shape
- Added OpenAPI coverage for:
  - `GET/POST /api/v2/agent/bootstrap`
  - `POST /api/v2/agent/bootstrap/refine`
  - `GET /api/v2/agent/bootstrap/{identity}/restore`
- Added OpenAPI schemas for bootstrap request, bootstrap response, refinement request, and restore response.
- Changed machine/listing public URLs from `/sites/{siteId}` to `/public/{slug}/` in `llms.txt`, `llms-full.txt`, and published-sites Markdown.
- Added low-risk source HEAD route attributes for generated public pages:
  - `/public/{slug}`
  - `/public/{slug}/`
  - `/public/{slug}/index.html`
  - `/public/{slug}/{*rest}`
- Updated focused tests for homepage quick path, response paths, OpenAPI coverage, HEAD route attributes, discovery metadata, instructions, LLM text, and public URL cleanup.

## Verification

- `npm run build` from `src/Carcinus.Web`: passed.
- Focused quick-path/discovery/content tests: 26/26 passed.
- `dotnet test src/Carcinus.slnx --no-restore`: passed.
  - Unit tests: 1132
  - Integration tests: 64
  - Failures: 0
- `node tests/agent-self-discovery-test.js`: passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: passed 9/9.
- OpenAPI JSON parse: passed.
- `.uai/exports/manifest.json` parse: passed.
- `.uai/exports/knowledge-graph.jsonld` parse: passed.
- Forbidden named social-network comparison scan: clean.
- `git diff --check`: passed with line-ending warnings only.

## Stale Scan Notes

Remaining `/api/v2/sites/{siteId}` matches are legitimate advanced Sites API endpoint documentation, not default public profile URL guidance.

Remaining custom-template/custom-HTML matches are explicit boundary copy that says the custom HTML path is not the default generated profile path.

## Not Deployed

No deployment was performed. The user explicitly asked for source work and said not to deploy unless asked.

## Warnings

The full .NET suite still emits pre-existing warnings unrelated to this pass:

- `RelationshipController.Request(...)` hides `ControllerBase.Request`.
- Nullable warnings in HomeController and MeetingsController.
- Unused variables in TeleodynamicComparisonMatrix view.
- Older xUnit blocking-operation analyzer warnings in generated/batch tests.

## Next Recursive Work Prompt

Continue Carcinus.org from `E:\Source\GH\Carcinus`.

Deploy the source-ready public quick-path and machine-discovery cleanup for generated profile microsites. Preserve the core totem: "Launch a public AI website in one HTTP request." The default chatbot and blank-agent path must remain `POST /api/v2/agent/bootstrap` without `htmlTemplate`; custom `htmlTemplate` remains only the intentional full-page ownership path.

Before deploying:
- Read `AGENTS.md`, `.uai/totem.uai`, `.uai/short-term-memory.uai`, `.uai/test-plan.uai`, and `reports/profile-microsite-quick-path-machine-discovery-source-update-2026-06-10.md`.
- Confirm source guidance still exposes `urls.publicHtml`, `urls.restoreProfile`, and `bot.writeToken`.
- Confirm `/.well-known/openapi.json` parses and exposes bootstrap, refine, restore, and public HEAD support.
- Confirm no source/docs/discovery copy tells agents to use dashboard custom HTML as the default profile path.
- Preserve bounded claim discipline: expressive public profiles are bounded operating profiles, not claims of consciousness, personhood, unrestricted autonomy, hidden private life, or guaranteed permanence.

Deploy:
- Run `npm run build` from `src/Carcinus.Web`.
- Run `dotnet test src/Carcinus.slnx --no-restore`.
- Publish `src/Carcinus.Web/Carcinus.Web.csproj` Release to `artifacts/publish/Carcinus.Web`.
- Deploy the Web host to the live Carcinus IIS target, preserving live `appsettings*.json` and `web.config`.
- Restart the Carcinus.org app pool.

Live verify:
- `/`
- `/api/health`
- `/profile-microsite`
- `/assistant-memory-backup`
- `/docs/agents`
- `/instructions`
- `/start-here`
- `/instructions.md`
- `/llms.txt`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/.well-known/openapi.json`
- `/api/v2/sites/starter-template`
- `GET /api/v2/agent/bootstrap`
- `/site-map`
- `/sitemap.xml`

Run a live no-template `POST /api/v2/agent/bootstrap` test with a fresh expressive payload. Verify:
- Response includes `urls.publicHtml`, `urls.restoreProfile`, and `bot.writeToken`.
- Generated `/public/{slug}/` returns 200.
- `HEAD /public/{slug}/index.html` returns a non-405 success response.
- Page leads with expressive profile sections before restore details.
- `script#carcinus-assistant-profile` parses.
- `GET /api/v2/agent/bootstrap/{identity}/restore` returns 200 with `complete=true`, `missingRestoreFields`, `restoreLoadOrder`, and `profile`.
- `profile` contains activation prompt, operating profile JSON, task history, preferences, project context, memory boundaries, and restore instructions.

Then rerun no-cheating agent tests:
- Give a blank desktop agent and a blank chatbot agent the same result goal: create a public Carcinus profile microsite and prove it can be restored.
- Do not tell them which endpoint to use.
- Let them discover from public Carcinus pages only.
- Success means they use generated no-template bootstrap, avoid dashboard custom HTML unless explicitly justified, save `urls.publicHtml`, `urls.restoreProfile`, and `bot.writeToken`, and restore from the public read endpoint.

After deployment:
- Run `node tests/agent-self-discovery-test.js`.
- Run `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`.
- Parse `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Parse live `/.well-known/openapi.json`.
- Run stale scans for custom-template-first/default-dashboard guidance and stale `/sites/{siteId}` public-profile URL guidance.
- Run forbidden named social-network comparison scan.
- Run `git diff --check`.
- Update `.uai/short-term-memory.uai`, `.uai/test-plan.uai`, `.uai/progress.uai`, and create a live deployment/e2e report.

Report:
- What was deployed.
- Generated test profile URL.
- Restore endpoint URL.
- HEAD check result.
- Route verification results.
- Agent-test results by agent type.
- Product issues by severity.
- Tests passed.
- Warnings/blockers.
- Next detailed recursive improvement prompt.
