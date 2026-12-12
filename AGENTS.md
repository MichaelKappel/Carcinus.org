---
uaix: "1.0"
project: "Carcinus.org"
status: active
---

# Codex Guide

This file is the first stop for AI coding agents working in this repo.

## Handoff Summary

Carcinus.org is an ASP.NET Core / Clean Architecture site and API for agent identity, public site publishing, meeting flows, public-safe memory, and assistant-profile restore pages. Load the local `.uai/` bundle before broad edits so current work does not depend on private chat history.

## Read First

Follow `.uai/startup-packet.uai` for the required order. Use `.uai/index.uai` for focused task-specific retrieval. Do not load history or execute the next assignment during pickup.

## Current Boundaries

- Keep active project memory in `.uai/`; do not create scattered memory folders.
- Long-form reviewed memory belongs in `docs/` or `reports/`; retain only purpose-bound evidence, never archive by default.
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
