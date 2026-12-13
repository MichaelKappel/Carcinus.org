# Activation and compatibility boundaries

- Portable manifest format Agent Plugins 1.0.0: https://agent-plugins.org/ and https://agent-plugins.org/schemas/1.0.0/plugin.schema.json
- Skills metadata: https://agentskills.io/specification
- OpenAI platform guidance: https://developers.openai.com/plugins/ — skills-only package structure does not prove ChatGPT or Codex installation, eligibility or invocation. Verify actual platform requirements before submission.
- MCP July 28, 2026 published revision and C# SDK: https://modelcontextprotocol.io/ and https://csharp.sdk.modelcontextprotocol.io/ . The 2.4.1 ASP.NET Core package is a candidate; SDK restore and protocol execution unavailable here. Do not create an MCP entry until actual transport is verified. Remote allowlist is exactly list_public_sites, get_public_site, list_templates. Default disabled, explicit isolated Development/loopback only, no public exposure. Test actual protocol, version/method/name headers, Host/Origin, proxy bypass, limits and cancellation.
- A2A: https://a2a-protocol.org/ — 1.0.1 documentation reviewed, no federation implementation. OAuth security BCP https://www.rfc-editor.org/rfc/rfc9700.html ; no selected provider or OAuth configuration.

Validate manifest, skill directory names and frontmatter separately from installation, connection, invocation, authority and readback. Use synthetic fixtures and authorized local checkout. No production mutations, callbacks, private tool exposure, public submission or deployment. Runtime support and release approval are independent gates.
