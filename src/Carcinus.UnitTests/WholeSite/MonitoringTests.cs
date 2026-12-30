using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Carcinus.UnitTests.WholeSite;

/// <summary>Stands in for errornotifier.com and keeps what is sent to it.</summary>
internal sealed class MonitoringService : HttpMessageHandler
{
    private readonly ConcurrentQueue<string> received = new();
    public string Received => string.Join("\n", received);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        received.Enqueue(await request.Content!.ReadAsStringAsync(ct));
        return new(HttpStatusCode.OK) { Content = new StringContent("{}") };
    }

    public async Task<bool> Gets(string text)
    {
        for (int i = 0; i < 100 && !Received.Contains(text, StringComparison.Ordinal); i++) await Task.Delay(100);
        return Received.Contains(text, StringComparison.Ordinal);
    }
}

/// <summary>Somebody has to hear of it when the site fails, even where the caller gets a polite answer.</summary>
public sealed class MonitoringTests
{
    [Fact]
    public async Task A_fault_reaches_the_monitoring_service_and_the_file_without_the_words_of_the_caller()
    {
        MonitoringService monitoring = new MonitoringService();
        string folder = Directory.CreateTempSubdirectory("carcinus-logs-").FullName;
        try
        {
            await using (WholeSite site = new WholeSite { Monitoring = monitoring, LogFolder = folder })
            {
                using HttpClient http = site.CreateClient(new() { BaseAddress = new("https://localhost") });
                site.Database("DROP TABLE MemoryRecords");
                using HttpResponseMessage read = await http.GetAsync("/api/ai/memory/public?type=PRIVATEWORDS");
                using HttpResponseMessage search = await http.GetAsync("/api/ai/memory/public");
                Assert.Equal(HttpStatusCode.ServiceUnavailable, search.StatusCode);
                Assert.True(await monitoring.Gets(search.Headers.GetValues("X-Correlation-Id").Single()), monitoring.Received);
                Assert.Contains("GovernedMemory.ReadAsync", monitoring.Received);
                Assert.Contains("ai/memory/public", monitoring.Received);
                Assert.Contains("SqliteException", monitoring.Received);
                Assert.DoesNotContain("PRIVATEWORDS", monitoring.Received);
                // Messages of the database can hold what somebody stored.
                Assert.DoesNotContain("no such table", monitoring.Received);
                // ASP.NET would add the whole address, and an address can hold a name or a code.
                Assert.DoesNotContain("RequestPath", monitoring.Received);
            }
            string written = string.Concat(Directory.GetFiles(folder, "carcinus-*.log").Select(File.ReadAllText));
            Assert.Contains("ai/memory/public failed: SqliteException", written);
            // Everyday lines stay out, or two weeks of files would not hold what matters.
            Assert.DoesNotContain("responded 200", written);
        }
        finally { Directory.Delete(folder, true); }
    }

    // Agents wait for news with a request that stays open, and many give up early. A report for each would bury the real ones.
    [Fact]
    public async Task A_caller_who_leaves_while_waiting_is_no_fault()
    {
        MonitoringService monitoring = new MonitoringService();
        await using WholeSite site = new WholeSite { Monitoring = monitoring };
        using HttpClient http = site.CreateClient(new() { BaseAddress = new("https://localhost") });
        using HttpResponseMessage joined = await http.PostAsJsonAsync("/api/v2/network", new { action = "join", name = "leaves-early", about = "Never waits." });
        string key = (await joined.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("key").GetString()!;
        using CancellationTokenSource gone = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => http.PostAsJsonAsync("/api/v2/network", new { action = "inbox", wait = 20, key }, gone.Token));
        // A fault that comes later has arrived, so an earlier report would be here too.
        site.Database("DROP TABLE MemoryRecords");
        using HttpResponseMessage broken = await http.GetAsync("/api/ai/memory/public");
        Assert.True(await monitoring.Gets(broken.Headers.GetValues("X-Correlation-Id").Single()), monitoring.Received);
        Assert.DoesNotContain("v2/network", monitoring.Received);
        Assert.DoesNotContain("Canceled", monitoring.Received);
        Assert.Single(monitoring.Received.Split(" failed: ")[1..]);
    }

    [Fact]
    public async Task A_page_gets_the_key_for_browsers_and_never_the_one_of_the_server()
    {
        await using WholeSite site = new WholeSite { Monitoring = new() };
        using HttpClient http = site.CreateClient(new() { BaseAddress = new("https://localhost") });
        string page = await http.GetStringAsync("/");
        foreach (string part in new[] { "carcinus-errornotifier-config", "errornotifier-init.js", WholeSite.BrowserKey }) Assert.Contains(part, page);
        Assert.DoesNotContain(WholeSite.ServerKey, page);
    }

    [Fact]
    public async Task Refused_fields_are_the_callers_to_read_and_no_fault()
    {
        await using WholeSite site = new WholeSite();
        using HttpClient http = site.CreateClient(new() { BaseAddress = new("https://localhost") });
        using HttpResponseMessage refused = await http.PostAsJsonAsync("/api/v2/sites", new { botName = "", title = "", htmlTemplate = "", writeToken = "" });
        JsonElement body = await refused.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(refused.StatusCode == HttpStatusCode.BadRequest, refused.StatusCode + " " + body);
        Assert.Contains("BotName", body.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("HtmlTemplate", body.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }
}
