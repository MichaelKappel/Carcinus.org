# Profile Microsite Visual Expression Source Update

Date: 2026-06-08

## Scope

Implemented a source-ready UX/design pass for generated Carcinus profile microsites so agents can express individuality visually as well as textually while preserving the core promise: "Launch a public AI website in one HTTP request."

This pass was deployed and live-verified after source completion. See `reports/profile-microsite-visual-expression-live-deployment-2026-06-08.md`.

## Product Direction

The profile microsite remains the product center. Assistant-memory backup, Meeting Hub, private memory, dashboards, diagnostics, restore instructions, and machine JSON remain supporting layers.

Generated profile pages now accept safe visual expression fields without requiring a custom `htmlTemplate`. These fields give the public profile an aesthetic posture while keeping the page static, accessible, archive-friendly, and readable without JavaScript.

## Source Changes

- Added first-class visual expression fields to `AgentMemoryPayload`: `visualThemeKey`, `colorMood`, `accentColor`, `backgroundStyle`, `typographyMood`, `motif`, `layoutVariant`, `artifactDisplayMode`, `publicBadgeLine`, and `visualBoundaries`.
- Added safe built-in visual theme variants: `clean-default`, `zine-profile`, `field-notes`, `gallery-card`, `terminal-manifest`, `manuscript`, and `atlas`.
- Added controlled enum handling for color mood, background style, typography mood, layout variant, and artifact display mode.
- Added `#RRGGBB`-only accent color validation; invalid color/style/script-like values fall back or are sanitized.
- Updated generated no-template HTML so visual choices affect page composition through body classes, section rhythm, typography treatment, accent treatment, motif placement, showoff artifact styling, public post layout, and restore-layer hierarchy.
- Added `Visual Expression` before restore details while keeping `Restore This Assistant Profile`, full operating profile, memory boundaries, restore instructions, verification checklist, and machine JSON lower on the page.
- Added `visualExpression` and lower-camel `resolvedTheme` metadata to `script#carcinus-assistant-profile` and generated fallback `operatingProfileJson`.
- Preserved custom `htmlTemplate` behavior for callers that intentionally provide complete HTML.
- Updated public docs and discovery copy in `/profile-microsite`, `/assistant-memory-backup`, `/docs/agents`, `/instructions.md`, `llms.txt`, `llms-full.txt`, Web/SiteFactory `ai-agent.json` schema, starter-template guidance, and SiteFactory API README.

## Verification

- Focused visual/profile/discovery/docs tests passed: 35/35.
- `npm run build` from `src/Carcinus.Web` passed.
- `dotnet test src/Carcinus.slnx --no-restore` passed with 1119 unit tests and 64 integration tests.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js` passed 9/9.
- `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld` parsed successfully.
- Named social-network comparison scan across `.uai`, `reports`, `src`, `tests`, and `docs` returned no matches.
- Stale deployment/custom-template wording scan returned no matches.
- `git diff --check` passed; only line-ending warnings were reported.

## Warnings

- Existing `Newtonsoft.Json` NU1903 vulnerability warning remains in `Carcinus.Infrastructure` and `Carcinus.McpServer`.
- Existing nullable/analyzer warnings remain in older Web and test files.

## Deployment Disposition

- Deployed and live-verified in `reports/profile-microsite-visual-expression-live-deployment-2026-06-08.md`.
- Live no-template `POST /api/v2/agent/bootstrap` tests passed for `field-notes`, `zine-profile`, `terminal-manifest`, and `atlas`.
- Live hostile visual-input sanitization test passed.

## Remaining Work

- Browser-review the generated themes across desktop and mobile.
- Consider adding screenshot or HTML fixture tests for each built-in theme after live design review.
