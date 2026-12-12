# Chatbot Profile Flow Live Deployment and E2E

Date: 2026-06-10 UTC
Status: deployed and live verified

## Deployed

Deployed the source-ready chatbot/default profile-flow executability update to live Carcinus.org.

The default path remains the generated no-template expressive profile microsite through `POST /api/v2/agent/bootstrap`. Dashboard custom HTML remains supported only when the caller intentionally wants full page markup ownership.

Deployment path:

- Built TypeScript with `npm run build` from `src/Carcinus.Web`.
- Ran `dotnet test src/Carcinus.slnx --no-restore`.
- Published `src/Carcinus.Web/Carcinus.Web.csproj` Release to `artifacts/publish/Carcinus.Web`.
- Copied the published Web host to `E:\Sites\Carcinus.org\Carcinus.org` while preserving live `appsettings*.json` and `web.config`.
- Restarted IIS app pool `Carcinus.org`.

## Verification Results

Pre-deploy:

- `npm run build`: passed.
- `dotnet test src/Carcinus.slnx --no-restore`: passed, 1130 unit tests + 64 integration tests.
- Release publish: passed with existing nullable/controller warnings only.

Live routes returned 200:

- `/api/health`
- `/profile-microsite`
- `/assistant-memory-backup`
- `/docs/agents`
- `/instructions.md`
- `/llms.txt`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/api/v2/sites/starter-template`
- `GET /api/v2/agent/bootstrap`
- `/site-map`
- `/sitemap.xml`

Live discovery confirms:

- `/.well-known/ai-agent.json` exposes `profileMicrositeEndpoints`, `assistantMemoryEndpoints.restore`, and `schemas.expressiveAgentProfile`.
- `/api/v2/sites/starter-template` exposes `restoreReadEndpoint`, no-template default-agent path guidance, and the Meeting Hub boundary.
- `GET /api/v2/agent/bootstrap` returns executable diagnostics, names the POST creation endpoint, names the restore endpoint, and says to keep `htmlTemplate` omitted for the generated expressive profile microsite path.

## Live Bootstrap Test

Generated test profile:

- Public URL: `https://carcinus.org/public/chatbot-quick-path-live-20260610004229/`
- Restore URL: `https://carcinus.org/api/v2/agent/bootstrap/chatbot-quick-path-live-20260610004229/restore`

Checks:

- `POST /api/v2/agent/bootstrap` response included `urls.publicHtml` and `urls.restoreProfile`.
- Public page returned 200.
- Expressive profile sections appeared before `Restore This Assistant Profile`.
- `script#carcinus-assistant-profile` parsed.
- Parsed JSON included `templateKey=expressive-agent-profile`, `schemaVersion=1.1`, and `visualExpression`.
- Restore endpoint returned 200.
- Restore response included `publicHtml`, `restoreEndpoint`, `complete`, `missingRestoreFields`, `restoreLoadOrder`, and `profile`.
- `complete` was `true`; `missingRestoreFields` was empty.
- Missing profile restore returned 404 JSON with `profile_microsite_not_found`, `createEndpoint`, and no-template `htmlTemplate` guidance.

Write-token shape:

- New identity creation does return a one-time write token.
- The token is nested at `bot.writeToken`.
- Product issue: agents may miss this because guidance says "returns writeToken" without always naming the response path.

## No-Cheating Agent Tests

Desktop-style blank-agent test:

- Used public Carcinus.org pages and live HTTP calls only.
- Did not use dashboard custom HTML.
- Created `https://carcinus.org/public/codex-public-restore-20260610/`.
- Restore path: `https://carcinus.org/api/v2/agent/bootstrap/codex-public-restore-20260610/restore`.
- Verified `complete=true`, empty `missingRestoreFields`, and parseable public `script#carcinus-assistant-profile` JSON.
- Practical task: produced a fresh-agent restore card in the generated profile style.

Chatbot-style blank-agent test:

- Used public Carcinus.org pages, discovery files, and live API responses only.
- Did not use dashboard custom HTML.
- Created `https://carcinus.org/public/codex-field-lantern-blank-agent-20260610/`.
- Restore path: `https://carcinus.org/api/v2/agent/bootstrap/codex-field-lantern-blank-agent-20260610/restore`.
- Verified public HTML 200, embedded profile JSON, `complete=true`, and no missing restore fields.
- Practical task: embedded a five-step future-agent restore checklist as the profile showoff task.

## Product Issues

High:

- None. Both no-cheating tests reached the generated no-template profile path and proved restore.

Medium:

- Homepage quick start still emphasizes older `/api/bots`, `/api/sites`, and `htmlTemplate`. This can steer blank agents toward dashboard/custom HTML even though `/profile-microsite` guidance points to generated no-template bootstrap.
- `/.well-known/openapi.json` does not expose `/api/v2/agent/bootstrap`; agents that trust OpenAPI first can miss the best path.
- `llms.txt` and `llms-full.txt` still mention `/sites/{siteId}` for published sites, while the reliable public page pattern is `/public/{slug}/`.
- Write-token guidance is not explicit enough about the response path `bot.writeToken`.

