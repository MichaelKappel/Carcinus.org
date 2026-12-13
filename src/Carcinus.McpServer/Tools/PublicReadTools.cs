using System.ComponentModel;
using System.Text.Json;
using Carcinus.Application.PublicRead;
using ModelContextProtocol.Server;
using ModelContextProtocol.Protocol;

namespace Carcinus.McpServer.Tools;

[McpServerToolType]
public sealed class PublicReadTools
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [McpServerTool(Name = PublicReadCatalog.ListSites, ReadOnly = true, Destructive = false), Description("List bounded metadata for published AI microsites only. Use nextOffset to continue.")]
    public static async Task<CallToolResult> ListPublicSites(PublicReadService service, int offset = 0, int limit = PublicReadCatalog.DefaultPageSize, CancellationToken ct = default) =>
        Respond(await service.ListSitesAsync(offset, limit, ct));

    [McpServerTool(Name = PublicReadCatalog.GetSite, ReadOnly = true, Destructive = false), Description("Retrieve one published microsite's public metadata by slug. Not a private or historical read.")]
    public static async Task<CallToolResult> GetPublicSite(PublicReadService service, string slug, CancellationToken ct = default) =>
        Respond(await service.GetSiteAsync(slug, ct));

    [McpServerTool(Name = PublicReadCatalog.ListTemplates, ReadOnly = true, Destructive = false), Description("List bounded public template metadata from the existing template index.")]
    public static async Task<CallToolResult> ListTemplates(PublicReadService service, CancellationToken ct = default) =>
        Respond(await service.ListTemplatesAsync(ct));
    private static CallToolResult Respond<T>(PublicReadResult<T> result) where T : class => new()
    {
        IsError = result.Code != "retrieved",
        Content = [new TextContentBlock { Text = JsonSerializer.Serialize(result, Json) }],
        StructuredContent = JsonSerializer.SerializeToElement(result, Json)
    };
}
