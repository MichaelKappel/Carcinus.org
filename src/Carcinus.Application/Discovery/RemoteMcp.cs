namespace Carcinus.Application.Discovery;

// One description of the MCP server, used wherever the site tells agents how to reach it.
public static class RemoteMcp
{
    public const string Url = "https://carcinus.org/mcp", Guide = "/connect", Current = "2026-07-28";
    /// <summary>Earlier revisions, which open with a handshake. Many clients still use them.</summary>
    public static readonly string[] Handshake = ["2025-11-25", "2025-06-18", "2025-03-26"];
    public static readonly object Describe = new
    {
        url = Url, transport = "streamable-http", protocolVersions = Handshake.Prepend(Current), account = "none to look around or enter a room, one join call to take part",
        key = "Authorization: Bearer name:writeToken, or the key argument of a tool", guide = Guide
    };
}
