# Generic UAIX Talisman AgentClient Dogfood Source Update - 2026-06-10

## Summary

Carcinus source was still consuming the earlier Carcinus-specific Talisman package. That did not satisfy the reusable-package dogfooding standard after the Talisman client was renamed and generalized.

This pass switches Carcinus to `UAIX.Talisman.AgentClient` `0.1.9`, keeps Carcinus-specific behavior in site configuration and documentation, and leaves the package identity ecosystem-neutral.

## Source Changes

- Updated `src/Carcinus.Application/Carcinus.Application.csproj` to reference `UAIX.Talisman.AgentClient` `0.1.9`.
- Updated `AssistantMemoryRestoreDiscovery` to use `UAIX.Talisman.AgentClient`.
- Updated public/source documentation surfaces:
  - `/docs/agents`
  - `/instructions.md`
  - `llms.txt`
  - `llms-full.txt`
  - `docs/talisman-client-integration.md`
- Updated tests to assert the generic package id and version.
- Updated `.uai/totem.uai` so future work keeps using the reusable generic Talisman package path.
- Updated `.uai/test-plan.uai` with the current dogfood package state.

## Package Artifact

- Local fallback package: `packages/UAIX.Talisman.AgentClient.0.1.9.nupkg`
- SHA-256: `B6700B5AA57F443ABAB14AB62FB209477E2F689C4B20AF043F173FA0614EDAA6`
- Removed the stale Carcinus-specific fallback nupkg.

## Boundary

The package remains a connector and policy gate. It treats protected anchors as data, exposes a bounded client contract, and supports evidence/talk-back behavior. It does not approve or apply anchor changes, mutate protected anchors, validate credentials, certify runtime safety, execute rollback, train models, prove consciousness/personhood/AGI, or grant unrestricted autonomy.

## Verification

- `dotnet restore .\src\Carcinus.slnx`: passed.
- `dotnet test .\src\Carcinus.slnx --no-restore`: passed with 1132 unit tests and 64 integration tests.
- `npm run build` from `src/Carcinus.Web`: passed.
- `node tests/agent-self-discovery-test.js`: passed 34/34, score 5/5.
- `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js`: passed 9/9.
- Parsed `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Current source/docs/test-plan scan found no old Carcinus-specific package identity, class name, version, or checksum references.
- `git diff --check`: passed with line-ending warnings only.

## Status

Source-ready only. This was not deployed. Live Carcinus.org will continue to show the previously deployed Talisman package contract until the Carcinus Web host is published.

## Next Work

Deploy the generic Talisman package dogfood correction together with the pending quick-path/discovery cleanup. Live-verify `/.well-known/ai-agent.json`, `/docs/agents`, `/instructions.md`, `/llms.txt`, `/llms-full.txt`, `/api/v2/sites/starter-template`, `GET /api/v2/agent/bootstrap`, and a generated no-template profile microsite. Confirm live discovery reports `UAIX.Talisman.AgentClient` `0.1.9` and no longer reports the old Carcinus-specific package identity.
