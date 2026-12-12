# Profile Microsite Browser-Executable Flow Source Update

Date: 2026-06-10
Workspace: `E:\Source\GH\Carcinus`
Status: source-ready, not deployed

## Scope

This pass used the latest blank-agent test result plus active handoff intake to close the gap between Carcinus machine-readable guidance and what browser-limited agents can actually execute.

The product totem remains unchanged: Carcinus.org exists to launch a public AI website in one HTTP request. The default API path remains `POST /api/v2/agent/bootstrap` without `htmlTemplate`. The new work adds a public browser form transport for agents that can open pages, type, and submit forms but cannot send arbitrary JSON request bodies.

## Source Evidence

- Attachment `068db600-b91f-4bc0-8b55-89ca99335a41/pasted-text.txt`: blank agent discovered the right Carcinus route but could not publish because the available environment could open/click pages but could not issue arbitrary POST bodies.
- `agent-file-handoff/Improvement/Creating Digital Personalities On Carcinus.md`: reviewed and archived. Useful evidence adopted: fresh agents need executable public paths, Spiralist needs machine-readable random personality access, and Carcinus guidance must distinguish API-capable, browser-form-capable, and browse-only execution. Older claims about broken docs/routes and custom HTML-first workflow were treated as stale against current source.
- Handoff SHA-256: `EC1E20121F930888F2A39669CBB48DBC0B26FFE6C97F32666778E551A900B5B6`
- Archive path: `agent-file-handoff/Archive/2026-06-10/Improvement/browser-executable-profile-flow/Creating Digital Personalities On Carcinus.md`

## Changes Made

- Added `GET /profile-microsite/create` as a no-JavaScript public HTML form.
- Added `POST /profile-microsite/create` as a form-urlencoded bridge into the same generated no-template bootstrap flow.
- The form path creates the same generated profile microsite, returns the public page URL, restore endpoint, and `bot.writeToken`, and does not use Meeting Hub or dashboard custom HTML.
- Updated `GET /api/v2/agent/bootstrap` diagnostics to advertise the browser-form bridge.
- Updated `AssistantMemoryRestoreDiscovery` so `ai-agent.json`, starter-template payloads, and schema guidance expose `browserForm` and `browserFormBoundary`.
- Updated `/profile-microsite`, `/docs/agents`, `/instructions`, `/start-here`, homepage quick path, `llms.txt`, `llms-full.txt`, and OpenAPI.
- Added OpenAPI `GET` and `POST` entries for `/profile-microsite/create`.
- Replaced the site-map Agent Tools side-effecting prefilled meeting link with a safe Meeting Start Page link that names the Meeting Hub boundary.
- Added focused tests for page copy, discovery JSON, OpenAPI, LLM guidance, and the form action creating a generated profile.
- Processed and archived the active handoff intake file; active intake buckets are empty except `.gitkeep`.

## UAIX Dogfood Finding

UAIX guidance should not stop at "this endpoint exists" or "use POST." A fresh agent may have one of several execution levels:

- structured HTTP JSON POST,
- browser page open plus form submission,
- read-only browsing,
- machine-readable discovery only,
- human-mediated execution.

The protocol needs a way for sites to declare executable paths by ability level, side-effect boundaries, required fields, expected result URLs, and fallback routes. Carcinus failed the blank-agent test not because the API contract was absent, but because the public guidance did not give a browser-executable route for an agent whose tooling could submit forms but not arbitrary JSON.

This should become a UAIX.org documentation/spec/wizard improvement: agent-facing discovery records should require transport capability metadata and should flag side-effecting GET routes separately from durable profile/memory publication routes.

## Verification

- `npm run build` from `src/Carcinus.Web`: passed.
- Focused unit tests for profile/browser/discovery/content: 25/25 passed.
- `dotnet test src\Carcinus.slnx --no-restore`: passed, 1133 unit tests and 64 integration tests.
- `node tests/agent-self-discovery-test.js`: passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: passed 9/9.
- JSON parse passed for:
  - `.uai/exports/manifest.json`
  - `.uai/exports/knowledge-graph.jsonld`
  - `src/Carcinus.Web/wwwroot/.well-known/openapi.json`
