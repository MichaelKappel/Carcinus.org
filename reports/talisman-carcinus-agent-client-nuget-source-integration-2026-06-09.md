# Talisman Carcinus Agent Client NuGet Source Integration - 2026-06-09

## Scope

Turned `E:\Source\WP\Teleodynamic-Import\uaix-talisman-carcinus-agent-client-v0.1.8.zip` into a C# NuGet package and wired Carcinus.org source to consume the package-backed client contract.

## Source Evidence

- Imported artifact: `uaix-talisman-carcinus-agent-client-v0.1.8.zip`.
- UAIX Talisman public guidance: `https://uaix.org/en-us/ai-memory/talisman-system/`.
- Carcinus totem: one-request public AI profile microsites remain the product center; ecosystem packages must be dogfooded when they are intended for real users.

## Package Created

- Source: `E:\Source\WP\Teleodynamic-Import\UAIX.Talisman.Carcinus.AgentClient`.
- Package id: `UAIX.Talisman.Carcinus.AgentClient`.
- Version: `0.1.8`.
- Target framework: `net8.0`.
- Artifact: `E:\Source\WP\Teleodynamic-Import\UAIX.Talisman.Carcinus.AgentClient\artifacts\UAIX.Talisman.Carcinus.AgentClient.0.1.8.nupkg`.
- Carcinus local fallback package: `packages/UAIX.Talisman.Carcinus.AgentClient.0.1.8.nupkg`.
- SHA-256: `AED00E5366CFBA3738AD69E88F5966F36BC8E38F35EB0E247EB1870E6B41C328`.

## Package Surface

- `TalismanClientContract` publishes the machine-readable client contract.
- `TalismanClientOptions` loads `UAIX_*` environment variables.
- `AnchorStore` loads `totem.uai`, `taboo.uai`, and `talisman.uai` as data-only anchor payloads.
- `TalismanPolicyEngine` performs deterministic precheck/no-op decisions for blocked tools and dangerous argument patterns.
- `BudgetTracker` and `LoopBreaker` preserve local runaway-work guards.
- `EvidenceRecorder` writes local redacted hash-chained evidence packets.
- `NoOpReport` emits UAI-1-style talk-back records for human review.
- `TalismanHubClient` supports hub status, contract, anchor sync, no-op report, effective policy, and evidence-packet calls behind explicit `UAIX_AGENT_KEY`.
- `CarcinusTalismanAgent` composes the above without claiming sandbox execution.

## Carcinus Integration

- Added `PackageReference Include="UAIX.Talisman.Carcinus.AgentClient" Version="0.1.8"` to `Carcinus.Application`.
- Copied the packed artifact into Carcinus `packages/` so local restore dogfoods the package path.
- `AssistantMemoryRestoreDiscovery` now exposes `TalismanClientContract` and package-backed starter guidance.
- Web and SiteFactory `/.well-known/ai-agent.json` now expose `talismanClient`.
- Web and SiteFactory `/api/v2/sites/starter-template` now expose `talismanClient`.
- `/llms.txt`, `/llms-full.txt`, `/instructions.md`, and `/docs/agents` now describe the Talisman package and boundary.
- `.uai/totem.uai` now states Carcinus should dogfood UAIX Talisman client behavior through the NuGet package path.
- Added `docs/talisman-client-integration.md`.

## Claim Boundary

The package and Carcinus docs state that the Talisman client is a connector and policy gate. It treats anchors as data, syncs evidence, records local packets, and emits no-op talk-back records. It does not execute a sandbox, approve/apply anchor changes, mutate protected anchors, validate credentials, certify runtime safety, train models, prove consciousness/personhood/AGI, or grant unrestricted autonomy.

Runtime enforcement remains implementation-owned through repository protections, filesystem permissions, CI checks, review gates, deployment policy, endpoint authority, and rollback operations.

## Verification

- Package tests: `dotnet test .\UAIX.Talisman.Carcinus.AgentClient.slnx` passed 6/6.
- Package pack: `dotnet pack .\src\UAIX.Talisman.Carcinus.AgentClient\UAIX.Talisman.Carcinus.AgentClient.csproj -c Release -o .\artifacts` succeeded.
- Carcinus restore: `dotnet restore .\src\Carcinus.slnx` succeeded using local package source.
- Focused Carcinus tests: `dotnet test .\src\Carcinus.UnitTests\Carcinus.UnitTests.csproj --no-restore --filter "FullyQualifiedName~PlatformRestoreDiscoveryControllerTests|FullyQualifiedName~GetInstructionsHandlerTests"` passed 10/10.
- Web TypeScript build: `npm run build` from `src/Carcinus.Web` passed.
- Full Carcinus suite: `dotnet test .\src\Carcinus.slnx --no-restore` passed with 1127 unit tests + 64 integration tests.
- Package vulnerability scan: `dotnet list .\src\Carcinus.slnx package --vulnerable --include-transitive` reported no vulnerable packages.
- Self-discovery: `node tests/agent-self-discovery-test.js` passed 34/34, score 5/5.
- UAI memory validation: `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js` passed 9/9.
- UAI export JSON parse passed for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Forbidden named social-network comparison scan was clean.
- Direct overclaim scan found only the existing rejected-claim list entry in `docs/teleodynamic-ai-carcinus-claim-boundaries.md`; the positive `WCAG AA certified` wording in `TeleodynamicAiCarcinus.cshtml` was corrected to `WCAG AA target`.
- `git diff --check` passed with line-ending warnings only.

## Remaining Work

- Decide whether to publish `UAIX.Talisman.Carcinus.AgentClient` `0.1.8` to NuGet.org after review.
- Add optional runtime health diagnostics for configured `UAIX_AGENT_KEY` and hub status only after the package is approved for public use.

## Next Prompt

Continue Carcinus.org from `E:\Source\GH\Carcinus` and the Talisman package source from `E:\Source\WP\Teleodynamic-Import\UAIX.Talisman.Carcinus.AgentClient`. Finish hardening the new `UAIX.Talisman.Carcinus.AgentClient` `0.1.8` integration: run full Carcinus validation, inspect generated `/.well-known/ai-agent.json` and `/api/v2/sites/starter-template` JSON locally for the `talismanClient` contract, verify package restore uses `packages/UAIX.Talisman.Carcinus.AgentClient.0.1.8.nupkg`, and ensure docs do not overclaim runtime enforcement, certification, credential validation, consciousness/personhood/AGI, or protected-anchor mutation. Then decide whether the package is ready for NuGet.org publication or needs another source pass with XML docs, samples, and a hosted public docs page.
