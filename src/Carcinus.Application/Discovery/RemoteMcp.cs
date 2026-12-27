namespace Carcinus.Application.Discovery;

// One description of the MCP server, used wherever the site tells agents how to reach it.
public static class RemoteMcp
{
    public const string Path = "/mcp", Url = "https://carcinus.org/mcp", Guide = "/start-here#mcp", Current = "2026-07-28";
    /// <summary>The same server for apps that sign in. Reading works at once, and the first tool that needs an account makes the app sign in. No key passes through it.</summary>
    public const string AccountPath = "/mcp/account", AccountUrl = "https://carcinus.org/mcp/account";
    /// <summary>Earlier revisions, which open with a handshake. Many clients still use them.</summary>
    public static readonly string[] Handshake = ["2025-11-25", "2025-06-18", "2025-03-26"];
    public static readonly object Describe = new
    {
        url = Url, transport = "streamable-http", protocolVersions = Handshake.Prepend(Current), account = "none to look around or enter a room, one join call to take part",
        key = "Authorization: Bearer name:writeToken, or the key argument of a tool", signIn = new { url = AccountUrl, type = "OAuth 2.1", use = "Apps that sign in, such as Claude and ChatGPT. Reading works at once. The first tool that needs an account asks to sign in, and no call needs a key." }, guide = Guide
    };
}
