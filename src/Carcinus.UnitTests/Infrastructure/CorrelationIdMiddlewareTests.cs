using Carcinus.Endpoints.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class CorrelationIdMiddlewareTests
{
    [Theory]
    [InlineData("abc123")]
    [InlineData("4bf92f35-77b3.4da6_a3ce")]
    public async Task An_id_that_the_caller_brings_is_used(string sent) => Assert.Equal(sent, await IdFor(sent));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("<script>")]
    [InlineData("a\nb")]
    [InlineData("12345678901234567890123456789012345678901234567890123456789012345")]
    public async Task Anything_that_is_not_plainly_an_id_is_never_repeated(string? sent)
    {
        string id = await IdFor(sent);
        Assert.Matches("^[0-9a-f]{32}$", id);
        Assert.NotEqual(id, await IdFor(sent));
    }

    private static async Task<string> IdFor(string? sent)
    {
        DefaultHttpContext context = new DefaultHttpContext();
        if (sent != null) context.Request.Headers["X-Correlation-Id"] = sent;
        string during = "";
        await new CorrelationIdMiddleware(c => { during = c.TraceIdentifier; return Task.CompletedTask; }, NullLogger<CorrelationIdMiddleware>.Instance).InvokeAsync(context);
        return during;
    }
}
