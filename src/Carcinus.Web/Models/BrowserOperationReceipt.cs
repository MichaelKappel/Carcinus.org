using System.Text.Json;

namespace Carcinus.Web.Models;

public sealed record BrowserOperationReceipt(string Title, int Status, string Data, string ReturnPath)
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static BrowserOperationReceipt Create(string title, int status, object data, string returnPath) => new(title, status, JsonSerializer.Serialize(data, Indented), returnPath);
}
