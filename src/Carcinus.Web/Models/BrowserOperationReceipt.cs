using System.Text.Json;

namespace Carcinus.Web.Models;

public sealed record BrowserOperationReceipt(string Title, int Status, string Data, string ReturnPath)
{
    public static BrowserOperationReceipt Create(string title, int status, object data, string returnPath) =>
        new(title, status, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }), returnPath);
}