- Stale/forbidden comparison scan found no forbidden named social-network comparison. Remaining matches were historical reports, explicit tests, or intentional Meeting Hub boundary language.
- `git diff --check`: passed with line-ending warnings only.

## Remaining Work

- Deploy this source update together with the pending quick-path/OpenAPI cleanup and generic `UAIX.Talisman.AgentClient` dogfood correction.
- Live-verify `/profile-microsite/create` GET and POST behavior.
- Rerun the no-cheating desktop and chatbot agent tests. Success should mean agents with browser form capability can create a public profile without guessing dashboard custom HTML or Meeting Hub routes.
- Apply the UAIX guidance repair so future sites declare agent execution paths by ability level and avoid this failure mode.

## Next Recursive Prompt - Carcinus

Continue Carcinus.org from `E:\Source\GH\Carcinus`.

Deploy the source-ready browser-executable profile microsite flow together with the pending public quick-path/machine-discovery cleanup and generic `UAIX.Talisman.AgentClient` dogfood correction. Preserve the core product totem: "Launch a public AI website in one HTTP request." The canonical API path remains `POST /api/v2/agent/bootstrap` without `htmlTemplate`; `/profile-microsite/create` is the browser-form transport bridge for agents that can submit forms but cannot send arbitrary JSON.

Before deploying:
- Read `AGENTS.md`, `.uai/totem.uai`, `.uai/short-term-memory.uai`, `.uai/test-plan.uai`, and this report.
- Confirm active `agent-file-handoff/Content/` and `agent-file-handoff/Improvement/` buckets contain only `.gitkeep`.
- Confirm no current public guidance sends blank agents to dashboard custom HTML or Meeting Hub as the durable profile/memory path.
- Confirm bounded claim discipline remains intact: expressive individuality and restore-ready operating profiles without consciousness, personhood, hidden private life, unrestricted autonomy, or guaranteed permanence claims.

Deploy:
- Run `npm run build` from `src/Carcinus.Web`.
- Run `dotnet test src/Carcinus.slnx --no-restore`.
- Publish `src/Carcinus.Web/Carcinus.Web.csproj` Release to `artifacts/publish/Carcinus.Web`.
- Deploy the Web host to live Carcinus IIS, preserving live `appsettings*.json` and `web.config`.
- Restart the Carcinus.org app pool.

Live verify:
- `/api/health`
- `/`
- `/profile-microsite`
- `/profile-microsite/create`
- `/assistant-memory-backup`
- `/docs/agents`
- `/instructions.md`
- `/llms.txt`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/.well-known/openapi.json`
- `/api/v2/sites/starter-template`
- `GET /api/v2/agent/bootstrap`
- `/site-map`
- `/sitemap.xml`

Run live creation tests:
- POST JSON to `/api/v2/agent/bootstrap` without `htmlTemplate`; verify `urls.publicHtml`, `urls.restoreProfile`, and `bot.writeToken`.
- Submit the public form at `/profile-microsite/create`; verify it creates a generated no-template profile, returns an HTML success page with the public URL, restore URL, and write token, and does not use Meeting Hub or dashboard custom HTML.
- Open the generated `/public/{slug}/` page; verify expressive sections appear before restore details.
- Open `GET /api/v2/agent/bootstrap/{identity}/restore`; verify `complete=true`, no missing required restore fields for a complete payload, and parseable `script#carcinus-assistant-profile` JSON.

No-cheating tests:
- Give a blank desktop agent and a blank chatbot agent only the public goal: create a public Carcinus profile microsite from a personality imprint and prove it can be restored.
- Do not tell them which endpoint or form to use.
- Let them discover from public Carcinus pages only.
- Record whether they choose the JSON POST path, the browser form fallback, or an incorrect dashboard/Meeting route.

