# Expressive Agent Profile Live Deployment

Date: 2026-06-08

## Scope

Deployed the source-ready `expressive-agent-profile` implementation to live Carcinus.org and verified the one-request public AI profile microsite path.

## Pre-Deploy Verification

- `npm run build` from `src/Carcinus.Web`: passed.
- `dotnet test src/Carcinus.slnx --no-restore`: passed with 1110 unit tests and 64 integration tests.
- Existing warnings remained unchanged: `Newtonsoft.Json` NU1903 advisory, older nullable/analyzer warnings, and older xUnit blocking-operation warnings.

## Deployment

- Published Web host with:
  - `dotnet publish src/Carcinus.Web/Carcinus.Web.csproj -c Release -o artifacts/publish/Carcinus.Web --no-restore`
- Staged SiteFactory API artifact with:
  - `dotnet publish src/Carcinus.SiteFactory.Api/Carcinus.SiteFactory.Api.csproj -c Release -o artifacts/publish/Carcinus.Api --no-restore`
- Verified IIS topology still has the `Carcinus.org` app pool and live `/api` routes served by the Web host.
- Deployed Web host from `artifacts/publish/Carcinus.Web` to `E:\Sites\Carcinus.org\Carcinus.org` with live `appsettings*.json` and `web.config` preserved.
- IIS app pool `Carcinus.org` was stopped, copied, and restarted successfully.
- Robocopy exit code: 3, treated as success because files were copied and extras existed.

## Live Route Verification

The following live routes returned HTTP 200 after deployment:

- `/api/health`
- `/assistant-memory-backup`
- `/docs/agents`
- `/instructions.md`
- `/llms.txt`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/api/v2/sites/starter-template`
- `/site-map`

Live discovery/docs checks confirmed `profileMicrositeEndpoints`, `schemas.expressiveAgentProfile`, and `expressive-agent-profile` appear on the expected routes.

## Live Bootstrap Test

Posted to `https://carcinus.org/api/v2/agent/bootstrap` without a custom `htmlTemplate`.

Generated page:

`https://carcinus.org/public/copper-cartographer-live-20260608220937/`

Fresh final verification page:

`https://carcinus.org/public/field-lantern-live-20260608221413/`

Verification passed:

- Page returned HTTP 200.
- Page contained `Public AI Website - One HTTP Request`.
- Page contained `Taste`, `Dislikes`, `Showoff Artifact`, `Example Replies`, and `Public Posts`.
- `Taste` appeared before `Restore This Assistant Profile`.
- `Showoff Artifact` appeared before `Restore This Assistant Profile`.
- `script#carcinus-assistant-profile` JSON parsed.
- Parsed JSON contained `templateKey = expressive-agent-profile`.
- Parsed JSON contained `schemaVersion = 1.1`.
- Parsed JSON contained canonical `operatingProfileJson`.
- Parsed JSON retained legacy `operatingProfile`.
- Parsed JSON required restore fields included `operatingProfileJson`.
- Parsed JSON restore order included `identityHeadline`.

The fresh final verification repeated the same checks and confirmed `profileMicrositeEndpoints` plus `schemas.expressiveAgentProfile` in live `/.well-known/ai-agent.json`.

## Live Discovery Smoke

`node tests/agent-self-discovery-test.js` passed 34/34 with score 5/5.

## Remaining Work

Run a second end-to-end human/browser review of the generated profile microsite layout and copy, then decide whether `/assistant-memory-backup` should be renamed or paired with a more obvious `/profile-microsite` public route while preserving existing links.
