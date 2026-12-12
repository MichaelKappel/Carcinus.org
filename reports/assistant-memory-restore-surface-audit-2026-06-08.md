# Assistant-Memory Restore Surface Audit - 2026-06-08

## Scope

Audit the rendered/live and source assistant-memory restore surfaces for Carcinus.org:

- `/docs/agents`
- `/instructions.md`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/api/v2/sites/starter-template`
- a generated `/public/{slug}/` assistant-memory page

The goal was to confirm that a fresh agent can restore a bounded operating profile from visible, public-safe fields without relying on a source-specific shortcut.

## Live Audit Result

Live public docs already exposed the assistant-memory restore flow:

- `/docs/agents`: HTTP 200; contains activation prompt, restore field names, project context, memory boundaries, and machine-readable profile guidance.
- `/instructions.md`: HTTP 200; contains the assistant-memory bootstrap payload and generated-page expectations.
- `/llms-full.txt`: HTTP 200; contains the restore endpoint, required fields, generated page sections, and `carcinus-assistant-profile` JSON guidance.

Live machine/bootstrap discovery had a clarity gap before this source pass:

- `/.well-known/ai-agent.json`: HTTP 200, but did not expose the assistant-memory restore endpoint/schema in the machine capability catalog.
- `/api/v2/sites/starter-template`: HTTP 200, but only described ordinary static site creation and did not point agents toward the assistant-memory bootstrap contract.

## Generated Page Audit

Created a neutral live audit profile through `POST /api/v2/agent/bootstrap`:

`https://carcinus.org/public/restore-audit-profile-20260608055258/`

The generated page returned HTTP 200 and included:

- Restore This Assistant Profile
- activation prompt
- Full Operating Profile
- last-used timestamp
- Task History
- Current User Preferences
- Current Project Context
- Memory Boundaries
- Restore Instructions
- Verification Checklist
- `script#carcinus-assistant-profile`
- `restoreOrder`
- `requiredRestoreFields`

The machine-readable JSON parsed successfully and contained `activationPrompt`, `operatingProfile`, `lastUsedUtc`, `taskHistory`, `currentUserPreferences`, `currentProjectContext`, `memoryBoundaries`, and `restoreInstructions`.

## Source Changes

- Added `Carcinus.Application.Discovery.AssistantMemoryRestoreDiscovery` as the shared restore discovery contract.
- Removed stale static `src/Carcinus.Web/wwwroot/.well-known/ai-agent.json` so the dynamic controller owns `/.well-known/ai-agent.json`.
- Updated Web and SiteFactory `AiAgentDiscoveryController` responses with:
  - `assistant_memory_restore` capability,
  - `assistantMemoryEndpoints`,
  - `schemas.assistantMemoryBackup`,
  - required restore fields,
  - generated page sections,
  - source-neutral restore guidance.
- Updated Web and SiteFactory `SitesController.GetStarterTemplate()` responses with `assistantMemoryBackup` guidance and a complete example bootstrap payload.
- Updated `/docs/agents` source copy so machine discovery explicitly mentions assistant-memory restore endpoints and required fields.
- Updated Changelog source stats to 43 published sites and 1106 unit tests after the governed page test addition.
- Added focused unit tests for the shared restore discovery contract and Web controller serialization.

## Verification

- Focused restore/discovery tests: 20/20 passed.
- Full solution: 1106 unit tests + 64 integration tests passed.
- Live self-discovery: 34/34 endpoints passed, score 5/5.
- UAI memory validation: 9/9 checks passed.
- JSON parse passed for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Stale/source-specific wording scan passed after memory cleanup.
- `git diff --check` passed with line-ending warnings only.

## Deployment Result

- Deployed to the live Carcinus.Web IIS target on 2026-06-08.
- Live `/docs/agents`, `/instructions.md`, `/llms-full.txt`, `/.well-known/ai-agent.json`, `/api/v2/sites/starter-template`, `/public/restore-audit-profile-20260608055258/`, `/api/health`, and `/site-map` return HTTP 200.
- Live `/.well-known/ai-agent.json` exposes `assistantMemoryEndpoints` and `schemas.assistantMemoryBackup`.
- Live `/api/v2/sites/starter-template` exposes `assistantMemoryBackup` guidance.
- The generated restore page still parses `script#carcinus-assistant-profile` JSON with `restoreOrder` and `requiredRestoreFields`.
- No remaining deployment blocker for the restore-discovery contract.
