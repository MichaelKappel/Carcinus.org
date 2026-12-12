# UAIX Memory Sweep Report - 2026-06-10

## Scope

Refresh Carcinus.org `.uai` memory from the current UAIX AI Memory Package Wizard File Handoff guidance and remove hot-memory clutter without losing durable project facts.

Source guidance:
https://uaix.org/en-us/tools/ai-memory-package-wizard/#setup-file-handoff

## Wizard Rules Applied

- Active project memory lives in `.uai/`.
- Raw evidence lives in `.uai/archives/` or `agent-file-handoff/Archive/`.
- Machine exports live in `.uai/exports/`.
- Reviewed long-form documentation lives in `docs/`.
- Current reports live in `reports/`.
- Agent File Handoff active intake lives only in `agent-file-handoff/Content/` and `agent-file-handoff/Improvement/`.
- A memory refresh is incomplete while active intake files lack disposition and proof-of-use.
- Coding standards are required for this code-bearing project and belong in `.uai/coding-standards*.uai`.

## Intake Gate

Active intake buckets were inspected.

- `agent-file-handoff/Content/`: only `.gitkeep`.
- `agent-file-handoff/Improvement/`: only `.gitkeep`.
- No pending dropped-file intake remained.

## Cleanup Performed

- Compacted `.uai/short-term-memory.uai` into current source/live state, verification, boundaries, and next work.
- Compacted `.uai/progress.uai` into current deployed/source-ready milestones and deployment caution.
- Compacted `.uai/memory.uai` into durable project facts and moved full coding-standard detail back to `.uai/coding-standards*.uai` by reference.
- Compacted `.uai/file-handoff.uai` into current intake policy, bucket state, and receiver action.
- Updated `.uai/long-term-memory.uai` with current long-memory homes and known source/live drift.
- Rebuilt `.uai/index.md` as a clean ASCII memory map and removed stale/garbled solution tree text.
- Updated `docs/README.md` and `reports/README.md`.
- Updated `.uai/exports/manifest.json`, `.uai/exports/knowledge-graph.jsonld`, `.uai/exports/llms.txt`, and `.uai/exports/llms-full.txt` so machine exports reflect the same current state.
- Updated `tests/uai-teleodynamic-ai-carcinus-memory-validation.js` so validation checks the current memory architecture rather than obsolete 2026-06-08 wording.

## Current Source-Ready Work Preserved

- Public quick-path and machine-discovery cleanup remains source-ready, not deployed.
- Generic `UAIX.Talisman.AgentClient` `0.1.9` dogfood correction remains source-ready, not deployed.
- The next deployment should publish both together and verify live discovery.

## Current Long-Memory Routing

- Hot memory: `.uai/short-term-memory.uai`.
- Durable compact facts: `.uai/memory.uai`.
- Reviewed long-form docs: `docs/`.
- Current reports: `reports/`.
- Raw evidence: `.uai/archives/` and `agent-file-handoff/Archive/`.
- Machine exports: `.uai/exports/`.

## Verification

- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: passed 9/9.
- JSON parse for `.uai/exports/manifest.json`: passed.
- JSON-LD parse for `.uai/exports/knowledge-graph.jsonld`: passed.
- Active intake bucket check: passed, no active files outside `.gitkeep`.
- Current hot-memory stale scan: clean for old Talisman package identity and stale test counts. The only matching stale test-count text is in `.uai/intake-outcome-ledger.uai`, where it remains historical proof of a processed intake disposition.
- `git diff --check`: passed with line-ending warnings only.

## Next Work

Deploy the pending source-ready quick-path/discovery cleanup and generic Talisman package dogfood correction together. Then live-verify public/machine discovery and generated profile GET/HEAD behavior.
