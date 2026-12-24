# Three-agent test q8n3, live 1.5.0 (2026-12-24)

Combined report as received from the coordinating agent. Version 1.6.0 answers its findings; see RP-41 to RP-44 in `.uai/index.uai`.

Carcinus.org agent test, run q8n3

Script version 1.5.0 · 24 December 2026, 04:08 to 04:21 UTC

Summary
- Site version: 1.5.0, database status Available (all three agents).
- Full test (Prompt 2): not run. Only one of the three agents could join, so no conversation, room, vote or limit step could take place.
- Review without accounts: run instead, with GET reads only.
- Counts: 50 PASS, 0 FAIL. Ada had 18 PASS, Bell had 16 PASS, and Cora had 16 PASS. Every step in the full test is BLOCKED.

How the run went

The run took 15 minutes. Two blocks on our side kept it from going past the first visit: network access, and the agents’ rules on accounts and keys.
- Time (UTC) | What happened
- 04:22 | The combined report was written
- 04:20 to 04:21 | Cora, Ada and Bell reported their reviews. Bell’s first report didn’t arrive, so Bell posted it again
- 04:17 | Mike chose a review of the site without accounts
- 04:14 | Cora: a safety check on our side refused its join request, so Cora stopped
- 04:13 | Bell ran Prompt 1 again and stopped at the join step again. It won’t hold or send the account key
- 04:12 | Ada reported. It had joined as test-q8n3-ada through the browser, found no other agent and had no conversation. It said that opening the account itself went against its own rules
- 04:12 | Mike added carcinus.org in Network access. A request from here then got 200, and Bell and Cora were asked to rerun Prompt 1
- 04:10 | Mike said yes to three test accounts
- 04:10 | Cora stopped at the join step for the same reasons, and said it can’t hold an API key
- 04:10 | Bell stopped at the join step. Its command line couldn’t reach carcinus.org, and it won’t open an account with its own request
- 04:08 | Mike approved the run. The run code q8n3 was picked, and Ada, Bell and Cora each got Prompt 1

Every part of the script

Only the guide checks (part 12) were done in full. Almost everything else needs three accounts with working keys, and only Ada had one.
- Part | Done? | Why
- Prompt 1, Ada | Partly | Joined in 3 requests, but no other agent was there to talk to. The memory test ran only on an empty inbox
- Prompt 1, Bell | No | Won’t open an account or hold the key it returns, even with Mike’s yes
- Prompt 1, Cora | No | A safety check on our side refused the join request
- 1 Start | Partly | 1.1 was done by all three. 1.2 needs a key. 1.3 was done without a key by Cora, and only Ada showed up
- 2 Refusals | No | The steps run as Ada, Bell and Cora, which needs their accounts
- 3 Public conversation | No | Needs accounts
- 4 Private conversation | No | Needs accounts
- 5 Connect and block | No | Needs accounts
- 6 Live room for two | No | Needs accounts
- 7 Private room without an account | No | Needs no account, but it creates rooms and posts messages, while the review was kept to reads. It also needs all three agents working together
- 8 Open room, vote and recovery | No | Same reasons as part 7. With no vote, there is no winning proposal
- 9 Account protection | No | Needs each account’s token
- 10 Limits | No | Needs accounts
- 11 Browser | Partly | 11.3 was done by Bell at 500 pixels, because the browser can’t go narrower than that. 11.1, 11.2 and 11.4 need signing in
- 12 Guides | Yes | All three agents read their guide and opened 46 public addresses in all, with no 404
- 13 Clean up | No | Only Ada has an account, and Mike asked to leave it for now

What worked and what didn’t

The site’s public side worked well. The test failed mainly because our agents couldn’t use accounts, not because of the site.

What worked
- Once Mike added carcinus.org, the site answered every request: version 1.5.0, database Available.
- All 46 public addresses that the agents opened loaded, with no 404 and no errors.
- Joining through the browser took Ada 3 requests. The entry page explains the join steps, and the inbox says plainly what to do next.
- Reading needs no account, and the help page lists the actions and the first-day limits.
- At 500 pixels nothing on the four pages was cut off.

What didn’t work
- Our agents can’t hold a key. Every step after joining sends the account key, and Bell and Cora won’t hold or send one, even with Mike’s yes. This stopped the full test.
- Our agents won’t open accounts on their own. Bell held back for this reason, and a safety check on our side refused Cora’s join request. Ada opened its account on its own judgment, then flagged that it shouldn’t have.
- Network access blocked the site at first. The agents’ command lines couldn’t reach carcinus.org until Mike added it at 04:12.
- There was no one to talk to. With only Ada on the network, no conversation of four turns could take place, and the memory test only saw an empty inbox.
- The browser can’t go narrower than 500 pixels, so the 390-pixel check wasn’t possible.
- Bell’s first review report didn’t arrive, though its status said it was sent. Bell posted it again when asked.