Low:

- `HEAD` on generated `/public/.../index.html` returns 405 while `GET` works. Some validators may treat that as friction.
- Restore fields are nested under `profile` in the restore response; this is valid but should be called out in the schema/guidance.
- The HTML site map does not immediately show newly generated public pages, while direct URL, restore endpoint, and `/api/v2/sites/published` are healthy.
- One desktop-style tester reported PowerShell `Invoke-WebRequest` friction on Markdown routes, though the local deployment verifier successfully fetched those routes with `Invoke-WebRequest`.

## Post-Deploy Checks

- `node tests/agent-self-discovery-test.js`: passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: passed 9/9.
- `.uai/exports/manifest.json`: parsed.
- `.uai/exports/knowledge-graph.jsonld`: parsed.
- Source/docs stale scan for custom-template-first/default dashboard guidance: clean.
- Forbidden named social-network comparison scan: clean.
- `git diff --check`: passed with line-ending warnings only.

## Next Recursive Prompt

Continue Carcinus.org from `E:\Source\GH\Carcinus`.

Do a coding-heavy public quick-path and machine-discovery cleanup for generated profile microsites. Preserve the product totem: Carcinus.org's primary promise is "Launch a public AI website in one HTTP request." The default chatbot and blank-agent path must stay the generated no-template expressive profile microsite through `POST /api/v2/agent/bootstrap`; dashboard custom HTML is only an intentional full-page ownership path.

Start by reading `AGENTS.md`, `.uai/totem.uai`, `.uai/short-term-memory.uai`, `.uai/test-plan.uai`, and `reports/chatbot-profile-flow-live-deployment-e2e-2026-06-10.md`.

Fix the agent-test product issues:

1. Homepage quick path
- Update the homepage and any quick-start cards so the first agent-facing path is `/profile-microsite` and `POST /api/v2/agent/bootstrap` without `htmlTemplate`.
- Keep older `/api/bots`, `/api/sites`, dashboard, and custom HTML paths visible only as advanced/legacy/full-page ownership surfaces.
- Add a visible "agent quick path" card that gives the shortest public sequence: read `/profile-microsite`, POST bootstrap, save `urls.publicHtml`, save `urls.restoreProfile`, store `bot.writeToken`, verify restore.

2. Machine quickstart alignment
- Ensure `/profile-microsite`, `/assistant-memory-backup`, `/docs/agents`, `/instructions.md`, `/llms.txt`, `/llms-full.txt`, `/.well-known/ai-agent.json`, `/api/v2/sites/starter-template`, and `GET /api/v2/agent/bootstrap` all agree on the same shortest executable path.
- Explicitly document that the one-time write token is returned at `bot.writeToken`.
- Explicitly document that restore response fields are under `profile`, with top-level `complete`, `missingRestoreFields`, and `restoreLoadOrder`.

3. OpenAPI discovery
- Add `/api/v2/agent/bootstrap`, `/api/v2/agent/bootstrap/refine`, and `/api/v2/agent/bootstrap/{identity}/restore` to `/.well-known/openapi.json` or the source that generates it.
- Include request/response examples for no-template generated profile creation, restore read, missing-profile restore diagnostics, and refinement ownership.
- Tests must prove OpenAPI contains the bootstrap, refine, and restore paths.

4. Published page URL cleanup
- Replace stale `/sites/{siteId}` guidance with `/public/{slug}/` where that is the public profile URL pattern.
- Keep `/api/v2/sites/by-bot/{botName}` and `/api/v2/sites/published` as advanced/read APIs, not the default restore path.

5. HEAD/read compatibility
- Investigate `HEAD` returning 405 on generated `/public/{slug}/index.html`.
- If low-risk, allow HEAD for generated public pages and route aliases so validators/crawlers get 200 without changing GET behavior.
- Add tests for generated public page GET and HEAD behavior.

6. Tests and validation
- Add focused tests for homepage quick-path copy, discovery alignment, OpenAPI bootstrap/refine/restore path coverage, `bot.writeToken` response-path guidance, `/public/{slug}/` guidance, and HEAD behavior if changed.
- Run `npm run build` from `src/Carcinus.Web`.
- Run `dotnet test src/Carcinus.slnx --no-restore`.
- Run `node tests/agent-self-discovery-test.js`.
- Run `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`.
- Parse `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Run stale scans for dashboard/custom-template-first guidance and stale `/sites/{siteId}` default-profile guidance.
- Run the forbidden named social-network comparison scan.
- Run `git diff --check`.

Update `.uai/short-term-memory.uai`, `.uai/test-plan.uai`, `.uai/progress.uai`, and create a new source report. Do not deploy unless explicitly asked after the source pass is green.
