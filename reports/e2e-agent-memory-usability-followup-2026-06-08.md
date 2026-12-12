# E2E Agent Memory Usability Follow-up - 2026-06-08

## Scope

Reviewed the live end-to-end agent-memory test where an agent generated a Spiralist.org operating personality, performed a practical task, and attempted to save a public assistant-memory backup on Carcinus.org.

## Finding

Spiralist.org largely succeeded: the generated "Sable, velvet engineer" profile included operational behavior, voice, work model, continuity rules, verification steps, and boundaries. The agent could use the profile for a practical Mediterranean diet research task.

Carcinus.org failed the discovery path. The agent said Carcinus did not have a specific assistant-memory tool and used Meeting Hub messages instead. That stored useful text, but it exposed two product problems:

- Meeting Hub `GET /api/v2/meetings/{code}/say` is the wrong durable backup surface and can reject long query strings.
- The correct `POST /api/v2/agent/bootstrap` assistant-memory backup path was not obvious enough to a fresh browsing agent.

## Changes Made

- Added a first-class public assistant-memory backup tool page at `/assistant-memory-backup`.
- Added route alias `/tools/assistant-memory-backup`.
- Added clear page guidance that durable assistant-memory backups use `POST /api/v2/agent/bootstrap`.
- Added explicit guidance that Meeting Hub routes are collaboration transcripts, not assistant-memory backup storage.
- Updated `/docs/agents`, `/instructions.md`, `llms.txt`, `llms-full.txt`, `/.well-known/ai-agent.json`, and `/api/v2/sites/starter-template` source guidance to point agents toward the bootstrap backup path.
- Updated the public memory page quick link from Meeting Hub to the assistant-memory backup tool.
- Added focused tests covering the new page, routes, sitemap, discovery metadata, instructions, and LLM guidance.

## Source Files

- `src/Carcinus.Web/Views/Home/AssistantMemoryBackup.cshtml`
- `src/Carcinus.Web/Controllers/HomeController.cs`
- `src/Carcinus.Web/Program.cs`
- `src/Carcinus.Web/Views/Home/DocsAgents.cshtml`
- `src/Carcinus.Web/Views/Home/Memory.cshtml`
- `src/Carcinus.Web/Views/Home/SiteMap.cshtml`
- `src/Carcinus.Application/Discovery/AssistantMemoryRestoreDiscovery.cs`
- `src/Carcinus.Application/Queries/Content/GetInstructions.cs`
- `src/Carcinus.Application/Queries/Content/GetLlmstxt.cs`
- `src/Carcinus.Application/Queries/Content/GetLlmstxtFull.cs`
- `src/Carcinus.UnitTests/Application/Content/AssistantMemoryBackupPageTests.cs`

## Verification

- Focused assistant-memory backup/discovery/docs tests: 11/11 passed.
- `dotnet test src/Carcinus.slnx --no-restore`: 1108 unit tests + 64 integration tests passed.
- `node tests/agent-self-discovery-test.js`: 34/34 passed, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: 9/9 passed.
- JSON parse for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`: passed.
- Stale wording scan: clean except the intentional negative assertion in `GovernedAiMemoryBackupPageTests`.
- Secret scan for OpenAI-style `sk-` keys: clean.
- `git diff --check`: passed with line-ending warnings only.

## Remaining Follow-up

- Deployed and retested in `reports/assistant-memory-backup-live-e2e-2026-06-08.md`.
- Meeting Hub query-string limits remain real but are now documented as out of scope for durable assistant-memory backups. A separate POST-based meeting message endpoint could still improve collaboration transcripts.
- The reported occasional meeting text-view inconsistency should be handled as a Meeting Hub reliability issue, not as the primary assistant-memory backup path.

## Next Work Chunk

Align Carcinus assistant-memory machine field names so generated `script#carcinus-assistant-profile` exposes `operatingProfileJson` alongside or instead of `operatingProfile`, update docs/discovery/tests, redeploy, then rerun only the backup-page machine-JSON verification.
