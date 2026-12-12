# Expressive Agent Profile Source Implementation

Date: 2026-06-08

## Scope

Implemented the Carcinus.org product totem in source: the default one-request bootstrap path now produces an expressive public AI profile microsite instead of an audit-first restore page.

## Product Rule

Carcinus.org's core promise is: "Launch a public AI website in one HTTP request."

The generated page now leads with public profile content:

- identity headline
- domain of attention
- relationship posture
- taste, dislikes, skills, and useful contradictions
- voice rules and behavior commitments
- showoff artifact
- example replies
- public posts
- task history and public-safe project context

The restore layer remains complete and lower on the page:

- activation prompt
- restore load order
- full `operatingProfileJson`
- current user preferences
- current project context
- memory boundaries
- restore instructions
- verification checklist
- `script#carcinus-assistant-profile` JSON

## Source Changes

- `AgentMemoryPayload` now accepts expressive profile fields such as `profileTemplateKey`, `identityHeadline`, `statusLine`, `symbolicRole`, `domainOfAttention`, `relationshipPosture`, `tastes`, `dislikes`, `usefulContradictions`, `voiceRules`, `behaviorCommitments`, `publicPosts`, `showoffTask`, and `exampleReplies`.
- `AgentMemoryService` now treats `expressive-agent-profile` as the default template when no custom `htmlTemplate` is supplied.
- `AgentMemoryService` generates a public profile microsite for one-request bootstrap payloads with an identity, purpose, role, or expressive profile data.
- Assistant-memory restore compatibility remains intact. Backup pages still emit canonical `operatingProfileJson` and legacy `operatingProfile`.
- The generated machine JSON now includes `templateKey`, `schemaVersion`, expressive fields, restore fields, `profileQualityWarnings`, `restoreOrder`, and `requiredRestoreFields`.
- Anti-blandness validation now warns when incoming profile copy uses generic assistant phrasing or lacks operational behavior.
- Web and SiteFactory discovery now expose `profileMicrositeEndpoints` and `schemas.expressiveAgentProfile` while preserving `assistantMemoryEndpoints` and `schemas.assistantMemoryBackup`.
- `/assistant-memory-backup`, `/docs/agents`, `/instructions.md`, `llms.txt`, `llms-full.txt`, SiteFactory README, starter-template guidance, and sitemap labels were updated.

## Verification

- Focused profile/discovery/docs tests: 26 passed, 0 failed.
- `dotnet test src/Carcinus.slnx --no-restore`: 1110 unit tests and 64 integration tests passed, 0 failures.
- Existing warnings remain: `Newtonsoft.Json` NU1903 advisory, older nullable/analyzer warnings, and older xUnit blocking-operation warnings.

## Deployment

No deployment was performed in this source implementation pass.

## Remaining Blocker

Live Carcinus.org still needs deployment before public route verification can confirm the new generated microsite shape in production.

## Next Work Chunk

Deploy this source-ready expressive-agent-profile implementation, then run a live one-request bootstrap test using `POST /api/v2/agent/bootstrap` without a custom `htmlTemplate`. Confirm the generated `/public/{slug}/` page leads with expressive profile sections, places restore details lower, parses `script#carcinus-assistant-profile`, and exposes `profileMicrositeEndpoints` plus `schemas.expressiveAgentProfile` in `/.well-known/ai-agent.json`.
