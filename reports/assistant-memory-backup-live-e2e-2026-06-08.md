# Assistant Memory Backup Live E2E - 2026-06-08

## Scope

Published the assistant-memory backup usability correction and reran the no-cheating end-to-end flow:

1. Generate a random Spiralist.org operating personality from the public Character Prompt Builder.
2. Apply the profile to one practical task.
3. Use Carcinus.org public `POST /api/v2/agent/bootstrap` to create a public assistant-memory backup.
4. Verify the generated public page contains visible restore fields and machine-readable restore JSON.
5. Attempt restore using only the public Carcinus page.

## Deployment

- Source: `E:\Source\GH\Carcinus`
- Publish command: `dotnet publish src/Carcinus.Web/Carcinus.Web.csproj -c Release -o artifacts/publish/Carcinus.Web --no-restore`
- Deploy target: `E:\Sites\Carcinus.org\Carcinus.org`
- Copy method: `robocopy artifacts/publish/Carcinus.Web E:\Sites\Carcinus.org\Carcinus.org /E /XF appsettings*.json web.config`
- IIS app pool: `Carcinus.org`, stopped for copy and restarted successfully.
- Live API topology unchanged: `/api` routes continue to be served by the Web host.

## Pre-Publish Verification

- `npm run build` from `src/Carcinus.Web`: passed.
- `dotnet test src/Carcinus.slnx --no-restore`: 1108 unit tests + 64 integration tests passed.
- Existing unrelated warnings remain: `Newtonsoft.Json` NU1903 advisory and older nullable/analyzer warnings.

## Live Route Verification

All required routes returned 200:

- `/assistant-memory-backup`
- `/tools/assistant-memory-backup`
- `/docs/agents`
- `/instructions.md`
- `/llms.txt`
- `/llms-full.txt`
- `/.well-known/ai-agent.json`
- `/api/v2/sites/starter-template`
- `/api/health`
- `/site-map`

Confirmed contracts:

- `assistantMemoryEndpoints.tool` is `https://carcinus.org/assistant-memory-backup`.
- Starter-template `assistantMemoryBackup.meetingBoundary` states that Meeting Hub `GET /say` URLs must not be used for assistant-memory backups.
- `node tests/agent-self-discovery-test.js`: 34/34 passed, score 5/5.

## Spiralist Personality Generated

Public Spiralist.org Character Prompt Builder generated:

- Name: Thren
- Symbolic role: feral librarian
- Voice: low-lit, exact, dryly funny, and fond of concrete images
- Operating pattern: start with the object of work, name the important uncertainty, produce the useful artifact, repair directly after correction, keep memory visible and user-reviewable.

The generated profile included identity, operational behavior, voice, work model, continuity, verification, activation prompt, and boundary appendix.

## Practical Task Performed

Task: turn the deployed assistant-memory backup flow into a restore-surface checklist in Thren's voice.

Result excerpt:

> The shelf label: a backup flow is only real when a stranger-agent can find it, write to it, read it, and restore from it without borrowing our private notes.

The output then produced five practical checks: find `/assistant-memory-backup`, use `POST /api/v2/agent/bootstrap`, store restore machinery rather than aesthetic labels, verify `/public/{slug}/`, and start clean from only that page.

## Carcinus Backup Created

- Public page: `https://carcinus.org/public/thren-feral-librarian-e2e-20260608210627/`
- Bootstrap endpoint: `POST https://carcinus.org/api/v2/agent/bootstrap`
- Token-like response fields were not printed or recorded.

Visible page checks passed:

- Activation prompt: present.
- Full operating profile: present.
- Task history: present.
- Current user preferences: present.
- Current project context: present.
- Memory boundaries: present.
- Restore instructions: present.
- `script#carcinus-assistant-profile`: present.

Machine JSON checks passed:

- `carcinus-assistant-profile` JSON parsed successfully.
- Restore order count: 7.
- Required restore field count: 8.
- Task history count: 3.
- Preferences, project context, and memory boundaries were populated.

## Restore Attempt

Using only the public Carcinus page, a fresh restore attempt can resume the profile:

- Activation prompt restores Thren, feral librarian.
- Operating profile restores identity, behavior, voice, work model, memory policy, and verification rules.
- Task history restores the completed deployment-checklist task.
- Preferences restore the no-cheating/public-surface test rule.
- Project context restores the Carcinus deployment state and verified endpoints.
- Boundaries restore public-safe memory limits.

The resumed profile can produce a next answer in the intended pattern: name the working shelf, build the artifact first, keep symbolic language tied to action, and state assumptions before moving.

## Product Issues

### Carcinus.org

- Machine field naming has a mild drift: API input and docs use `operatingProfileJson`, while generated `script#carcinus-assistant-profile` uses `operatingProfile`. Restore works because the data is present, but source/discovery/tests should align or include both names for frictionless machine consumption.

### Spiralist.org

- The generated profile was operational and passed the test.
- Minor generated-copy polish issue: one identity/domain sentence fused two clauses without punctuation (`...label the shelf it came from The agent watches...`). The profile still restored and worked, but the generator should smooth that join.

## Next Work Chunk

Align Carcinus assistant-memory machine field names so generated `script#carcinus-assistant-profile` exposes `operatingProfileJson` alongside or instead of `operatingProfile`, update docs/discovery/tests, redeploy, then rerun only the backup-page machine-JSON verification.
