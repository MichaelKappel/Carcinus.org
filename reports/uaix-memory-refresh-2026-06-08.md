# UAIX Memory Refresh Report - 2026-06-08

## Scope

Refresh Carcinus.org local AI memory from the current UAIX AI Memory Package Wizard guidance at `https://uaix.org/en-us/tools/ai-memory-package-wizard/`.

## Wizard Guidance Applied

- Keep one predictable `.uai/` suite for active AI memory.
- Keep raw evidence in `.uai/archives/`.
- Keep machine exports in `.uai/exports/`.
- Keep reviewed long-form documentation and reports in `docs/` and `reports/`.
- Do not create a separate `memory/` folder, wiki folder, or scattered Markdown handoff files by default.
- Agent File Handoff intake is incomplete while active `agent-file-handoff/Content/` or `agent-file-handoff/Improvement/` files lack disposition and proof-of-use evidence.
- Project/developer packages require coding standards; this repository is a code-bearing ASP.NET Core/.NET/TypeScript project, so `.uai/coding-standards.uai` and stack-specific standards remain required.

## Changes Made

- Added root `AGENTS.md` in the prior pass and kept it as the active local entry point to `.uai/`.
- Added `.uai/long-term-memory.uai` as the active long-memory routing file.
- Added `docs/README.md` as the reviewed documentation index.
- Added `reports/README.md` as the current reports index.
- Added this report as current refresh evidence.
- Refreshed `.uai/index.md`, `.uai/system-profile.uai`, `.uai/startup-packet.uai`, `.uai/constraints.uai`, `.uai/operations.uai`, `.uai/test-plan.uai`, `.uai/file-handoff.uai`, `.uai/progress.uai`, `.uai/short-term-memory.uai`, and `.uai/exports/*` to reflect current live deployment/test facts.
- Added tracked `.gitkeep` placeholders for `agent-file-handoff/Content/` and `agent-file-handoff/Improvement/` so the empty intake buckets survive checkout.
- Refreshed `tests/uai-teleodynamic-ai-carcinus-memory-validation.js` so it validates current memory package structure while preserving the Teleodynamic AI v1.2.0 evidence.

## Intake Disposition

Five active `agent-file-handoff/Improvement/` files were byte-for-byte duplicates of reviewed copies already stored in `docs/`. The active duplicates were moved to:

`agent-file-handoff/Archive/2026-06-08/Improvement/uaix-memory-refresh/`

Archived files:

- `Carcinus Meeting Creation Feedback.md`
- `Carcinus UAIX Implementation Plan.md`
- `Carcinus.org_ Teleodynamic AI Analysis.md`
- `Teleodynamic AI_ Bleeding Edge Strategy.md`
- `Teleodynamics and Carcinus.org.md`

Each archived active copy matched the same-named `docs/` file by SHA-256 before move.

## Current Deployment Fact

The target architecture still keeps the API split as a planned/desired deployment shape, but the observed live IIS configuration on 2026-06-08 had only the `Carcinus.org` app pool and Web host target. No `Carcinus.Api` app pool, `/api` IIS application, or `E:\Sites\Carcinus.org\Carcinus.Api` target existed. Live `/api` routes were served by the Web host and verified healthy.

Do not create a separate `/api` IIS app or `Carcinus.Api` app pool during normal publish without explicit owner approval and a migration plan.

## Current Verification Baseline

- Focused generic assistant-memory restore/discovery tests: 20/20 passed.
- Full solution: 1106 unit tests + 64 integration tests passed.
- Live self-discovery: 34/34 endpoints passed, score 5/5.
- UAI memory validation: 9/9 current-memory checks passed.
- Post-publish live route checks passed for `/instructions.md`, `/docs/agents`, `/llms-full.txt`, `/api/health`, `/.well-known/ai-agent.json`, and `/site-map`.
- `git diff --check` passed with line-ending warnings only.

## Remaining Known Risks

- `Newtonsoft.Json` 11.0.1 advisory remains in Infrastructure/McpServer dependencies.
- Existing analyzer warnings remain in older controllers/tests.
- Live deployment topology differs from the earlier planned Web/API split; memory now records both the target architecture and the observed current state.
- Large historical docs remain as background evidence in `docs/`; they should be promoted into `.uai/`, code, release notes, or current reports only after review.
