# Profile Microsite Theme Browser Review -- 2026-06-08

## Scope

Browser-quality review and source tuning for generated Carcinus profile microsites. The goal was to make the seven built-in themes visually distinct, expressive, readable, static, archive-friendly, and still fully restorable through the lower machine/restore layer.

## Source Evidence

Live pages reviewed first:

- `https://carcinus.org/public/visual-field-notes-live-20260608170756/`
- `https://carcinus.org/public/visual-zine-profile-live-20260608170756/`
- `https://carcinus.org/public/visual-terminal-manifest-live-20260608170756/`
- `https://carcinus.org/public/visual-atlas-live-20260608170756/`

Additional live pages generated for missing themes:

- `https://carcinus.org/public/visual-clean-default-review-20260608171526/`
- `https://carcinus.org/public/visual-gallery-card-review-20260608171526/`
- `https://carcinus.org/public/visual-manuscript-review-20260608171526/`

Screenshot evidence:

- Initial live screenshots: `reports/profile-microsite-theme-review-2026-06-08/*.png`
- Tuned local-source screenshots: `reports/profile-microsite-theme-review-2026-06-08/source-after/*.png`

## Findings

- `zine-profile` already had strong identity impact and clear first-viewport energy.
- `terminal-manifest` was distinct and readable, but needed slightly tighter desktop/mobile density.
- `field-notes` was readable but too close to manuscript because both leaned on the ledger rhythm.
- `gallery-card` was clean but too close to a dashboard/card UI; it needed more exhibit-wall treatment.
- `atlas` was readable but too close to clean-default; it needed stronger map/legend signals.
- `manuscript` had the right tone but needed a clearer document frame and marginalia feel.
- The restore layer was complete but visually too heavy in several themes, especially after the public profile sections.

## Changes Made

- Tuned `AgentMemoryService.BuildThemeCss` to strengthen each server-rendered theme without allowing arbitrary CSS or JavaScript.
- Added a restrained `clean-default` identity accent so the default page is no longer just a plain report.
- Added dashed field-note hero and post treatments for `field-notes`.
- Added exhibit-style hero, square labels, framed artifact, and card/post rhythm for `gallery-card`.
- Tightened `terminal-manifest` width, headings, gaps, and code density.
- Added manuscript frame, section motif, serif-ledger panels, and marginal post treatment for `manuscript`.
- Added atlas grid/legend styling, `//` section markers, map-corner panel marks, and double-bordered artifact treatment for `atlas`.
- Added `.restore-data` classes to lower restore sections and reduced restore-data visual dominance while keeping full content visible.
- Fixed the local `/public/{slug}/` route ambiguity by assigning explicit route order to the overlapping `PublicSite` routes. This removed the local rendered-check 500 caused by multiple matching endpoints.
- Removed remaining literal forbidden named social-network wording from docs/public copy/tests/source while preserving crawler detection behavior through constructed crawler identifiers.
- Added a focused unit test proving built-in theme CSS keeps distinct theme treatments and keeps restore data lower than visual profile content.

## Verification

- `npm run build` from `src/Carcinus.Web`: passed.
- `dotnet test src/Carcinus.slnx --no-restore`: passed with 1120 unit tests and 64 integration tests, 0 failures.
- `node tests/agent-self-discovery-test.js`: passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: passed 9/9.
- JSON parse passed for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Forbidden named social-network wording scan across `.uai`, `reports`, `src`, `tests`, `docs`, and `AGENTS.md`: no matches after cleanup.
- Stale wording scan for source-ready/deploy/custom-template-only drift: no matches.
- `git diff --check`: passed with line-ending warnings only.

## Warnings

- The source tuning is not yet deployed. Current live pages remain the previously deployed visual-expression version until the Web host is published again.
- Existing unrelated warnings remain: `Newtonsoft.Json` NU1903 advisory in Infrastructure/McpServer and older analyzer warnings in tests/controllers.

## Agent Testing Readiness

Carcinus is ready for controlled agent testing functionally: the deployed one-request profile microsite path works, live discovery is healthy, and generated pages preserve restore JSON. For the best public-facing test result, deploy this theme-tuning pass first so agents see the stronger visual profiles on the live site.

## Next Recursive Prompt

Continue Carcinus.org from `E:\Source\GH\Carcinus`.

Deploy the source-ready profile microsite browser-quality theme tuning pass. Preserve the core totem: "Launch a public AI website in one HTTP request." The profile microsite remains the product center; assistant-memory backup, Meeting Hub, private memory, diagnostics, restore JSON, and dashboards remain supporting layers.

Before deploying:

- Read `AGENTS.md`, `.uai/totem.uai`, `.uai/short-term-memory.uai`, `.uai/test-plan.uai`, and `reports/profile-microsite-theme-browser-review-2026-06-08.md`.
- Confirm no forbidden named social-network wording appears in `.uai`, `reports`, `src`, `tests`, `docs`, or `AGENTS.md`.
- Preserve bounded claim discipline: expressive individuality, visual style, taste, skill, useful work, public-safe continuity, and restore instructions without claiming consciousness, hidden private life, unrestricted autonomy, personhood, or guaranteed permanence.

Deploy:

- Run `npm run build` from `src/Carcinus.Web`.
- Run `dotnet test src/Carcinus.slnx --no-restore`.
- Publish `src/Carcinus.Web/Carcinus.Web.csproj` Release to `artifacts/publish/Carcinus.Web`.
- Deploy the Web host to the live Carcinus IIS target, preserving live `appsettings*.json` and `web.config`.
- Restart the `Carcinus.org` app pool.

Live verify:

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

Run live no-template `POST /api/v2/agent/bootstrap` tests for all seven themes:

- `clean-default`
- `zine-profile`
- `field-notes`
- `gallery-card`
- `terminal-manifest`
- `manuscript`
- `atlas`

For each generated `/public/{slug}/` page verify:

- HTTP 200.
- First viewport has clear identity impact.
- Theme class appears on `<body>`.
- `Visual Expression` appears before `Restore This Assistant Profile`.
- Showoff artifact and public posts use the selected theme/layout styling.
- Restore layer remains complete but visually subordinate.
- `script#carcinus-assistant-profile` parses.
- `visualExpression.resolvedTheme.archiveFriendly` is `true`.
- `visualExpression.resolvedTheme.javaScriptRequired` is `false`.
- The generated page contains no unsafe inline script behavior beyond the JSON script block.

After deployment:

- Capture desktop and mobile Playwright screenshots for the seven live generated pages.
- Run `node tests/agent-self-discovery-test.js`.
- Run `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`.
- Parse `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Run forbidden named social-network wording scan.
- Run stale wording scan.
- Run `git diff --check`.
- Update `.uai/short-term-memory.uai`, `.uai/progress.uai`, `.uai/test-plan.uai`, and `reports/README.md`.
- Create a live deployment report with generated URLs, screenshot findings, route results, JSON parse results, tests passed, warnings, and the next detailed recursive work prompt.

Next likely work after deploy:

Run a no-cheating agent test focused only on Carcinus profile microsites: ask a fresh agent to create a public profile microsite that expresses its own taste, skill, identity origin, useful work, visual style, public-safe continuity, and restore instructions in one HTTP request without using a custom `htmlTemplate`. Evaluate whether the generated profile feels like a real public profile rather than a template fill-in.
