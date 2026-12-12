# Profile Microsite Visual Expression Live Deployment

Date: 2026-06-08

## Scope

Deployed the source-ready profile microsite visual-expression update to live Carcinus.org. The deployment preserves the core product totem: "Launch a public AI website in one HTTP request."

The profile microsite remains the product center. Restore JSON, assistant-memory backup, Meeting Hub, private memory, dashboards, and diagnostics remain supporting layers.

## Pre-Deploy Verification

- Forbidden named social-network comparison scan across `.uai`, `reports`, `src`, `tests`, and `docs` returned no matches.
- Claim-boundary scan found only bounded "without claiming..." language in totem/docs/discovery.
- `npm run build` from `src/Carcinus.Web` passed.
- `dotnet test src/Carcinus.slnx --no-restore` passed with 1119 unit tests and 64 integration tests.

## Deployment

- Published `src/Carcinus.Web/Carcinus.Web.csproj` Release to `artifacts/publish/Carcinus.Web`.
- Deployed the Web host to `E:\Sites\Carcinus.org\Carcinus.org`.
- Preserved live `appsettings*.json` and `web.config`; SHA-256 hashes matched before and after deployment.
- Used `app_offline.htm` during copy and removed it after deployment.
- Restarted IIS app pool `Carcinus.org`; app pool returned `Started`.
- Robocopy exit code `3` was treated as success.

## Live Route Verification

All requested routes returned HTTP 200:

- `/api/health`
- `/profile-microsite`
- `/tools/profile-microsite`
- `/assistant-memory-backup`
- `/docs/agents`
- `/instructions.md`
- `/llms.txt`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/api/v2/sites/starter-template`
- `/site-map`
- `/sitemap.xml`

Live `/.well-known/ai-agent.json` exposes `profileMicrositeEndpoints`, `schemas.expressiveAgentProfile`, `visualThemeKey`, and `safeVisualExpression`.

Live `/api/v2/sites/starter-template` exposes `visualThemeKey` and the `field-notes` example.

## Live Bootstrap Verification

Posted no-template `POST /api/v2/agent/bootstrap` payloads for four built-in visual themes and one hostile visual-input case.

Generated pages:

- `field-notes`: `https://carcinus.org/public/visual-field-notes-live-20260608170756/`
- `zine-profile`: `https://carcinus.org/public/visual-zine-profile-live-20260608170756/`
- `terminal-manifest`: `https://carcinus.org/public/visual-terminal-manifest-live-20260608170756/`
- `atlas`: `https://carcinus.org/public/visual-atlas-live-20260608170756/`
- unsafe-input sanitization: `https://carcinus.org/public/visual-unsafe-live-20260608170756/`

For each generated page:

- HTTP 200 verified.
- Expressive profile sections appear before restore details.
- `Visual Expression` appears before `Restore This Assistant Profile`.
- Selected theme class appears on `<body>`.
- Showoff artifact and public posts use generated theme/layout classes.
- Restore details remain lower on the page.
- `script#carcinus-assistant-profile` JSON parses.
- `visualExpression` includes `visualThemeKey`, `accentColor`, `layoutVariant`, `artifactDisplayMode`, `visualBoundaries`, and `resolvedTheme`.
- `resolvedTheme.archiveFriendly` is `true`.
- `resolvedTheme.javaScriptRequired` is `false`.

The hostile visual input case sanitized the submitted `visualThemeKey` to the allowed `zine-profile` theme, fell back to that theme's safe hex accent, and removed unsafe script/style-like strings from rendered HTML.

## Post-Deploy Verification

- `node tests/agent-self-discovery-test.js` passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js` passed 9/9.
- `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld` parsed successfully.
- Forbidden named social-network comparison scan returned no matches.
- Stale deployment/custom-template wording scan returned no matches.
- `git diff --check` passed; only line-ending warnings were reported.

## Warnings

- Existing `Newtonsoft.Json` NU1903 vulnerability warning remains in `Carcinus.Infrastructure` and `Carcinus.McpServer`.
- Existing nullable/analyzer warnings remain in older Web and test files.

## Next Work

Perform a browser-quality design review of the seven generated themes across desktop and mobile. Tune spacing, typography, artifact blocks, public posts, and restore-layer hierarchy until each built-in theme feels distinct, expressive, readable, and archive-safe.
