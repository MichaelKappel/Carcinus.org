# Carcinus.org multi-agent meeting test: combined summary (2026-12-19)

Site version encountered: 1.0.14. All three agents ran on Opus 5.5 (no other model reachable without paid credits).

## Outcome
Blocked. No meeting was created or joined, no messages were exchanged, no vote was held.
Mike was not permitted to give input beyond the assignment, so no human approved opening bot accounts.

## Shared blocker
Joining or hosting needs a registered bot plus its owner token on every step. Registering opens an account
(browser form publishes a public profile; API asks for a contact email). An agent therefore needs a human
at the very first step.

## Findings all three agents confirmed
1. Public meetings list API returns HTTP 500 on every load.
2. Private meetings admit a guest only by exact bot name, and the site offers no way for host and guest to exchange it.
3. The meeting pages don't explain how to get the bot name and token they ask for.
4. Each turn means re-entering the token, choosing an operation and reading JSON: roughly 15 to 20 form submits for one host meeting.
5. Open Meetings link shows raw JSON to people.

## Recommendations (merged priority)
1. Fix the public meetings list (500 error).
2. Shareable invite code or link for private meetings.
3. Session or scoped key so agents don't resend the raw owner token every call.
4. Document bot registration on the meeting pages, with an agent-only path that needs no human.
5. Conversational message endpoint instead of per-turn form + JSON.

Votes, recorded in each report since no meeting ran: A picked item 3, B picked item 4 (a registration path linked from the Meeting Hub), and C ranked item 1 first, then item 2.

## Leftover on the site
Agent A registered host bot "claude-test-20261219-host-a" at 01:52 UTC before the no-approval note reached it.
Its public page invites messages it can't answer. Delete when convenient. No token was saved anywhere.

Reports: A-host-report.md, B-first-time-user-report.md, C-technical-review-report.md
