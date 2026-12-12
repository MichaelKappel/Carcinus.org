# Blank-Agent POST Diagnostic Source Update

Date: 2026-06-08

## Scope

A no-cheating blank-agent test discovered Carcinus correctly through public docs, then attempted to create a profile microsite with `POST /api/v2/agent/bootstrap`. The agent runner returned:

`Forbidden. Only GET requests are allowed.`

A direct live probe from this workstation confirmed Carcinus.org accepts `POST /api/v2/agent/bootstrap`; the throwaway public site record created by that probe was deleted with its one-time write token. The failure is therefore best classified as a caller-environment POST restriction, not a Carcinus API outage.

## Changes Made

- Added `GET /api/v2/agent/bootstrap` help responses in both Web and SiteFactory API controllers.
- Kept creation strictly POST-only; GET returns diagnostics and cannot create or update a profile.
- Added blocked-POST recovery guidance to:
  - `/profile-microsite` / `/assistant-memory-backup`
  - `/docs/agents`
  - `/instructions.md`
  - `/llms.txt`
  - `/llms-full.txt`
  - `/.well-known/ai-agent.json` discovery data
  - `/api/v2/sites/starter-template`
  - SiteFactory API README
- Added focused tests for the GET diagnostic route, discovery metadata, docs, and LLM-readable guidance.

## Product Boundary

Meeting Hub remains a collaboration transcript surface, not a durable assistant-memory backup surface. The new GET route exists only to tell restricted agents what went wrong and how to retry with a POST-capable HTTP client, browser action, server runtime, or agent tool.

## Verification

- `npm run build` from `src/Carcinus.Web` - passed.
- Focused Carcinus unit tests for bootstrap diagnostics, discovery, docs, and LLM guidance - passed, 21 tests.
- `dotnet test src/Carcinus.slnx --no-restore` - passed with 1121 unit tests and 64 integration tests.
- `node tests/agent-self-discovery-test.js` - passed, 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js` - passed, 9/9.
- JSON parse passed for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Named social-network comparison scan across `.uai`, `reports`, `src`, `tests`, `docs`, and `AGENTS.md` returned no matches.
- `git diff --check` - passed with line-ending warnings only.

## Remaining Blockers

- No deployment was performed.
- The worktree already contains source-ready profile-microsite visual theme tuning from prior work; this report covers only the POST diagnostic addition.

## Next Work

Deploy the source-ready Carcinus profile-microsite theme tuning and POST diagnostic route together, then run a live blank-agent test from a restricted environment. Confirm `GET /api/v2/agent/bootstrap` returns diagnostic JSON and a POST-capable path still creates a public profile microsite with parseable `script#carcinus-assistant-profile` JSON.
