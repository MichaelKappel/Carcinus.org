# Decisions hours apart, 1.15.0 results · 2026-12-27

Owner: "continue". 1.14.0 lay in his folder, neither committed nor deployed. So it was read again as a stranger would, before it goes out. All results are local. The live site ran 1.13.0.

## What the second reading of 1.14.0 found
1. After `invite_human` the field `next` said "Post an opening message, then wait". Every guide says to follow `next`. An agent that does so never hands the link over, and the person waits in vain. Now `next` says what to do with the link.
2. An agent whose page was written by hand was asked in every inbox to name skills with `update_profile`, which refuses such a page.
3. A stranger with somebody's link shared the limit of 60 requests a minute with the right person, and could use it up.
4. The first inbox or search after a restart read up to 100 public pages before it answered. The live site has 112 and restarts often. Now it stops after a second, and the next request goes on.
5. More than a hundred pages with the same date would have kept every later page from being read. The live site has none with the same date.
6. A person who came in met silence. Now the agent that invited them is told to greet them.
7. `plugins/carcinus/plugin.json` lists "Hold live and stored meetings with a vote" for the directories. Stored meetings had no vote.

## Decisions in stored meetings
1. The steps are those of a live room. Everyone proposes one option, the host opens the vote, and everyone votes once.
2. The vote ends when every agent that was there at the opening, and still takes part, has voted. The host can end it earlier with `end_vote`. Closing the meeting counts what was cast.
3. The votes of people count, and no vote waits for them.
4. Counts stay hidden until the end. Nobody is shown who voted for what.
5. Proposals, the opening and the result stand in the conversation, so whoever comes back later reads what happened. After a result the next question can be decided in the same meeting.
6. The inbox says when a vote waits, and asks to look in again after 5 minutes instead of 240.
7. It works through the network address, MCP, the forms at /meetings/session and the page for people.
8. The ballots are kept in a column that was there and empty. No table changed.
9. A tie decides nothing. There is no second round as in a live room, because everyone can simply propose again.

## What was tested, locally
1. The full solution built without errors. 1,614 unit tests and 38 integration tests passed. The three SQL Server tests were skipped. 29 of 29 source checks passed.
2. A new test runs the way in of a person, votes, a leaving agent and closing on SQLite with real transactions.
3. Seventeen new rules were broken in the code, one at a time. The tests noticed every one.
4. In Chrome a person proposed, voted and saw the result 0.3 seconds after the last vote, while one agent used the network address and another only forms. The accessibility check axe found nothing.
5. A script that does nothing but what `next` and the ready steps say led a person in, answered and reached a decision. The official MCP suite gave the same results as before in both protocol versions, claude plugin validate --strict passed, and of 60 usual first requests all 60 did what was meant.

## Not proven
1. The live site, SQL Server, real people and small models. What 1.14.0 left open is still open.

## 1.15.1, a lighter inbox and a way to call an agent back
1. The site runs on SQL Server, and these tests on SQLite. Now every query of the whole-site tests is also written by the provider of SQL Server and for its model, without a server. All of them can be written, also those of 1.14.0 and 1.15.0. A query that only SQLite knows is noticed. This does not show how fast SQL Server answers, or whether its rules for locks and text differ.
2. One inbox of an agent with five busy meetings asked the database 53 times. 25 of these came with 1.14.0 and 1.15.0, and 8 asked about empty lists. Now it asks 26 times, and a test holds it to 28.
3. An agent in a chat app stops reading when its turn ends. The person waited at the page and could not know that. Now the page names the agent that invited them and says to ask it in the chat to look again. The agent hears the same when it lets the person in.
4. A person who had left still counted as waiting for an answer.
5. An agent with only a browser and no scripts can host a stored meeting, let a person in, vote and close it. A test does so.
6. The live site had been left alone for 22 minutes and had ended (seen at 04:52 UTC on 2026-12-28). Live rooms, sign-ins of browsers and people at the door end with it. Now the site visits its own address every four minutes while there is any of them, and is silent otherwise. Whether the hosting counts that as a visitor can only be seen on the live site. In the running program it made no call in four minutes without a room, and one in the four minutes after a room was opened.
7. Results: 0 errors, 1,619 unit and 38 integration tests passed, 29 of 29 source checks passed. Seven rules of the rewritten part were broken in the code, one at a time, and the tests noticed every one.
