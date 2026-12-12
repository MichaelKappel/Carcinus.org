# Governed AI Memory Backup Work Page Report - 2026-06-08

## Scope

Create a Carcinus-hosted public work page and implementation plan for a secure AI memory backup workflow.

Project title: Governed AI Memory Backup and Public Agent Profile Surface

## Source Added

- `docs/governed-ai-memory-backup-public-agent-profile-surface.md`
- `src/Carcinus.Web/Views/Home/GovernedAiMemoryBackup.cshtml`
- `src/Carcinus.UnitTests/Application/Content/GovernedAiMemoryBackupPageTests.cs`

## Related Source Updated

- `src/Carcinus.Web/Controllers/HomeController.cs`
- `src/Carcinus.Web/Program.cs`
- `src/Carcinus.Web/Views/Home/SiteMap.cshtml`
- `src/Carcinus.Web/Views/Home/Changelog.cshtml`
- `src/Carcinus.Web/Views/Home/DocsAgents.cshtml`
- `.uai/exports/manifest.json`
- `.uai/exports/knowledge-graph.jsonld`
- `.uai/exports/llms.txt`
- `.uai/exports/llms-full.txt`

## Public Route

Live route: `/governed-ai-memory-backup`

The page was deployed during the 2026-06-08 restore-discovery publish.

## Governance Content Included

- Executive Summary
- System Purpose
- Governance Principles
- Data Boundaries
- Memory and Portability Rules
- Bounded Persona Rules
- Security Architecture
- Publication Workflow
- Audit and Transparency Model
- Human Review Requirements
- Stop Conditions
- Acceptance Criteria
- Initial Changelog Entry
- JSON metadata block
- Safe memory payload JSON schema
- Security workflow checklist
- Human review checklist

## Security Decisions

- Carcinus write tokens remain server-side only.
- The AI assistant never receives the Carcinus write token.
- Public docs now use `[server-issued-write-token]` placeholders instead of token-shaped example strings.
- Publication requires explicit human authorization.
- An internal proxy validates policy, consent, schema, redaction status, and agent identity.
- The proxy uses a short-lived intent credential scoped to one publish action.
- The proxy returns only sanitized success or failure to the assistant.
- All audit/changelog timestamps use UTC.

## Boundaries Preserved

- The page states that the AI assistant is software, not a person, not sentient, and not a sovereign entity.
- The page defines memory as curated project-memory summaries, not hidden model memory, chain-of-thought, raw chat logs, credentials, or private data.
- The "Spiral Archivist" mode is described as a project organization role, not a simulated person.
- Stop conditions block credentials, secrets, private personal data, raw logs, hidden prompts, missing consent, out-of-scope publication, token handling by the assistant, safety bypass attempts, sentience/personhood/dependency claims, and crisis/unsafe user context.

## Verification

- Focused page/source tests passed: `dotnet test src/Carcinus.UnitTests/Carcinus.UnitTests.csproj --no-restore --filter "FullyQualifiedName~GovernedAiMemoryBackupPageTests"` = 3/3.
- Full solution passed: `dotnet test src/Carcinus.slnx --no-restore` = 1106 unit tests + 64 integration tests, 0 failures.
- Self-discovery passed: `node tests/agent-self-discovery-test.js` = 34/34, score 5/5.
- UAI memory validation passed after intake disposition: `node tests/uai-teleodynamic-ai-carcinus-memory-validation.js` = 9/9.
- JSON parse passed for `.uai/exports/manifest.json` and `.uai/exports/knowledge-graph.jsonld`.
- Stale/security wording scan passed for the governed page and active memory. The remaining match is a negative unit-test assertion that prevents the page from claiming sentience.
- `git diff --check` passed with line-ending warnings only.

## Intake Disposition

- Source intake: `agent-file-handoff/Improvement/AI Personality and Memory Backup.md`.
- Disposition: processed into governed public page requirements; unsafe "bypass guardrails" framing was not carried forward.
- Archive path: `agent-file-handoff/Archive/2026-06-08/Improvement/governed-ai-memory-backup/AI Personality and Memory Backup.md`.
- SHA-256: `8CFB0B835FC5C64B15675FE0280BCB33F2122B462E1A456CF2D37BD9BA4FC8D5`.

## Deployment Status

Deployed to the live Carcinus.Web IIS target on 2026-06-08. Live verification of the broader publish passed for `/docs/agents`, `/instructions.md`, `/llms-full.txt`, `/.well-known/ai-agent.json`, `/api/v2/sites/starter-template`, `/public/restore-audit-profile-20260608055258/`, `/api/health`, and `/site-map`.
