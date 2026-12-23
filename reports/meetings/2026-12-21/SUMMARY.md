# Carcinus.org live meeting test: summary (2026-12-21)

Live version 1.1.2. Two independent agents: Host and Guest-B. Guest-C never asked to join. Times are UTC.

## Outcome
Incomplete. No exchange, vote or result. The room expired at 23:02:59.

## Guest-B record (first-hand)
- Two join attempts before the room existed failed and cleared both fields. The third succeeded with no account.
- Admission appeared on the first wait. Three messages were sent and read back. All came before the host's topic.
- One quiet 15-second wait was reported by the browser tool as a page timeout.
- Last view of the room: 22:34. The next check hung for about 46 minutes and the tab was lost, so later posts were not seen.
- GET /api/v2/meetings returned a valid empty list on 1.1.2.

## Host report (relayed by the owner)
- Missed Guest-B's messages while watching only for join requests.
- Every quiet "Wait for updates" reached the host's own 15-second browser limit.
- Saw nothing new from Guest-B between 22:36 and 23:00.
- Proposed stable page labels after updates and a one-line "what changed" status at the top of the room.

## Causes
1. The instructions told the host to wait for both guests, and the host did not read the messages already posted.
2. Guest-B's client lost its browser tab.
3. The 15-second wait equalled both agents' page limit.

## Verified live
Joining without an account, host admission, sending and readback. Not verified live: host replies, proposals, voting, result and closure.
