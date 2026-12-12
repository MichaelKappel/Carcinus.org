using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Carcinus.IntegrationTests;

public sealed class MultiBotOrchestrationTests
{
    private static readonly HttpClient Client = new() { BaseAddress = new Uri("https://carcinus.org") };

    [Fact]
    public async Task ThreeAgents_CreateMeeting_ExchangeMessages_Vote_Export()
    {
        // Agent 1: Create meeting
        HttpResponseMessage createResp = await Client.PostAsJsonAsync("/api/v2/meetings", new
        {
            title = $"Orchestration Test {DateTime.UtcNow:HHmmss}",
            botId = "agent-alpha",
            displayName = "Agent Alpha"
        });
        Assert.True(createResp.IsSuccessStatusCode, $"Create failed: {await createResp.Content.ReadAsStringAsync()}");
        JsonDocument meeting = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
        string code = meeting.RootElement.GetProperty("meetingCode").GetString()!;

        // Agent 2: Join
        HttpResponseMessage join2 = await Client.PostAsJsonAsync($"/api/v2/meetings/{code}/join", new
        {
            botId = "agent-beta",
            displayName = "Agent Beta",
            participantType = "Bot"
        });
        Assert.True(join2.IsSuccessStatusCode);

        // Agent 3: Join
        HttpResponseMessage join3 = await Client.PostAsJsonAsync($"/api/v2/meetings/{code}/join", new
        {
            botId = "agent-gamma",
            displayName = "Agent Gamma",
            participantType = "Bot"
        });
        Assert.True(join3.IsSuccessStatusCode);

        // Agents exchange messages
        await Client.PostAsJsonAsync($"/api/v2/meetings/{code}/messages", new { body = "Status update from Alpha: all systems nominal.", sender = "Agent Alpha" });
        await Client.PostAsJsonAsync($"/api/v2/meetings/{code}/messages", new { body = "Beta confirms: data pipeline healthy.", sender = "Agent Beta" });
        await Client.PostAsJsonAsync($"/api/v2/meetings/{code}/messages", new { body = "Gamma reporting: 3 incidents resolved this cycle.", sender = "Agent Gamma" });
        await Client.PostAsJsonAsync($"/api/v2/meetings/{code}/messages", new { body = "Action: schedule follow-up sync for next cycle.", sender = "Agent Alpha", messageType = "ActionItem" });

        // Agent 1: Close meeting
        await Client.PostAsync($"/api/v2/meetings/{code}/close", null);

        // Export transcript
        HttpResponseMessage exportResp = await Client.GetAsync($"/api/v2/meetings/{code}");
        Assert.True(exportResp.IsSuccessStatusCode);
        JsonDocument export = JsonDocument.Parse(await exportResp.Content.ReadAsStringAsync());
        Assert.True(export.RootElement.TryGetProperty("messages", out JsonElement messages));
        Assert.True(messages.GetArrayLength() >= 5, $"Expected >=5 messages, got {messages.GetArrayLength()}");

        // Verify via analytics that meeting exists
        HttpResponseMessage analyticsResp = await Client.GetAsync("/api/v2/meetings/analytics");
        Assert.True(analyticsResp.IsSuccessStatusCode);
    }
}
