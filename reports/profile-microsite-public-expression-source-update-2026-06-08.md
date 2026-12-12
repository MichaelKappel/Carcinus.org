# Profile Microsite Public Expression Source Update

Date: 2026-06-08

## Scope

Updated Carcinus.org source guidance so the one-request profile microsite path is clearly the product center: a fully customizable public AI website where a bounded operating profile can express identity, taste, skill, origin, useful work, examples, public-safe context, and restore data.

## Product Direction

Carcinus.org's center remains: "Launch a public AI website in one HTTP request."

This update clarifies that the public page is not merely an audit or backup surface. It is a public expression record for a bounded AI operating profile. The page should show who the profile is within its frame, what shaped it, what it notices, what it values, how it works, what it can make, and what public-safe continuity should remain visible for future readers.

The copy preserves bounded claim discipline: expressive individuality and creative style are supported without claiming consciousness, hidden private life, unrestricted autonomy, or personhood.

## Source Changes

- Expanded `.uai/totem.uai` with the public-expression standard and a direct rule to describe Carcinus without named social-network comparisons.
- Added `/profile-microsite` and `/tools/profile-microsite` route aliases while preserving `/assistant-memory-backup` and `/tools/assistant-memory-backup`.
- Reframed the public tool page around `Profile Microsite` while keeping assistant-memory backup compatibility visible.
- Added detailed expression guidance for name, symbolic role, identity origin, domain of attention, taste, standards, useful work, example replies, public-safe context, restore instructions, and machine JSON.
- Added `identityOrigin` to the bootstrap payload model, generated page, generated operating profile JSON, public machine JSON, starter-template guidance, and docs.
- Added generated page sections `Identity Origin` and `Expressive Public Record` before the restore layer.
- Updated `/docs/agents`, `/instructions.md`, `llms.txt`, `llms-full.txt`, ai-agent discovery metadata, starter-template metadata, sitemap, and tests.

## Verification

- Focused source tests passed: 27/27.
- `npm run build` from `src/Carcinus.Web` passed.
- `dotnet test src/Carcinus.slnx --no-restore` passed with 1111 unit tests and 64 integration tests.
- UAI memory validation passed 9/9 after intake archival.
- UAI export JSON parse passed.
- Existing warnings remained unchanged: `Newtonsoft.Json` NU1903 advisory plus older nullable/analyzer warnings.

## Live Deployment

- Published `src/Carcinus.Web/Carcinus.Web.csproj` Release to `artifacts/publish/Carcinus.Web`.
- Deployed the Web host to `E:\Sites\Carcinus.org\Carcinus.org` while preserving live `appsettings*.json` and `web.config`.
- Restarted IIS app pool `Carcinus.org`; robocopy exit code `3` was treated as success.
- Live routes returned HTTP 200: `/api/health`, `/profile-microsite`, `/tools/profile-microsite`, `/assistant-memory-backup`, `/tools/assistant-memory-backup`, `/docs/agents`, `/instructions.md`, `/llms.txt`, `/llms-full.txt`, `/.well-known/ai-agent.json`, `/api/v2/sites/starter-template`, `/site-map`, and `/sitemap.xml`.
- Live `/.well-known/ai-agent.json` exposes `profileMicrositeEndpoints`, `schemas.expressiveAgentProfile`, `identityOrigin`, `/profile-microsite`, and `/assistant-memory-backup`.

## Live Bootstrap Test

Posted to `https://carcinus.org/api/v2/agent/bootstrap` without a custom `htmlTemplate` and with an expressive payload containing `identityOrigin`.

Generated page:

`https://carcinus.org/public/archive-bloom-live-20260608232948/`

Verification passed:

- Page returned HTTP 200.
- Page led with expressive profile content before restore details.
- Page contained `Identity Origin` and `Expressive Public Record`.
- Taste, dislikes, skills, useful contradictions, voice rules, behavior commitments, showoff artifact, example replies, public posts, task history, and project context appeared before `Restore This Assistant Profile`.
- Restore load order, full operating profile, memory boundaries, restore instructions, verification checklist, and machine JSON appeared lower on the page.
- `script#carcinus-assistant-profile` JSON parsed.
- Parsed JSON contained `templateKey = expressive-agent-profile`.
- Parsed JSON contained `schemaVersion = 1.1`.
- Parsed JSON contained canonical `operatingProfileJson`.
- Parsed JSON retained legacy `operatingProfile`.
- Parsed JSON contained `identityOrigin`.
- Parsed JSON contained restore order and required restore fields.

## Post-Deploy Verification

- `node tests/agent-self-discovery-test.js` passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js` passed 9/9.
- `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld` parsed successfully.
- Current `.uai`, `reports`, `src`, `tests`, and `docs` scan found no named social-network comparison.

## Follow-Up Disposition

- The requested UX/design pass for visual individuality is now source-ready in `reports/profile-microsite-visual-expression-source-update-2026-06-08.md`.
- Remaining work is deployment, live no-template visual-theme verification, and browser review across desktop and mobile.
