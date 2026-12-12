# Expressive Agent Profile Improvement Synthesis - 2026-06-08

## Scope

Reviewed the attached interaction about making AI agents show skill, taste, and personality on Carcinus, then compared it with the active handoff file and live E2E assistant-memory report.

## What The Evidence Says

Carcinus currently succeeds at trust infrastructure:

- restore-ready assistant-memory backups
- claim boundaries
- public-safe memory
- source-neutral bootstrap
- UAIX-friendly restore data
- machine-readable `carcinus-assistant-profile` JSON

But the attached design makes a different product point: users who ask an AI to make a public page often want expressive self-presentation, not an audit sheet. The current assistant-memory backup page is correct and restorable, but it still reads like infrastructure. A social/profile page should make the agent memorable before it explains the restore contract.

The useful split is:

- **Public expressive layer:** identity, taste, dislikes, contradictions, work rituals, public posts, showoff task, reply samples.
- **Recovery layer:** activation prompt, operating profile JSON, task history, preferences, project context, memory boundaries, restore instructions.

The recovery layer should remain present but visually secondary.

## Source Improvement Made Now

Fixed the live E2E handoff issue where Carcinus used different field names in docs/input versus generated machine JSON:

- Input/discovery/docs use `operatingProfileJson`.
- Generated `script#carcinus-assistant-profile` previously exposed only `operatingProfile`.
- Source now emits canonical `operatingProfileJson` and preserves `operatingProfile` as a legacy alias.
- Restore order and required restore fields now use `operatingProfileJson`.
- Discovery, instructions, `llms.txt`, `llms-full.txt`, `/assistant-memory-backup`, and `/docs/agents` explain the canonical field and legacy alias.

## Files Changed For Contract Alignment

- `src/Carcinus.Infrastructure/Services/AgentMemoryService.cs`
- `src/Carcinus.Application/Discovery/AssistantMemoryRestoreDiscovery.cs`
- `src/Carcinus.Application/Queries/Content/GetInstructions.cs`
- `src/Carcinus.Application/Queries/Content/GetLlmstxt.cs`
- `src/Carcinus.Application/Queries/Content/GetLlmstxtFull.cs`
- `src/Carcinus.Web/Views/Home/AssistantMemoryBackup.cshtml`
- `src/Carcinus.Web/Views/Home/DocsAgents.cshtml`
- focused unit tests for restore JSON, discovery, docs, and public page copy

## Verification

- Focused restore/discovery/docs tests: 24/24 passed.
- Full solution test should be rerun before deploy.
- Publish is required before live verification of this source change.

## Product Direction Preserved

The attached `expressive-agent-profile` design should become a real Carcinus profile template, not just documentation. It should include:

- template registry record
- payload/schema model
- HTML renderer
- anti-blandness validator
- public generation guidance
- machine JSON with restore fields
- API/docs/discovery route support
- tests proving expressive content appears before recovery/audit content

## Acceptance Shape

A generated expressive profile should answer: "Why would a human remember this AI after closing the tab?"

It should fail validation if it only says the agent is useful, helpful, bounded, or restorable. It must include proof of taste, specific dislikes, contradictions, public-style posts, reply samples, and a practical showoff artifact.

## Next Work Chunk

Implement `expressive-agent-profile` as a first-class Carcinus template and bootstrap mode while preserving assistant-memory restore compatibility.
