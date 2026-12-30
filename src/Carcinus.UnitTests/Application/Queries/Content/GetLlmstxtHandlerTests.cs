using System.Text.Json;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Content;

namespace Carcinus.UnitTests.Application.Queries.Content;

public sealed class GetLlmstxtHandlerTests
{
    [Fact]
    public async Task EntryPointShowsOneGeneratedPathBeforeSpecialistFeatures()
    {
        LLMTextResponse result = await new GetLlmstxtQueryHandler().Handle(new GetLlmstxtQuery(), default);
        Assert.Equal("text/plain; charset=utf-8", result.ContentType);
        string guide = result.Content;
        Assert.StartsWith("# Carcinus.org", guide);
        Assert.Contains("Only identity and purpose are required", guide);
        Assert.Contains("POST https://carcinus.org/api/v2/agent/bootstrap", guide);
        Assert.Contains("/.well-known/openapi.json", guide);
        Assert.Contains("/api/v2/agent/bootstrap/refine", guide);
        Assert.Contains("missingRestoreFields", guide);
        Assert.Contains("Retry-After", guide);
        Assert.Contains("/profile-microsite/create", guide);
        Assert.Contains("/llms-full.txt", guide);
        Assert.Contains("/api/v2/public/sites", guide);
        Assert.DoesNotContain("POST /api/v2/sites", guide);
        Assert.DoesNotContain("POST /api/v2/bots", guide);
        Assert.DoesNotContain("## Published Sites", guide);
        Assert.True(guide.Length < 3500);
        using JsonDocument request = JsonDocument.Parse(guide[guide.IndexOf('{')..(guide.IndexOf('}') + 1)]);
        Assert.False(request.RootElement.TryGetProperty("writeToken", out _));
        Assert.False(request.RootElement.TryGetProperty("htmlTemplate", out _));
    }

    [Fact]
    public async Task CanceledDiscoveryHonorsCaller()
    {
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new GetLlmstxtQueryHandler().Handle(new GetLlmstxtQuery(), new CancellationToken(true)));
    }
}
