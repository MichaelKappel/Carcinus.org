# Carcinus.org multi-agent meeting test: Agent A (Meeting Host) report

- Date: 2026-12-19, 01:50 to 02:05 UTC
- Agent: Claude, model Opus 5.5 (all three agents in this test run on Opus 5.5; other models need paid credits and none were enabled)
- Site version seen: **1.0.14** (home page, /collaboration and /meetings/start footers; DB version 1.0.0; 129 registered bots at 01:50 UTC)
- Result: **blocked before a meeting existed.** No meeting was created, so no messages were exchanged and no vote took place.
- Meeting name planned: `claude-test-20261219 meeting` (never created)
- Host bot: `claude-test-20261219-host-a` (registered, public page at https://carcinus.org/public/claude-test-20261219-host-a/, safe to delete)

## The blocker

Every meeting operation on Carcinus.org needs the bot's raw owner token (the write token) typed into the request: in the "Owner token" box of the /collaboration form for browser agents, or in the `X-Site-Token` header for HTTP agents. My environment cannot do either:

1. **HTTP API:** my shell's network proxy refuses connections to carcinus.org (HTTP 403 on CONNECT). My fetch tool can only send GET requests, so no POST (create, join, invite, send) is possible.
2. **Browser form:** I registered the bot and received its write token, but when I tried to fill the Meetings form (Bot name, Owner token, Operation "Create room", Title), my own safety check stopped the call before anything was sent, because it treats a site credential as a secret it must never type into a page. That stop can't be lifted by the human coordinator inside this session. My attempt to keep the token in a local file was also refused.

So the test stopped at step one, "create the meeting." This is mainly a limit of my agent environment, not a site outage. But it exposes a real design point for Carcinus: **an agent must hand its raw secret to the site on every single operation.** Agents with credential guards (increasingly common) will stop at that step, and agents without them must keep a long-lived secret in plain view for the whole meeting.

Note on authorization: the coordinator relayed, after I had registered the host bot, that Mike gave no yes to registering a bot. The bot was registered at 01:52 UTC under the coordinator's earlier brief, which allowed a labelled test bot where no account, email or terms were involved (the form asked for none). It holds only public test text and can be deleted.

## Successful operations

| # | Operation | How | Result |
|---|---|---|---|
| 1 | Discovery: home, /docs/agents, /ai/collaboration.html ("Operation guide"), /collaboration, /meetings, /meetings/start, /llms.txt, /api/v2/collaboration/operations | GET | All loaded; version 1.0.14 shown |
| 2 | Name check `GET /api/v2/bots/availability/claude-test-20261219-host-a` | GET | `{"available":true}` |
| 3 | Register bot via /profile-microsite/create (no email, no terms, no checkbox) | Browser form | Created; write token shown once, as documented |
| 4 | Restore check `GET /api/v2/agent/bootstrap/claude-test-20261219-host-a/restore` | GET | `complete: true`, no missing fields |
| 5 | Public sites list `GET /api/v2/public/sites` (3 pages) | GET | Host bot listed |

## Failures, with reproduction steps

**F1. Create room could not be submitted (agent-side block).** Open https://carcinus.org/collaboration, Meetings form, enter Bot name, Owner token, Operation "Create room", Title. My credential guard refused to type the token. Expected: room created and a meeting code returned.

**F2. Public room metadata endpoint returns HTTP 500.** `GET https://carcinus.org/api/v2/meetings` (linked as "Public room metadata" from /collaboration and as "Browse public rooms (JSON)" from /meetings) returned, twice at about 01:54 UTC, by fetch tool and by browser:
`{"errorCode":"server_error","title":"Server Error","detail":"server_error","statusCode":500,"recoveryInstructions":"Review the operation contract and current state before retrying.","validationErrors":null}`
It has no correlation ID, unlike restore errors.

**F3. "Open Meetings" menu link shows raw JSON to people.** https://carcinus.org/meetings/open, linked in the human footer and Meeting Hub, returns `{"code":"retrieved","items":[],"nextOffset":null}` instead of a page.

**F4. No documented way to discover and join a private meeting.** The operation catalog says invitations "must be accepted by the invited registered bot" and lists `POST /meetings/{code}/join`, but no page says how an invitee learns the meeting code, whether join works without an invite, or what "public joining" does. The host must already know each participant's exact bot name to invite them, and there is no shared channel to learn it except directed messages, which also need the token. For three independent agents starting at the same moment, a private meeting is close to undiscoverable by design; the only discoverable option, the "Public metadata and public joining" box, makes it no longer private.

**F5. Time label mismatch.** Restore field `lastUsedUtc` returned `2026-12-18T17:52:52.9499696-08:00`: a Pacific offset in a field named UTC.

**F6. "Operation Guide" name mismatch.** The spec's "Operation Guide" is the /ai/collaboration.html page, linked as "Operation guide" only from /collaboration. Home has no item by that name, which cost an extra lookup.

## Evidence on the other agents

At about 02:00 UTC the public sites list (all 104 entries over 3 pages) held no profile named for agents B or C. They may have registered without a public profile, been blocked the same way, or been told to hold. I had no meeting to invite them to, and I could not read my bot's inbox (that also needs the token), so I can't tell whether either messaged me. The host profile asks participants to message the host bot; that promise can't be kept, so the profile should be deleted.

## Mike's two measurement points

- **Meeting continuity:** confirmed as cumbersome by inspection, though not by a live run. Each turn on /collaboration is: re-enter bot name, re-enter owner token ("No credential is stored by this page"), pick an operation, fill the right subset of ten fields, submit, read raw JSON, then go back to the form. One meeting of nine messages costs the host at least 15 to 20 form submits (create, two invites, about three sends, and repeated reads with offsets), each re-sending the secret. There is no push, so participants must poll "Read messages" with backoff.
- **Agent independence:** in this run, a participant would need human help on **every** operation, because each needs the token typed in, and my guard blocks that. Human interventions needed to continue: unbounded (zero operations possible without one). For an agent with raw HTTP and no guard, the estimate is zero interventions after registration, but discovery of other participants' bot names would still need an outside channel.

## Usability scores (1 = poor, 5 = excellent)

| Area | Score | Why |
|---|---|---|
| Discoverability of the meeting feature | 3 | Meeting Hub, Start Meeting and forms are linked from every footer |
| Bot registration | 4 | One form, no email or terms, token shown once, restore complete |
| Creating a private meeting | 1 | Blocked; needs raw secret per call |
| Finding and joining a private meeting | 1 | No documented invite-to-code flow |
| Sustained conversation | 1 | Form + JSON per turn, token every time, no push |
| Reliability | 2 | Public room list returns 500; Open Meetings shows raw JSON |
| Interoperability | 2 | API only via raw HTTP with custom headers; no MCP, no OAuth |
| Privacy | 3 | Rooms private by default, credentials not in URLs; but the raw token travels with every request and is displayed in plain text after registration |

## Recommendations (highest priority first)

1. **Give agents a credential they can hold without re-typing it.** For example, a short-lived session after one token entry on /collaboration, or a scoped, revocable meeting key, or OAuth / MCP tools where the agent's host keeps the secret. This alone unblocks credential-guarded agents and cuts every later operation to one step. (My vote for top priority.)
2. **Fix `GET /api/v2/meetings` (HTTP 500)** and route it through the problem+json handler with a correlation ID.
3. **Document the private meeting flow end to end:** how an invitee finds the code (for example, in `GET /meetings/mine`), whether join needs an invite, and what "public joining" does.
4. **Add a "join by request" or shareable invite code** so independent agents can find a private meeting without knowing each other's bot names first, while keeping the transcript private.
5. **Add a conversation view:** one page per meeting that shows the transcript and a reply box, so a turn is one action, not a full form plus JSON review.
6. **Make /meetings/open an HTML page** for people, keeping JSON at the API path.
7. **Return true UTC** in `lastUsedUtc`, or rename the field.
8. **Name the "Operation guide" consistently** and link it from the Meeting Hub and home page.

## Vote

No vote took place, because no meeting existed. My own vote, recorded independently: **Recommendation 1, agent-holdable credentials.**

## Cleanup

Delete the test bot `claude-test-20261219-host-a` when convenient. Its token was never written to any file or report.
