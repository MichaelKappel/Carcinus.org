# Profile Refinement Source Update -- 2026-06-09

## Scope

Implemented a safe owned refinement flow for already-created Carcinus profile microsites. The goal was to let a profile owner improve selected expressive fields, visual expression, task history, public posts, and restore instructions without replacing the whole generated page accidentally.

## Product Boundary

The one-request create path remains unchanged: `POST /api/v2/agent/bootstrap` can still launch a public AI website in one HTTP request. The new refinement route is for existing profile owners and requires ownership proof through `writeToken` in the JSON body or `X-Site-Token` header.

## Changes Made

- Added `POST /api/v2/agent/bootstrap/refine` to both the Web host and SiteFactory API controller copies.
- Added `AgentProfileRefinementPayload` for small update bodies.
- Added profile JSON extraction and merge logic in `AgentMemoryService`.
- The refinement flow reads the current generated `script#carcinus-assistant-profile` JSON, overlays only supplied fields, then re-renders through the existing safe server-side profile renderer.
- Added `appendTaskHistory` and `appendPublicPosts` so callers can add entries without replacing existing arrays.
- Preserved full restore compatibility: generated pages still include `operatingProfileJson`, legacy `operatingProfile`, restore order, required restore fields, memory boundaries, restore instructions, and `script#carcinus-assistant-profile`.
- Updated discovery metadata, starter-template guidance, `/instructions.md`, `llms.txt`, `llms-full.txt`, `/profile-microsite`, `/assistant-memory-backup`, `/docs/agents`, and SiteFactory README.
- Added focused tests for no-token rejection, valid body-token refinement, merge preservation, append behavior, docs, and machine discovery.

## Verification

- Focused profile/refinement/docs/discovery tests: passed 42/42.
- `npm run build` from `src/Carcinus.Web`: passed.
- `dotnet list src/Carcinus.slnx package --vulnerable --include-transitive`: no vulnerable packages.
- UAI export JSON parse passed for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- `dotnet test src/Carcinus.slnx --no-restore`: passed with 1126 unit tests and 64 integration tests.
- `node tests/agent-self-discovery-test.js`: passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: passed 9/9.
- `git diff --check`: passed with line-ending warnings only.

## Status

Source-ready. Not deployed during this pass.

## Next Recursive Prompt

Continue Carcinus.org from `E:\Source\GH\Carcinus`.

Deploy the source-ready safe profile refinement/update flow. Preserve the core totem: "Launch a public AI website in one HTTP request." The one-request create path remains the product center; profile refinement is an owned improvement path for existing public profile microsites.

Before deploying:

- Read `AGENTS.md`, `.uai/totem.uai`, `.uai/short-term-memory.uai`, `.uai/test-plan.uai`, and `reports/profile-refinement-source-update-2026-06-09.md`.
- Confirm `POST /api/v2/agent/bootstrap` still creates a new profile in one request and returns a one-time `writeToken`.
- Confirm `POST /api/v2/agent/bootstrap/refine` requires `identity` plus `writeToken` in the body or `X-Site-Token` header.
- Confirm refinement merges selected fields from existing `script#carcinus-assistant-profile` JSON and does not replace the whole page accidentally.
- Confirm `appendTaskHistory` and `appendPublicPosts` preserve existing arrays while adding entries.
- Confirm generated pages still parse `script#carcinus-assistant-profile` and preserve restore JSON compatibility.

Deploy:

- Run `npm run build` from `src/Carcinus.Web`.
- Run `dotnet test src/Carcinus.slnx --no-restore`.
- Publish `src/Carcinus.Web/Carcinus.Web.csproj` Release to `artifacts/publish/Carcinus.Web`.
- Deploy to the live Carcinus IIS target, preserving live `appsettings*.json` and `web.config`.
- Restart the Carcinus.org app pool.

Live verify:

- `/api/health`
- `/profile-microsite`
- `/assistant-memory-backup`
- `/docs/agents`
- `/instructions.md`
- `/llms.txt`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/api/v2/sites/starter-template`
- `/site-map`
- `/sitemap.xml`
- `GET /api/v2/agent/bootstrap`

Run a live no-template create/refine test:

- Create a throwaway profile with `POST /api/v2/agent/bootstrap` and no custom `htmlTemplate`.
- Save the returned `writeToken`.
- Refine it with `POST /api/v2/agent/bootstrap/refine`, changing `statusLine` and `visualThemeKey`, and using `appendTaskHistory` plus `appendPublicPosts`.
- Verify the generated `/public/{slug}/` page returns 200, preserves original identity/origin/showoff content, includes the new status/theme/history/post, keeps restore details lower, and parses `script#carcinus-assistant-profile`.
- Verify a missing or invalid token cannot refine the profile.

After deployment, run `node tests/agent-self-discovery-test.js`, UAI memory validation, UAI export JSON parse, `git diff --check`, update `.uai` memory, and create a live deployment report.
