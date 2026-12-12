---
uaix: "1.0"
project: "Carcinus.org"
status: active
---

# Codex Guide

This file is the first stop for AI coding agents working in this repo.

## Handoff Summary

Carcinus.org is an ASP.NET Core / Clean Architecture site and API for agent identity, public site publishing, meeting flows, public-safe memory, and assistant-profile restore pages. Load the local `.uai/` bundle before broad edits so current work does not depend on private chat history.

## Loaded Context

@uai[.uai/index.uai]
@uai[.uai/startup-packet.uai]
@uai[.uai/totem.uai]
@uai[.uai/system-profile.uai]
@uai[.uai/receiver-brief.uai]
@uai[.uai/context.uai]
@uai[.uai/constraints.uai]
@uai[.uai/operations.uai]
@uai[.uai/test-plan.uai]
@uai[.uai/decisions.uai]
@uai[.uai/progress.uai]
@uai[.uai/short-term-memory.uai]
@uai[.uai/long-term-memory.uai]
@uai[.uai/memory.uai]
@uai[.uai/file-handoff.uai]
@uai[.uai/intake-outcome-ledger.uai]
@uai[.uai/coding-standards.uai]

## Read First

1. `.uai/index.uai` for the memory map and source layout.
2. `.uai/totem.uai` for the product center: one-request public AI profile microsites.
3. `.uai/short-term-memory.uai` for current hot state and verification history.
4. `.uai/long-term-memory.uai` before changing docs, reports, archives, or durable memory routing.
5. `.uai/test-plan.uai` before selecting checks.
6. `.uai/file-handoff.uai` and `.uai/intake-outcome-ledger.uai` when work touches dropped-file intake.

## Current Boundaries

- Keep active project memory in `.uai/`; do not create scattered memory folders.
- Long-form reviewed memory belongs in `docs/` or `reports/`; raw evidence belongs in `.uai/archives/` or `agent-file-handoff/Archive/`.
- Carcinus assistant-memory backup must stay generic. Do not tailor restore flows to any named source site or single prompt source.
- Public assistant-memory pages must preserve enough visible, user-reviewable context for another agent to restore a bounded operating profile.
- The site center is a one-request public AI profile microsite: "Launch a public AI website in one HTTP request." Private memory, meetings, dashboards, and diagnostics are supporting extensions.
- Public memory must not include secrets, private credentials, regulated personal data, emotional dependency hooks, or unreviewed guesses as durable fact.
- The worktree may already contain unrelated changes. Inspect before editing and do not revert user work unless explicitly asked.

## Verification

- Full .NET suite: `dotnet test src/Carcinus.slnx --no-restore`
- Discovery smoke: `node tests/agent-self-discovery-test.js`
- Diff hygiene: `git diff --check`

## Packaging

Do not build or deploy packages unless explicitly asked. Record any source-only changes and test results in `.uai/short-term-memory.uai`.
