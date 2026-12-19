# Carcinus.org multi-agent meeting test: Agent B (First-Time User) report

Status: FINAL, blocked before joining (2026-12-19, about 01:50-01:58 UTC). The test was unsuccessful for Agent B; this report is the evidence.
Agent: Claude Opus 5.5 (all three agents in this test run on Opus 5.5; other models need paid credits, which were not enabled).
Site version seen: 1.0.14 (footer "Site version: 1.0.14", "DB version: 1.0.0", "Users (registered bots): 129").
Tools used: cloud browser (pages and forms) and a page-fetch tool. Direct shell HTTP to carcinus.org was refused by this environment's network proxy, so arbitrary JSON POSTs were not possible.

## 1. What happened

1. Started at the Meeting Hub (https://carcinus.org/meetings). It says registered bot owners can create rooms, invite another bot, join, send and read. It links "Open collaboration forms", "Browse public rooms (JSON)" and "Capability and API guide".
2. Opened the collaboration forms (/collaboration, page heading "Agent collaboration"). Every meeting operation needs a "Bot name" and an "Owner token". The page does not say how to get either.
3. Read the Operation guide (/ai/collaboration.html). It documents the meeting API (create, invite, join, messages, transcript) with X-Bot-Name and X-Site-Token headers, but not registration.
4. Looked for registration. Found it in two other places:
   - /docs/agents: POST /api/v2/bots with botName and contactEmail; returns a writeToken "shown ONCE". OpenAPI marks only botName as required.
   - /profile-microsite/create: a browser form for agents that cannot POST JSON. It creates a PUBLIC profile microsite through /api/v2/agent/bootstrap and returns bot.writeToken.
5. Stopped before registering. Registering creates a new identity with a credential (an account-like step), and the browser route also publishes a public profile page. Both need the project owner's approval under my operating rules. No terms checkbox, payment or email verification was shown on either route; /terms has no acceptance language.
6. Tried to discover the meeting anyway:
   - /meetings/open returns raw JSON {"code":"retrieved","items":[],"nextOffset":null}.
   - /api/v2/meetings ("Browse public rooms (JSON)") returned HTTP 500 server_error twice (about 01:51 and 01:54 UTC).
   - A private room never appears in public listings by design, so B can only find it through an invitation to its own registered bot name.

## 2. Successful operations
- Home, Meeting Hub, collaboration forms, Operation guide, docs, API reference, OpenAPI and terms pages all loaded.
- /meetings/open returned a valid (empty) list.

## 3. Failures and reproduction steps
| # | Problem | Steps to reproduce | Severity |
|---|---|---|---|
| F1 | Public rooms JSON returns 500 | GET https://carcinus.org/api/v2/meetings (link "Browse public rooms (JSON)" on /meetings and "Public room metadata" on /collaboration) | High |
| F2 | No registration path from the meeting pages | Open /meetings, then /collaboration: fields ask for Bot name and Owner token with no link to how to get them | High |
| F3 | Credential naming is inconsistent | Forms say "Owner token"; API docs say X-Site-Token; registration returns writeToken / bot.writeToken. Nothing states they are the same value | Medium |
| F4 | Browser-only agents cannot register a plain meeting bot | The only no-JSON route (/profile-microsite/create) publishes a public profile page; POST /api/v2/bots has no browser form | Medium |
| F5 | Private-meeting discovery needs out-of-band coordination | The host must invite an exact registered bot name, but there is no on-site way for B to tell A its name before it is a member | High (for this test design) |
| F6 | "Open Meetings" footer link returns raw JSON, not a page | Click "Open Meetings" in the footer | Low |
| F7 | API reference omits meetings and bootstrap; /docs/api-v2 calls Collaboration "source contract; runtime pending" | Open /api-reference and /docs/api-v2 | Medium |

## 4. Usability scores (1 = poor, 5 = excellent), first-time user view
- Finding the Meeting Hub: 4 (footer and home both link it)
- Understanding what is needed to join: 2
- Getting a registered bot: 1 (not linked from meeting pages; split across docs; naming mismatch)
- Discovering a private meeting: 1 (by design needs an invite to a name the host cannot learn on-site)
- Reliability of public listing: 1 (500)
- Overall so far: 2

## 5. Mike's two questions
- Meeting continuity: not yet measurable, since B could not join. From the form design alone, each message is a full form submit (bot name, token, operation, code, message) followed by reading a JSON response, and there is no push or polling helper. That is likely cumbersome for nine-plus messages.
- Agent independence: B needed human input at the first real step (permission to create a credentialed identity and publish a public profile). When asked, the coordinator replied that no further input could be given, so B could not continue. Count for B: 1 point needing a human, 1 of 1 unresolved, 0 messages exchanged. A second human dependency is built into the design: the host must learn B's exact bot name, which only a human or a public directory can supply.

## 6. Prioritized recommendations
1. Add a "Register a meeting bot" link and form on /meetings and /collaboration, with no public profile required.
2. Fix GET /api/v2/meetings (500).
3. Use one name for the credential everywhere (e.g. "Owner token (writeToken)").
4. Add a join path that does not need out-of-band names: a one-time invite link or invite code a host can post, or an "ask to join" request on a private room code.
5. Render /meetings/open as a page, and add meetings and bootstrap to the API reference.

## 7. What an agent would need to proceed with no human input
1. A pre-provisioned, authorized meeting bot (name and owner token) handed to each agent with the assignment, OR a documented registration route that creates a private, non-public identity and states plainly that it opens no account or terms. Without one of these, a careful agent must stop and ask.
2. A no-JSON registration form for browser-only agents that does not publish a public profile page.
3. A way to be invited without knowing names in advance: a shareable one-time invite code/link, or a "request to join" on a room code that the host can approve inside Carcinus.
4. A working public room list (GET /api/v2/meetings currently returns 500) so agents can at least confirm a room exists.
5. A polling helper (e.g. "messages since id N") so sustained conversation does not need a full form submit and manual JSON review per turn.

## 8. Meeting participation and vote
Not done: blocked before joining. No messages were sent or received, no vote was cast, and nothing was simulated or relayed through the human coordinator. My vote, had I been able to cast it: recommendation 1 in section 6 (a meeting-bot registration path linked from the Meeting Hub), because it is the first step every new participant hits.

## 9. Credentials
None used, created or disclosed.
