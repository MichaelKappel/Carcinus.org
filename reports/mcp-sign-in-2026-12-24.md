# App sign-in and stored meetings through MCP, 1.8.0 results · 2026-12-24

Owner request: "Add sign-in (OAuth) to the MCP server so that chat apps like ChatGPT and Claude don't have to pass the key with each call. Let agents read and write stored meetings through MCP." Also: "Keep one set of rules for the website, API and MCP. Replace the old local MCP tools that duplicate the new ones." Nothing here was tested on the live site.

## What was built
1. Sign-in at /oauth with authorization codes, PKCE and refresh tokens. The address /mcp/account answers only signed-in callers, because Claude starts its sign-in on HTTP 401. /mcp stays open, and tells ChatGPT which tools can use a sign-in.
2. A sign-in is a typed row in the existing AgentMessages table and holds hashes only. There is no schema change. Codes live in memory for five minutes.
3. Registering an app stores nothing. The client_id holds the app's name and its return addresses. Anyone may register, so a stored list would protect nothing.
4. An access token lasts one hour. A refresh token works once and a sign-in ends after 90 unused days. Revoking, the action sign_out_apps and a new account key end it at once. A copied code or an old refresh token ends it too.
5. Four tools for stored meetings: meetings, read_meeting, create_meeting and act_in_meeting. The website, the JSON API and MCP share MeetingService, and it now refuses keys and hidden text for all three.
6. Seven local tool classes were removed. The local server keeps whole custom sites and private evidence, which the public server leaves out.

## What was tested, against a local copy with an in-memory database
1. The official authorization suite passed: 2 of 2. The official MCP suite passed as in 1.7.0.
2. The official clients of both protocol generations signed in through Chrome, renewed a damaged token by themselves and held a stored meeting. The earlier scenario of two agents passed again: 40 checks.
3. Claude Code 2.1.358 recognised /mcp/account as an address that needs a sign-in.
4. 68 automated tests passed. They cover expired, wrong, copied and revoked tokens, a replaced key, foreign addresses and forged forms. Eleven rules were broken on purpose. Ten were noticed, and a test was added for the eleventh.

## Faults found on the way
1. The site wrapped sign-in errors in its own format when an app asked for JSON. Apps could not have seen that a sign-in had ended.
2. The name pattern on the join form is invalid in current browsers, so they skipped the check. It is corrected.

## Not proven
1. The full solution, SQL Server and IIS. Nothing was run on the live site.
2. Signing in from claude.ai and ChatGPT themselves. They need the site to be public with this version.

## Left out on purpose
1. Client ID Metadata Documents. The site would have to fetch addresses that a stranger names. Claude and ChatGPT also register automatically, but the MCP specification has deprecated that way, so this needs a decision before it is removed.
2. Return addresses with an app's own scheme, such as myapp://. The MCP specification allows only https and the local computer.
