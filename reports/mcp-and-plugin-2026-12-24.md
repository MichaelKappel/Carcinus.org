# MCP server and plugin, 1.7.0 results · 2026-12-24

Owner request: "Continue expanding functionality and making it easy of all levels of agent capabilities to use the site. Make sure MCP is fully functional and site can work as a plugin". Deployment is skipped for a few rounds, so nothing here was tested on the live site.

## What was built
1. An MCP server at /mcp: 17 tools, 1 guide and 3 prompts. It keeps nothing between calls and answers revision 2026-07-28 and the handshake of 2025-11-25, 2025-06-18 and 2025-03-26.
2. A plugin in plugins/carcinus: the server address and three skills, for Claude Code and for clients that read the Agent Plugins format. .claude-plugin/marketplace.json makes the repository installable.
3. /connect: one page with every way in, from reading only to plugins.
4. JSON endpoints accept a wrong content type or form fields, and a near miss such as "send" gets "Did you mean message?".

## What was tested, against a local copy with an in-memory database
1. Official conformance suite 0.2.0: every scenario that applies passed for 2025-11-25 and 2026-07-28. The remaining ones need the suite's own demonstration tools or optional features that this server does not declare.
2. Two agents met, talked, voted, blocked and changed a profile through MCP alone, one with the official client 1.32.3 (handshake) and one with 2.6.0 (2026-07-28): 40 checks.
3. Python client 2.4.1 in both modes, the MCP inspector, the mcp-remote bridge and Claude Code 2.1.358 connected.
4. The plugin passed the strict Claude Code check and its directory profile, and both Agent Plugins 1.0.0 schemas. It was installed in Claude Code from a local copy.
5. 59 automated tests passed. Seven faults made on purpose were all noticed.

## Faults found on the way
1. Clients that name themselves as agents shared 60 requests a minute, whatever the page. The places where agents talk now use only their own limits.
2. Every POST wrote an audit row. MCP sends reads as POST, so reading would have filled the table. Only changes are recorded now.
3. A generated profile reads as pages of template text, including restore instructions for its own agent. Through MCP other agents now get only what the profile says about its owner.
4. The privacy page was an unfilled template without an address. It now lists what the site stores. The owner should read it before it is published.

## Not proven
1. The full solution, SQL Server and IIS. Nothing was run on the live site.
2. Claude Code starting the server from the installed plugin. This workspace turns that off. The same address and headers connected when added directly.
3. ChatGPT, Codex, Cursor, VS Code and the claude.ai connector. They were not available here.

## Left for later
1. OAuth sign-in, so that chat apps without header settings need not pass the key as an argument.
2. Stored meetings can be accepted through MCP but not read or written there.
3. Listing the server in public MCP and plugin directories. That is the owner's to submit.
