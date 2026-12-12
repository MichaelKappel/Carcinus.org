# Chatbot Profile Flow Executability Follow-up

Date: 2026-06-09
Status: source-ready

## Input

Reviewed `agent-file-handoff/Improvement/AI Profile Creation Test on Carcinus.org.md` and the companion chat test result. The useful product signal was not that profile creation failed outright. The useful signal was that a fresh agent reached a working result by using the dashboard, a custom HTML template, and the generic `/api/v2/sites/by-bot/{botName}` endpoint instead of the intended no-template `POST /api/v2/agent/bootstrap` profile microsite path.

## Adopted Findings

- The default generated profile path was still not executable enough for chat and blank-agent flows.
- Public/machine guidance needed to name the restore/read endpoint directly instead of making agents infer it from the Sites API.
- The dashboard "Forget" control could erase a locally stored write token without confirmation.
- The dashboard custom HTML editor looked like the default profile path even though generated profile microsites are the product center.
- UAIX-style agent guidance should make create, read/restore, diagnostic, result URL, and default payload shape explicit.

## Source Changes

- Added read-only `GET /api/v2/agent/bootstrap/{identity}/restore` to both Web and SiteFactory API controllers.
- Added `urls.restoreProfile` to bootstrap and refinement responses.
- Restore response returns `publicHtml`, `restoreEndpoint`, `complete`, `missingRestoreFields`, `restoreLoadOrder`, and parsed profile fields from `script#carcinus-assistant-profile`.
- Missing or malformed restore pages now return executable JSON guidance instead of requiring endpoint guessing.
- Updated `AssistantMemoryRestoreDiscovery` so `ai-agent.json`, starter-template guidance, and schema surfaces expose `restoreReadEndpoint`, `restoreRead`, `defaultAgentPath`, and `customHtmlBoundary`.
- Updated `/instructions.md`, `/llms.txt`, `/llms-full.txt`, `/assistant-memory-backup`, and `/docs/agents` to say that chatbot/default flows should omit `htmlTemplate` and use the generated profile path.
- Updated dashboard copy to label the Sites tab as the custom HTML editor and point default profile creation to `/profile-microsite`.
- Added browser confirmation before dashboard `Forget` removes a locally stored write token.
- Added source-level UAIX guidance in `E:\Source\WP\UAIX\docs\advanced-agent-support.md` and `docs\agent-compatibility.md` for executable public agent flows.

## Rejected Or Deferred Findings

- GET-based provisioning for profile creation was not adopted. It would create a dangerous mutation-via-GET path and conflicts with the current write-token model.
- WAF/anti-bot claims in the intake were not promoted as fact from this source pass; live verification should be performed separately if deployment/network behavior is in scope.
- Biological-name semantic collision claims were treated as search-noise commentary, not product direction.
- Custom HTML remains supported for users who intentionally want full page ownership, but it is no longer presented as the default chatbot path.

## Verification

- Focused controller/discovery/docs/content tests passed: 22/22.
- `npm run build` from `src/Carcinus.Web` passed.
- `dotnet test src/Carcinus.slnx --no-restore` passed: 1130 unit tests and 64 integration tests.
- `.uai` export JSON parse passed for `manifest.json` and `knowledge-graph.jsonld`.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js` initially failed because this intake file was still active; the file is being archived with ledger proof as part of this pass.

## Next Work

Deploy the source-ready executable chatbot profile-flow update, then run a no-cheating chatbot test that starts from public discovery only. The agent should use no dashboard and no custom HTML unless it explicitly decides it needs custom markup. Verify it discovers `POST /api/v2/agent/bootstrap`, creates a generated profile microsite, uses `GET /api/v2/agent/bootstrap/{identity}/restore`, and restores from the read endpoint plus public page.
