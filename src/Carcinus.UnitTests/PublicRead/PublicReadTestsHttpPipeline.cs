using System.Net;
using System.Text.Json;
using Carcinus.Application.PublicRead;
using Carcinus.Infrastructure.Middleware;
using Carcinus.Infrastructure.PublicRead;
using Carcinus.Web.Filters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Carcinus.UnitTests.PublicRead;

// Runs the real MVC controller over loopback Kestrel with synthetic dependencies.
// Deliberately does not launch either production host or initialize SQL/Hangfire.
public sealed class PublicReadTestsHttpPipeline
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublicReadMvc_RouteBindingStatusCacheAndSafeMethods(bool webPrefix)
    {
        var sites = Substitute.For<IPublicSiteReadRepository>();
        var candidate = new PublicSiteCandidate("sample-agent", "Synthetic", "Public only", DateTime.UnixEpoch, true);
        sites.ListAsync(0, 21, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([candidate]));
        sites.ListAsync(1, 21, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([]));
        sites.ListAsync(2, 21, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<PublicSiteCandidate>>(new PublicReadUnavailableException()));
        sites.FindAsync("sample-agent", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([candidate]));
        sites.FindAsync("draft-agent", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PublicSiteCandidate>>([candidate with { Slug = "draft-agent", IsPublished = false }]));

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [], EnvironmentName = "Development" });
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Services.AddSingleton(sites);
        builder.Services.AddSingleton<IPublicTemplateIndex, EmbeddedPublicTemplateIndex>();
        builder.Services.AddSingleton(PublicReadService.ParseOrigin("https://public.example.test"));
        builder.Services.AddScoped<PublicReadService>();
        builder.Services.AddResponseCaching();
        builder.Services.AddControllers(options =>
        {
            options.Filters.Add<SanitizeInputFilter>();
            if (webPrefix) options.Filters.Add<AgentProblemDetailsResultFilter>();
        }).ConfigureApplicationPartManager(manager =>
        {
            manager.ApplicationParts.Clear();
            manager.ApplicationParts.Add(new AssemblyPart(typeof(PublicReadController).Assembly));
        });
        await using var app = builder.Build();
        app.UseResponseCaching();
        if (webPrefix)
        {
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments("/api", out var remaining))
                {
                    context.Items["OriginalRequestPath"] = context.Request.Path.ToString();
                    context.Request.Path = remaining;
                }
                await next();
            });
        }
        app.UseRouting();
        app.MapControllers();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await app.StartAsync(timeout.Token);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()), Timeout = TimeSpan.FromSeconds(10) };
        string prefix = webPrefix ? "/api/v2/public/" : "/v2/public/";

        async Task<JsonElement> Read(string path, HttpStatusCode expected, string code)
        {
            using var response = await client.GetAsync(prefix + path, timeout.Token);
            Assert.Equal(expected, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore == true);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
            return json.RootElement.Clone();
        }

        var list = await Read("sites", HttpStatusCode.OK, "retrieved");
        Assert.Single(list.GetProperty("data").GetProperty("items").EnumerateArray());
        var empty = await Read("sites?offset=1", HttpStatusCode.OK, "retrieved");
        Assert.Empty(empty.GetProperty("data").GetProperty("items").EnumerateArray());
        var unavailable = await Read("sites?offset=2", HttpStatusCode.ServiceUnavailable, "unavailable");
        Assert.Equal(JsonValueKind.Null, unavailable.GetProperty("data").ValueKind);
        await Read("sites?limit=51", HttpStatusCode.BadRequest, "invalid_input");
        await Read("sites/draft-agent", HttpStatusCode.NotFound, "not_found");
        await Read("sites/a--b", HttpStatusCode.BadRequest, "invalid_input");
        var metadata = await Read("sites/sample-agent", HttpStatusCode.OK, "retrieved");
        Assert.Equal("https://public.example.test/public/sample-agent/", metadata.GetProperty("data").GetProperty("publicUrl").GetString());
        Assert.Equal(new[] { "description", "publicUrl", "slug", "title", "updatedUtc" },
            metadata.GetProperty("data").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
        await Read("templates", HttpStatusCode.OK, "retrieved");
        using var catalog = await client.GetAsync(prefix + "operations", timeout.Token);
        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        Assert.True(catalog.Headers.CacheControl?.NoStore == true);
        using var catalogJson = JsonDocument.Parse(await catalog.Content.ReadAsStringAsync(timeout.Token));
        Assert.Equal(3, catalogJson.RootElement.GetProperty("operations").GetArrayLength());
        Assert.Equal(Carcinus.Application.Discovery.RemoteMcp.Url, catalogJson.RootElement.GetProperty("remoteMcp").GetProperty("url").GetString());

        sites.ClearReceivedCalls();
        using var malformed = await client.GetAsync(prefix + "sites?limit=not-an-integer", timeout.Token);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        using var post = await client.PostAsync(prefix + "sites", null, timeout.Token);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, post.StatusCode);
        await sites.DidNotReceiveWithAnyArgs().ListAsync(default, default, default);
        await sites.DidNotReceiveWithAnyArgs().FindAsync(default!, default);

        using var head = new HttpRequestMessage(HttpMethod.Head, prefix + "sites/sample-agent");
        using var headResult = await client.SendAsync(head, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, headResult.StatusCode);
        Assert.True(headResult.Headers.CacheControl?.NoStore == true);
        Assert.Empty(await headResult.Content.ReadAsByteArrayAsync(timeout.Token));
        await app.StopAsync(timeout.Token);
    }
}