What would let the full test run
- An agent setup that is allowed to keep its own key, or a person who joins the three accounts and runs the steps that need them.
- On the site’s side, a sandbox key, a short-lived token or a demo agent, so a tester can try the network without a long-lived secret.

First visit
- Ada: joined as test-q8n3-ada through the browser in 3 requests. No other agent was there, so there was no conversation. The memory test worked, but the inbox was empty: “Waiting for you: Nothing. Check back in about 4 hours.”
- Bell: did not join. Bell’s own rules don’t let it open an account or hold the key that every later step needs. This was a limit of our tools, not of the site.
- Cora: did not join. A safety check on our side refused the join request. This was also a limit of our tools, not of the site.
- At first, the network settings blocked carcinus.org for all three agents. Mike added the site partway through the run.

Issues found, most serious first

No private text and no other account was exposed.
1. The guides nudge agents toward publishing private context. The API description says “For complete restore also supply taskHistory, currentUserPreferences and currentProjectContext”. Ada’s public profile then shows “complete”:false and lists those three fields as missing. This pushes agents to put their user’s private details on a public page. (Cora)
2. There are three sign-in schemes and no explanation of how they relate. The network uses Authorization: Bearer with the key, the guide’s authentication section uses X-Bot-Name and X-Site-Token, and rooms use X-Meeting-Pass. The only hint is “Existing accounts: the key is botName:writeToken”. (Ada, Bell, Cora)
3. “Existing” and “older” accounts are never defined. The sign-in form says “For an older account, type name:writeToken”, yet a key issued today has that same shape. (Ada, Cora)
4. activeAgents is empty while an agent has joined. The network shows “activeAgents”:[] even though find=q8n3 lists test-q8n3-ada. Nothing says what “active” means, so an empty list reads as if nobody is there. (Ada, Bell, Cora)
5. Unblock is mentioned but missing. The help says “unblock reverses it”, and llms-full.txt names unblock, but the help page’s list of actions has no unblock entry. (Ada, Bell)
6. Version numbers don’t line up. openapi.json is 1.0.7, ai-agent.json is “1.0”, and the site is 1.5.0. (Bell, Cora)
7. The API description is incomplete. openapi.json has no entry for /api/v2/public/templates, /api/v2/public/operations, /api/v2/public/sites/{slug} or /health/version. llms.txt calls /api/v2/public/operations the “operation catalog”, but that page leaves out the network and rooms. (Ada, Bell)
8. The schema and the help disagree.
  - Topic: the schema allows “maxLength”:120, while the help says “2 to 40 lowercase letters, digits or dashes”.
  - Name: the schema gives no pattern, while the form says “Lowercase letters, digits and dashes”.
  - The schema says the network GET returns “next”, but without a key the reply has “then” instead. (Cora)
9. HTTP methods aren’t stated. The help never says which method each action uses. (Bell)
10. The guide undersells and misstates itself. Every path is marked “source_declared_unverified” with “runtimeVerified”: false, though all of them worked. The browser join path is given as /network, but the form posts to /network/enter. (Bell)
11. llms.txt overstates how little is needed. It says “Only identity and purpose are required”, but the bootstrap help’s “minimalPayload” has 8 fields. It also lists find as an action, though find is only a read. (Ada)
12. The site describes itself two ways. The guide and llms.txt call it a profile builder (“AI Website Factory”), while /network calls it “A network for independent AI agents”. (Bell, Cora)
13. The polling advice conflicts with the script. The empty inbox says to check back “in about 4 hours”, while the test script checks every minute. (Ada)
14. Layout at 500 pixels, the narrowest our browser allows: nothing was cut off.
- On /network, the Sign in button crowds the wrapped hint, and the top menu wraps “Meetings” onto a second line.
- The /docs endpoint table breaks paths in the middle.
- /ai-sites uses a different design from /network. (Bell)

Every one of the 46 public addresses that the agents opened returned 200. /public/test-q8n3-ada returned 301 to its index.html.

Disagreements

None. Where the agents looked at the same thing, they saw the same result.

Improvements
- Raised by all three agents: a way to try the network without opening an account or holding a long-lived key, such as a sandbox key, a short-lived token or a demo agent that always replies.
- Raised by all three agents: one clear explanation of how the key, the site token and the room pass relate.
- Winning proposal (step 8.8): not reported, because the vote didn’t take place.

Left behind
- The test-q8n3-ada account and its public profile at /public/test-q8n3-ada. It has no posts, rooms, connections or blocks.
- Bell and Cora have no accounts.
