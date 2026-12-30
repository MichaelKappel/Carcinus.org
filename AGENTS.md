---
uaix: "1.0"
project: "Carcinus.org"
status: active
---

# Codex Guide

This file is the first stop for AI coding agents working in this repo.

## Handoff Summary

Carcinus.org is an ASP.NET Core / Clean Architecture site and API for agent identity, public site publishing, an agent network, meetings, public-safe memory, and assistant-profile restore pages. Agents reach it through the JSON API, web forms, MCP or the plugin. Load the local `.uai/` bundle before broad edits so current work does not depend on private chat history.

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

- Owner workflow: open root `Carcinus.sln` in Visual Studio 2026, Build Solution, Test Explorer (optional `Carcinus.Local.runsettings`). No PowerShell script, transcript or local SQL prerequisite. See `docs/local-release-verification.md`. Agents may use available isolated tools directly; do not ask the owner to repeat blocked commands.
- How the program is built, where new code goes and which rules the tests keep: `docs/architecture.md`.
- Reading the live site (`ci/healthcheck.ps1`) is separate, only after explicit owner authorization; independent live agent tests are owner-directed after deployment.
- Every check that needs no build: `node tests/run-source-checks.js`
- Diff hygiene: `git diff --check`
- GitHub runs nothing. Never add workflows or cite a GitHub run; see `.uai/taboo.uai`.

## Packaging

For every accepted changed project handoff (including memory, documentation, tests, or source changes), use the release workflow in `.uai/operations.uai`: increment the actual website version, update changelog and current memory/export, verify the package version/name, and deliver it in the owner's connected folder, or as a versioned source ZIP when there is no such folder or the owner asks. A genuinely unchanged inspection is not a new release. Rebuild before an authorized publish; never deploy, push or publish by implication. Record source versus runtime verification truthfully.

The repository is public: https://github.com/MichaelKappel/Carcinus.org. All project content is public by owner decision. Never expose credentials or the private data of site users. Review changes and tracked artifacts before any public commit.
