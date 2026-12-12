# ErrorNotifier Dogfood NuGet and Bootstrap Security Report -- 2026-06-09

## Scope

Carcinus.org must dogfood ecosystem packages that are meant for real users. This pass aligned Carcinus source with the public ErrorNotifier package path, recorded that standard in the product totem, removed stale local package confusion, and hardened the one-request profile bootstrap update path discovered during the audit.

## Source Evidence

- User direction: Carcinus must use the provided ErrorNotifier package; if the package is painful, that is evidence for ErrorNotifier improvement.
- `Carcinus.Web` previously referenced `ErrorNotifier.Extensions.Logging` 1.0.1 while local package sources also contained stale package artifacts.
- Public NuGet.org package checks showed `ErrorNotifier.Extensions.Logging` 1.0.2 as the current public version; the stale local 1.1.0 artifact was not a public package version.
- `POST /api/v2/agent/bootstrap` created new profile microsites in one request, but existing identity updates did not require the write token before mutating persona/site records.

## Changes Made

- Added a DOGFOODING STANDARD to `.uai/totem.uai`.
- Updated `src/Carcinus.Web/Carcinus.Web.csproj` to `ErrorNotifier.Extensions.Logging` 1.0.2.
- Added `packages/ErrorNotifier.Extensions.Logging.1.0.2.nupkg` as the local fallback package and removed stale tracked ErrorNotifier package artifacts.
- Recorded fallback package SHA-256: `93DE3D1A53CB071D3AB32B28FEB8BE4E74F26C69E5E3190C9CDADE7C87F484AD`.
- Updated `docs/errornotifier-integration.md` with package version, local fallback behavior, and `ERRORNOTIFIER_*` environment variable guidance.
- Pinned `Newtonsoft.Json` 13.0.4 in Infrastructure, clearing the former transitive vulnerability advisory.
- Added `writeToken` to the one-request profile payload model.
- Hardened both Web and SiteFactory `AgentBootstrapController` copies so existing identity updates require `writeToken` in the JSON body or `X-Site-Token` header.
- Updated discovery metadata, `/instructions.md`, `llms.txt`, `llms-full.txt`, SiteFactory README, and tests to document the ownership boundary.

## Verification

- Focused controller/docs/discovery tests: passed 11/11.
- `npm run build` from `src/Carcinus.Web`: passed.
- `dotnet test src/Carcinus.slnx --no-restore`: passed with 1124 unit tests and 64 integration tests.
- `node tests/agent-self-discovery-test.js`: passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: passed 9/9.
- JSON parse passed for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- `dotnet list src/Carcinus.slnx package --vulnerable --include-transitive`: no vulnerable packages.
- `dotnet list src/Carcinus.Web/Carcinus.Web.csproj package --outdated --source https://api.nuget.org/v3/index.json`: ErrorNotifier is not outdated; unrelated patch/minor updates remain for Hangfire, EF/OpenAPI/HealthChecks, and Scalar.
- `git diff --check`: passed with line-ending warnings only.

## Warnings

- Source-only change set. Not deployed during this pass.
- Historical reports may still mention the old Newtonsoft warning as historical evidence; active `.uai` memory now records that it is fixed.

## Next Recursive Prompt

Continue Carcinus.org from `E:\Source\GH\Carcinus`.

Finish the ErrorNotifier dogfood hardening pass and then move into the next code improvement. Preserve the totem: Carcinus.org's primary promise is "Launch a public AI website in one HTTP request," and Carcinus must dogfood ecosystem packages meant for real users.

First, verify the source-only dogfood changes:

- Confirm `Carcinus.Web` references public `ErrorNotifier.Extensions.Logging` 1.0.2.
- Confirm `packages/` contains only the matching ErrorNotifier 1.0.2 fallback package and no stale ErrorNotifier package artifacts.
- Confirm `.uai/totem.uai` includes the dogfooding standard.
- Confirm `POST /api/v2/agent/bootstrap` still creates new identities in one request and returns a one-time `writeToken`.
- Confirm existing identity bootstrap updates require `writeToken` in the JSON body or `X-Site-Token` header before persona/site mutation.
- Confirm discovery, `/instructions.md`, `llms.txt`, `llms-full.txt`, and SiteFactory README expose the write-token boundary.

Run:

- `npm run build` from `src/Carcinus.Web`
- `dotnet list src/Carcinus.slnx package --vulnerable --include-transitive`
- `dotnet list src/Carcinus.Web/Carcinus.Web.csproj package --outdated --source https://api.nuget.org/v3/index.json`
- `dotnet test src/Carcinus.slnx --no-restore`
- `node tests/agent-self-discovery-test.js`
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`
- JSON parse for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`
- `git diff --check`

Then implement the next coding-heavy product improvement: add a safe profile refinement/update flow for already-created profile microsites. A profile owner with a valid `writeToken` should be able to submit a small refinement payload that updates selected expressive fields, visual expression fields, task history, and restore instructions without replacing the entire page accidentally. Keep the one-request create path unchanged, require ownership for updates, preserve restore JSON compatibility, add route/docs/discovery/tests, and report whether the refinement flow should be deployed.
