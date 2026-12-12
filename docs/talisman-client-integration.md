# UAIX Talisman Client Integration

Carcinus consumes `UAIX.Talisman.AgentClient` `0.1.10` as the packaged .NET surface for UAIX Talisman protected-anchor client behavior.

The package is used to publish the Talisman client contract in platform discovery and starter guidance. It exists for rare protected-anchor governance where `.uai/totem.uai`, `.uai/taboo.uai`, and `.uai/talisman.uai` need external enforcement, no-op talk-back, evidence packets, human review, and rollback records.

## Package

```xml
<PackageReference Include="UAIX.Talisman.AgentClient" Version="0.1.10" />
```

Local fallback package:

`packages/UAIX.Talisman.AgentClient.0.1.10.nupkg`

SHA-256:

`721AE53B4D642B309136EADC1A2A43D6CA21F50D0B0643F74777398FE1B4D604`

## Boundaries

The package is a connector and policy gate. It treats anchors as data, can sync anchor checksums/content to a configured hub, records local hash-chained evidence packets, detects no-op conditions, and emits talk-back records for human review.

It does not execute a sandbox, approve or apply anchor changes, mutate protected anchors, validate credentials, certify runtime safety, train models, prove consciousness/personhood/AGI, or grant unrestricted autonomy.

Runtime enforcement remains implementation-owned: repository protections, filesystem permissions, CI checks, review gates, deployment policy, endpoint authority, and rollback operations.

## Discovery

Carcinus exposes package-backed Talisman metadata through:

- `/.well-known/ai-agent.json`
- `/api/v2/sites/starter-template`
- `/llms.txt`
- `/llms-full.txt`
- `/instructions.md`
- `/docs/agents`

The machine-readable `talismanClient` contract includes package id, version, required anchors, required anchor paths, hub routes, allowed scopes, forbidden scopes, and the UAIX Talisman System reference.
