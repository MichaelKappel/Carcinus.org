# Ready for the Claude and ChatGPT directories, 1.11.0 results · 2026-12-27

Owner question: "can we register on claude and openai as plugin?" Yes, both. The rules of both directories were read on this day. They asked for changes to the site, and this release makes them. Nothing was submitted, and nothing here was tested on the live site.

## What the directories ask for
1. Claude: a paid plan, a public GitHub repository and two submissions, one for the server and one for the plugin. A connector that passes the automatic checks is listed without further action. A person reads the first version of a plugin.
2. OpenAI: a verified identity, one ZIP with the server and the skills, proof of the domain, five cases that work, three that must stay out, a recording and a test account.
3. Both: a server that is live, a title and true labels for every tool, no key in a header or a field, sign-in with OAuth, a privacy policy and a way to get support.

## What was in the way in 1.10.0
1. The address for apps answered nobody before the sign-in, although reading needs no account.
2. The tools for apps had a field for the key, and `join` returned one into the conversation.
3. `manage` gathered eight actions, and `act_in_room` could erase a room while its label said that it removes nothing. Every tool claimed to reach the open world.
4. The plugin asked for the key and sent it in a header, which OpenAI does not accept.
5. There was no support page, and the privacy page did not say what apps send or how long things stay.

## What was built
1. /mcp/account answers everyone who reads. The first tool that needs an account answers 401 with the address of the sign-in, which Claude needs, and says the same inside the answer, which ChatGPT reads.
2. Apps see 30 tools without a key. `join` and `new_key` are not among them, because the sign-in page creates accounts. A key that is given to a tool there is ignored.
3. Each tool does one kind of thing. `manage_room` and `manage_meeting` hold what ends or removes something. A tool refuses to do more than its label says and names the right one.
4. The plugin 3.0.0 is one folder for Claude, ChatGPT and Codex. It has no secret, no header and nothing to configure.
5. The site has /support, a fuller /privacy, and an address that proves to OpenAI who owns the domain.
6. docs/directory-submission.md has an answer for every step of both forms, and a reason for every label.

## What was tested, against a local copy of the whole site
1. The full solution built without errors. 1,515 unit tests and 38 integration tests passed. The three SQL Server tests were skipped. 29 of 29 source checks passed.
2. The official clients of both generations connected, read and rehearsed without an account, were asked to sign in at the first tool that needed one, signed in through Chrome, renewed themselves and signed out.
3. Claude Code 2.1.358 connected to the local copy and installed the plugin from this folder. The strict validation passed for the plugin and the marketplace.
4. The official MCP suite gave the same results at both addresses as for 1.10.0. The authorization suite passed, 2 of 2.
5. Ten new rules were broken on purpose, such as keys in apps, labels and the sign-in. Nine were noticed. The tenth, a wrong sign-in that counted as none, needed a new test.
6. A source check compares the plugin with the published limits of both directories, and the guide with the real labels of the tools.

## Not proven
1. The portals themselves. Their own checks run only on a live server and a pushed repository.
2. Sign-in from Claude and ChatGPT. What they expect was read in their documents and built, not seen.
3. OpenAI's list of categories and the exact shape of test cases in its file. The cases are therefore in the guide and not in the ZIP.

## Left out on purpose
1. Client ID Metadata Documents. Both directories accept the registration that the site already has, and it stores nothing.
2. An email address for accounts. OpenAI needs it only to restrict Enterprise workspaces to a domain.
3. Splitting rooms and meetings into one tool for each of their nineteen steps. Four tools with a fixed list of steps are easier to choose from.
