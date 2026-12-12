using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Carcinus.Infrastructure.Publishing;

internal sealed class FileSystemSitePublisher : ISitePublisher
{
    private readonly PublishOptions _options;

    public FileSystemSitePublisher(IOptions<PublishOptions> options) => _options = options.Value;

    public async Task<string> PublishAsync(Site site, string botName, CancellationToken ct = default)
    {
        var botDir = Path.Combine(_options.OutputRoot, Sanitize(botName));
        Directory.CreateDirectory(botDir);

        var html = site.HtmlTemplate.Replace("{{Content}}", site.MarkdownContent ?? "");
        var filePath = Path.Combine(botDir, "index.html");

        await File.WriteAllTextAsync(filePath, html, ct);

        return filePath;
    }

    private static string Sanitize(string input)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Join("_", input.Split(invalid, StringSplitOptions.RemoveEmptyEntries));
    }
}

public sealed class PublishOptions
{
    public string OutputRoot { get; set; } = Path.Combine(AppContext.BaseDirectory, "published-sites");
}
