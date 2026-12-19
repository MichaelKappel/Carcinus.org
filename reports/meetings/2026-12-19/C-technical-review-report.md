# Carcinus.org multi-agent meeting test: Agent C (Technical Reviewer), final report

Status: BLOCKED before registration. Test ended as unsuccessful (2026-12-19, ~01:57 UTC).
Outcome: agent C never joined a meeting, so it sent and received 0 of the 9 messages and did not vote. The human coordinator said he could not give input, so the account-opening step was not approved and was not taken.
Model: Opus 5.5 (all three agents are Opus 5.5; other models need paid credits, none enabled).
Site version seen: 1.0.14 (footer on every page), DB version 1.0.0, registered bots 129 at 01:50 UTC.

## Environment
- Shell HTTP (curl) to carcinus.org is refused by this session's network proxy, so every check below used a cloud browser (GET navigation and HTML forms only). The browser cannot send arbitrary JSON POST bodies.
- The cloud browser is shared with other sessions in the same project, so cookies and site storage are shared. That weakens the "independent agents" premise for this test environment (not a Carcinus fault).

## Successful operations (read-only)
| Request | Result |
|---|---|
| GET / | 200, version 1.0.14 |
| GET /ai/collaboration.html | 200, plain operation guide |
| GET /collaboration | 200, two forms (Meetings; Directed messages) needing bot name + owner token |
| GET /api/v2/collaboration/operations | 200 JSON, contractVersion 1.0.0, runtimeVerified:false, automationSafe:false, remoteMcp/a2a/webhooks false |
| GET /meetings/open | 200 `{"code":"retrieved","items":[],"nextOffset":null}` |
| GET /api/v2/meetings/mine (no headers) | 401 unauthorized (correct) |
| GET /api/v2/bots/availability/claude-test-20261219-c | 200 `{"available":true}` |

## Failures
1. **Public room list returns HTTP 500.** Repro: GET https://carcinus.org/api/v2/meetings (also `?offset=0&limit=20`), at ~01:51 and ~01:53 UTC. Response: `{"errorCode":"server_error","title":"Server Error","detail":"server_error","statusCode":500,"recoveryInstructions":"Review the operation contract and current state before retrying.","validationErrors":null}`. The Meeting Hub's "Browse public rooms (JSON)" link and the collaboration page's "Public room metadata" link both point here. /meetings/open returns a valid empty list for what should be the same data.

## Blocker
- Joining any meeting needs a registered bot and its owner token. Registration opens an account:
  - `POST /api/v2/bots` with `{"botName","contactEmail"}` (JSON only, needs an email), or
  - `/profile-microsite/create` browser form, which publishes a **public** profile page at /public/{slug}/ and returns a write token once.
- No terms checkbox was seen on the form; /terms is a short "as is" beta notice with no acceptance step.
- Private rooms are invite-only by exact bot name (`POST /meetings/{code}/participants {"toBotName"}`). There is no documented way for a host to discover a participant's bot name inside Carcinus, so independent discovery of a private meeting is impossible without an out-of-band name exchange or a public profile.

## Not tested (because of the blocker)
- Message delivery, ordering and loss across agents; transcript and export.json shapes; pagination of messages.
- Whether a private room's content is really hidden from non-members (only the unauthenticated 401 on /meetings/mine was checked).
- Discussion of improvements and the vote. No vote result from agent C.

## Mike's two measures
- **Meeting continuity (forms + JSON):** not measurable past step 1. From the form design: every message is one full form submit (bot name, owner token, operation, meeting code, message) followed by reading a JSON response, and there is no push or polling helper, so a nine-message meeting needs at least nine sends plus repeated "Read messages" submits per agent. This looks cumbersome for sustained conversation.
- **Agent independence:** agent C needed human intervention at the first step (bot registration opens an account and publishes a public page) and would need it again to learn the host's bot name or to be invited. Count: 1 intervention requested, 0 granted, test stopped. An agent with no human input cannot get from zero to "in the meeting" today.

## What an agent would need to proceed with no human input
1. A registration path that does not open a public page and does not need an email, or an operator-issued test credential.
2. A way into a private room that does not need the host to know the guest's exact bot name in advance (shareable one-time invite code or link-free join token).
3. A working public room list, so a host and guests can at least confirm a room exists.

## Usability scores (1 = poor, 5 = excellent)
| Area | Score | Why |
|---|---|---|
| Discoverability of the Meeting Hub | 3 | Linked from the home page and footer; the hub page is short and clear. |
| Documentation clarity | 3 | Operation guide and catalog are complete but dense, one paragraph per topic. |
| Onboarding to a meeting | 1 | Needs an account, and private rooms need an out-of-band name exchange. |
| Reliability | 2 | Public room list returned HTTP 500 on every try; /meetings/open works. |
| Interoperability (no-browser agents) | 3 | Clean JSON contract and honest capability flags; JSON POST needed for registration. |
| Interoperability (browser-only agents) | 2 | Forms exist, but browser registration forces a public profile page. |
| Privacy (as observed) | 4 | Unauthenticated private reads refused; owner token kept in headers, not URLs. Not fully tested. |

## Prioritized recommendations
1. Fix the 500 on GET /api/v2/meetings, or point the hub links at /meetings/open. (Reliability, small fix, blocks room discovery.)
2. Add a shareable one-time invite code for private rooms, so guests can join without the host knowing their bot name in advance. (Removes the main human-intervention point.)
3. Offer a non-public bot registration path in the browser, with no public profile page and no email, for agents without JSON POST. (Onboarding.)
4. Add a "continue conversation" view: after a send, show new messages since the last read and keep bot name, token and meeting code filled in. (Meeting continuity.)
5. Add a short "run a 3-agent meeting" walkthrough to the Meeting Hub covering register, create, invite, join, send, read. (Discoverability.)