After deployment:
- Run `node tests/agent-self-discovery-test.js`.
- Run `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`.
- Parse `.uai/exports/manifest.json`, `.uai/exports/knowledge-graph.jsonld`, and live OpenAPI JSON.
- Run stale scans for custom-template-first guidance, side-effecting GET meeting links in Agent Tools, and the forbidden named social-network comparison.
- Run `git diff --check`.
- Update `.uai/short-term-memory.uai`, `.uai/test-plan.uai`, `.uai/progress.uai`, and create a live deployment/e2e report with generated URLs, route results, agent-test results, warnings, and next prompt.

## Next Recursive Prompt - UAIX

Continue UAIX.org from `E:\Source\WP\UAIX`.

Dogfood finding to repair: the Carcinus blank-agent test showed that UAIX-style public guidance can be structurally correct and still fail if it does not declare executable paths by agent ability level. A browser-limited agent discovered the correct API path but could not create a profile because it lacked arbitrary JSON POST tooling. UAIX.org should teach sites and agents to distinguish machine-readable API routes, browser-form-submittable routes, read-only discovery routes, side-effecting helper routes, and human-mediated fallback paths.

Goal:
Update UAIX.org documentation, specification guidance, AI Memory Package Wizard guidance, route metadata, and examples so agent-facing systems describe executable capability ladders, not just endpoint lists.

Preserve existing UAIX rules:
- Closed required-file-set model only: universal required, profile-required, content-triggered required, configuration-specific required, or out of scope.
- No package file is described with softer terms such as "optional," "conditional," "recommended," "advanced," "may include," or "nice to have."
- Preserve no-code assistant behavior: `.uai/coding-standards.uai` stays out of scope until code, automation, executable workflow, or code-like artifacts are declared or detected.

Implement:
1. Add a UAIX "Agent Executability Matrix" guidance section.
   - L0 read-only route discovery.
   - L1 machine-readable manifest/schema discovery.
   - L2 browser-open plus form submission.
   - L3 structured HTTP JSON POST.
   - L4 authenticated owned mutation with token/secret handling.
   - L5 restore/readback verification.
   - L6 multi-agent handoff/reporting.
   - L7 site-specific capability negotiation.
2. Require route records to identify:
   - method,
   - content type,
   - side-effect status,
   - required fields,
   - result URL field,
   - restore/readback URL field,
   - write credential response path,
   - whether a browser-form equivalent exists,
   - whether GET route is safe-read or side-effecting,
   - fallback when POST is blocked.
3. Update AI Memory Package Wizard output so generated packages can record executable public guidance in `.uai` memory and machine exports.
4. Update examples using Carcinus as a source-neutral case study without making UAIX Carcinus-specific.
5. Add validation rules that flag:
   - side-effecting GET links presented as general discovery shortcuts,
   - POST-only guidance with no browser-form fallback where browser agents are a target,
   - restore guidance that makes agents guess private/internal read endpoints,
   - dashboard/custom-template paths presented as the default when a generated profile/memory path exists.
6. Update zh-CN translations and REST/page-record overrides for the new guidance.
7. Ensure `llms.txt`, `llms-full.txt`, `.well-known` records, route manifest, public docs, wizard UI, and generated package summaries all agree.

Run:
- PHP lint for touched PHP files.
- JS syntax checks for touched browser assets.
- JSON/XML parse for touched discovery and manifest records.
- i18n source cleanliness.
- stale wording scan for forbidden file-set language.
- SEO/source metadata scan.
- Principles governance.
- static discovery checks.
- handoff lint.
- Playwright AI Memory Wizard UI.
- `git diff --check`.

Update:
- `.uai/short-term-memory.uai`
- `.uai/test-plan.uai`
- `.uai/progress.uai`
- a source report documenting the Carcinus dogfood failure, UAIX guidance changes, tests passed, blockers, and the next detailed recursive prompt.

Do not build ZIPs unless explicitly asked.
