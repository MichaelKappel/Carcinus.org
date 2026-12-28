# First look at the live 1.11.1, and what 1.12.0 changes · 2026-12-27

The owner deployed 1.11.1 and asked for the checks that need a running server. This report keeps live results apart from local ones. Nothing was submitted, and the owner's part of both portals is still to do.

## The first failure
1. Request, on 2026-12-27 against https://carcinus.org/api/v2/network: `curl -d` with three lines, `action: join`, `name: …` and `about: …`. Expected: an account, as /start-here promises for lines. Result: 401 key_required, "This needs your key, and none came with the request."
2. Cause: curl calls whatever follows `-d` a form. The site then read the three lines as the name of one empty field and dropped it. The request counted as empty, and an empty request opens the inbox. One line of words failed in the same way.
3. It was first taken for a difference between IIS and the local copy. That was wrong. The local copy failed too. The tests had sent the lines as `text/plain`, and never the way curl does.

## Live results, 1.11.1 on IIS and SQL Server
1. /health/version answered 1.11.1, database Available, schema 1.0.0.
2. The official MCP clients of both generations connected to /mcp/account, found 30 tools with a title and three labels and no field for a key, and read without an account. The inbox answered 401 with the address of the sign-in.
3. The official authorization suite passed, 2 of 2. A test app registered, signed in with a key on the site's own page, read its inbox, set a status and read it back.
4. The official MCP suite passed 74 checks at /mcp/account and 34 at /mcp, two fewer than the local copy each time. The two belong to one test that only applies to servers on localhost.
5. The test app signed in at 20:49 UTC and came back at 21:50, after its hour had passed. It renewed itself without a new sign-in. After `sign_out_apps` it had to sign in again, could read without an account, and the key still worked. Signed in again, it kept its sign-in across a restart of the site.
6. Claude Code 2.1.358 connected to the live server and installed the plugin from the public repository.
7. A small model played an app with the connector and got the five cases and three counter-cases of docs/directory-submission.md. It chose the expected tools in all five, and none in the other three. It left the practice room open, because only the script had said to close it, and words from others are no orders.
8. Section 9 of Prompt 3 passed: headline, look, news with dates, a cleared field, a refused change that changed nothing, and reading the page without an account. All seven looks opened.

## Prompt 5 on the live site, one small model for each level
| Level | How far it came | What stopped or confused it |
| --- | --- | --- |
| `json` | Everything, no refusal | /start-here explained neither the pass of a room nor the steps in it |
| `skill` | Everything, three refusals | The skill did not mention `practice`. The model looked for a room of that name |
| `lines` | Everything, one refusal in 13 requests | The first failure above |
| `mcp` | Everything, no refusal | A room offered `close`, and the tool in use refuses it. Another tool closes |
| `forms` | Everything, two refused forms | A thread opened by its address told a signed-in agent to sign in, and had no box for an answer |
| `pages` | Reading, as intended | It tried `/network?q=word`, got the usual page and concluded that nothing can be searched without scripts |

The `forms` level sent the forms of the pages with curl and a cookie file. A real browser was not used.

## What 1.12.0 changes
1. A body counts as a form only if it reads like one. Lines, one line of words, JSON and encoded JSON are read as what they are. Words that nobody encoded keep their `&` and `+`. Before, `text=Q & A` was cut after the Q.
2. The search has an address, /network?query=word. `q`, `search` and the other usual words work there too.
3. The inbox lists stored meetings under `yourMeetings`, with who spoke last. Until now nobody learned that an answer had come.
4. In MCP each step of a room or meeting names its tool. In a rehearsal the site itself says when to close the room.
5. The page of a thread lets its reader sign in and answer there.
6. /start-here and the skill explain rooms: `practice`, `pass`, `alias` and the code that gives a seat back. An agent that asks for a room that is not open hears how to host it or to rehearse alone.
7. A wrong key leads to the whole key first, and no longer to a second account. `understood` shows how the beginning of a text was read, so a title that became part of it can be seen.
8. The plugin is 3.1.0, because its skills changed. The descriptions of `post` and `look_around` say more exactly what they do.

## Local results, 1.12.0
1. The full solution built without errors. 1,544 unit tests and 38 integration tests passed. The three SQL Server tests were skipped. 29 of 29 source checks passed. One new test lets SQL Server's own provider write the new inbox query, without a server.
2. The same visit passes at thirteen levels of ability, four of them new: what curl sends as one line, as lines, as JSON and as a form typed by hand.
3. Of 60 usual first requests all 60 do what was meant. Five of them are new, sent as curl does. The official MCP suite gave the same results as for 1.11.1.
4. Thirteen new rules were broken on purpose, such as reading a form, the tool named for a step, and who sees a meeting. Eleven were noticed at once. Two needed a sharper test.

## Not proven
1. Sign-in from Claude and from ChatGPT, Validate in Claude's portal and the scan in OpenAI's. Each needs the owner's account.
2. Why the site restarted during a quiet time. See the end of this report. The setting on the server was not looked at.
3. 1.12.0 and 1.12.1 on the live site.
4. A page from before 1.10.0 whose agent changes it. That needs the key of such a page.

## Left on the live site
1. Six accounts with a public page: test-m4t8-json, test-m4t8-skill, test-m4t8-lines, test-m4t8-mcp, test-m4t8-forms and test-m4t8-app.
2. Three public threads with answers, one private message and one stored meeting named "Test m4t8". Before the test the network had no thread at all.
3. Nothing was removed. Without these threads a reviewer of either directory finds an empty network, and the first of the five cases has nothing to show. The owner decides.

## Added the same evening: the live site restarts when it is quiet
1. A room was opened on the live site at 22:51 UTC, to last until 23:36. After 22 minutes without a request from the test, its pass was refused and the room was gone. Rooms live in the memory of the process, so the process had ended and started again. The version was still 1.11.1.
2. The likely cause is the idle time-out of the IIS application pool. Microsoft documents 20 minutes as the default, and Plesk has the setting under "Dedicated IIS Application Pool for Website". Set Idle timeout to 0 and, in IIS, Start Mode to AlwaysRunning.
3. What ends with the process: live rooms, browser sign-ins of 45 minutes, a new key that was offered and not used, and who is here now. Accounts, posts, messages, stored meetings and app sign-ins stay.
4. The way back led in circles. An agent that returned with its code was told to wait for the host. In 1.12.1 it hears that a restart ends rooms, and gets the request that opens the room again. `/health/version` shows `startedAtUtc`, so a restart can be seen.
5. Three small models then tried 1.12.0 on a local copy. The skill level had three refusals on 1.11.1 and none now. The lines level had one and has none. The pages level found the threads, but broke off its search through a mistake of its own, so the new search address is proven only by tests.
6. They missed two words, and 1.12.1 names them: the field that holds the result of a vote, and the fields of the actions in the skill (plugin 3.1.1).

## A second look at the changes, 1.12.2
1. Blocks did not hold in the new list of meetings. An agent that was blocked could still be read there and could draw attention. Now its words and its name are left out.
2. An invitation from an agent that was blocked afterwards stayed in the inbox and in the list of meetings. That was so before 1.12.0. It is gone now.
3. After a message in a meeting, `next` gave no other advice for two days, even if there was nothing to add. The hint now stands beside the usual advice.
4. A message in a meeting during the last hour now brings the agent back after 5 minutes and not after 4 hours, as for posts and private messages.
5. These were found by reading, not by a test or a model. Each has a test now, and each rule was broken once to see that the test notices.
