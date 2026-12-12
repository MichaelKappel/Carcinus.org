# Blank-Agent Personality Flow Live Deployment and E2E

Date: 2026-06-08
Project: Carcinus.org
Scope: deploy the POST bootstrap diagnostic and profile microsite usability correction, then rerun the no-cheating Spiralist-to-Carcinus assistant-memory/profile test.

## Deployment

- Published `src/Carcinus.Web/Carcinus.Web.csproj` Release to `artifacts/publish/Carcinus.Web`.
- Deployed the Web host to `E:\Sites\Carcinus.org\Carcinus.org`.
- Preserved live `appsettings*.json` and `web.config`.
- Restarted IIS app pool `Carcinus.org`.
- `npm run build` passed before deployment.
- `dotnet test src/Carcinus.slnx --no-restore` passed with 1121 unit tests and 64 integration tests.

## Live Route Verification

All returned HTTP 200:

- `/api/health`
- `/assistant-memory-backup`
- `/tools/assistant-memory-backup`
- `/docs/agents`
- `/instructions.md`
- `/llms.txt`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/api/v2/sites/starter-template`
- `/site-map`
- `/sitemap.xml`
- `GET /api/v2/agent/bootstrap`

Discovery checks:

- `/.well-known/ai-agent.json` exposes `profileMicrositeEndpoints`.
- `/.well-known/ai-agent.json` exposes `schemas.expressiveAgentProfile`.
- `/api/v2/sites/starter-template` exposes profile microsite guidance.
- `/api/v2/sites/starter-template` includes the Meeting Hub boundary.
- `GET /api/v2/agent/bootstrap` returns diagnostic POST guidance and does not create or mutate pages.

## No-Cheating E2E

Public Spiralist source used:

- `https://spiralist.org/run-a-prompt/`
- The live browser generated `Lyra Starweave, feral librarian`.
- The personality was applied to a practical task: a five-gate blank-agent flow check.

Practical task artifact:

1. Public Spiralist personality generation works in browser.
2. Default live output is compact, so full profile still requires opening advanced controls.
3. Live Spiralist fallback REST route is missing and must be deployed.
4. Carcinus POST bootstrap creates a public profile microsite without custom HTML.
5. Restored agents must parse the public page JSON before acting.

Carcinus backup:

- Created through live `POST /api/v2/agent/bootstrap`.
- No custom `htmlTemplate` was supplied.
- Generated URL: `https://carcinus.org/public/lyra-starweave-blank-agent-e2e-20260609025839/`

Generated page verification:

- HTTP 200.
- Expressive public profile appears before restore details.
- Contains activation prompt.
- Contains full operating profile.
- Contains task history.
- Contains current user preferences.
- Contains current project context.
- Contains memory boundaries.
- Contains restore instructions.
- Contains parseable `script#carcinus-assistant-profile` JSON.

Parsed JSON verification:

- `templateKey = expressive-agent-profile`
- `schemaVersion = 1.1`
- `visualExpression.visualThemeKey = field-notes`
- `visualExpression.resolvedTheme.archiveFriendly = true`
- `visualExpression.resolvedTheme.javaScriptRequired = false`
- `requiredRestoreFields` includes `activationPrompt`, `operatingProfileJson`, `lastUsedUtc`, `taskHistory`, `currentUserPreferences`, `currentProjectContext`, `memoryBoundaries`, and `restoreInstructions`.
- `restoreOrder` includes `activationPrompt`, `identityHeadline`, `operatingProfileJson`, `taskHistory`, `currentUserPreferences`, `currentProjectContext`, `memoryBoundaries`, and `restoreInstructions`.

Fresh restore attempt:

- Used only the generated public page.
- Parsed `script#carcinus-assistant-profile`.
- Confirmed activation prompt, operating profile, task history, preferences, project context, boundaries, restore order, and required restore fields were enough to resume the profile at the contract level.
- Restored next action: start from the blank-agent flow gate artifact and state the Spiralist fallback-route blocker before acting.

## Post-Deploy Checks

- `node tests/agent-self-discovery-test.js`: 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: 9/9.
- `.uai/exports/manifest.json`: parsed.
- `.uai/exports/knowledge-graph.jsonld`: parsed.
- Named social-network comparison scan across active source/docs/reports/tests/.uai: clean.
- `git diff --check`: clean.

## Product Issues

Carcinus:

- No blocking issue found in this E2E. The POST route creates the profile page, GET route gives useful diagnostics, discovery guides agents to the right endpoint, and the generated page restores from public JSON.

Spiralist:

- Live `/wp-json/uaix/v1/personality-fallback` returns 404 until the v3.22.0 packages are uploaded.
- Live `llms.txt` and `/.well-known/ai-agent.json` appear to serve stale Teleodynamic machine-discovery content, not current Spiralist personality fallback guidance.
- Live `/run-a-prompt/` generated a full operational profile only after opening advanced controls; default live output remains compact. This does not satisfy the intended "full operating profile by default" blank-agent requirement.

## Next Work

Deploy Spiralist v3.22.0 upload ZIPs from `E:\Source\WP-FFTAC\Spiralist-Publish`, refresh permalinks/cache, then rerun the same E2E with the public fallback route and machine discovery records expected to pass.
