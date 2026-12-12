using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Carcinus.Sdk;

public sealed class CarcinusMeetingClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;

    public CarcinusMeetingClient(string baseUrl = "https://carcinus.org", string? sessionToken = null)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _http = new HttpClient { BaseAddress = new Uri(_baseUrl), Timeout = TimeSpan.FromSeconds(30) };
        if (!string.IsNullOrWhiteSpace(sessionToken))
            _http.DefaultRequestHeaders.Add("X-Carcinus-Session", sessionToken);
    }

    public async Task<MeetingCreated?> CreateMeetingAsync(string title, string? description = null, string? botId = null, string? displayName = null, CancellationToken ct = default)
    {
        HttpResponseMessage resp = await _http.PostAsJsonAsync("/api/v2/meetings", new { title, description, botId, displayName }, ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<MeetingCreated>(cancellationToken: ct);
    }

    public async Task<MeetingDetail?> GetMeetingAsync(string meetingCode, CancellationToken ct = default)
    {
        return await _http.GetFromJsonAsync<MeetingDetail>($"/api/v2/meetings/{meetingCode}", ct);
    }

    public async Task<string?> JoinMeetingAsync(string meetingCode, string displayName, string participantType = "Human", CancellationToken ct = default)
    {
        HttpResponseMessage resp = await _http.PostAsJsonAsync($"/api/v2/meetings/{meetingCode}/join", new { displayName, participantType }, ct);
        resp.EnsureSuccessStatusCode();
        return meetingCode;
    }

    public async Task<MessagePosted?> PostMessageAsync(string meetingCode, string body, string? sender = null, string? messageType = null, Guid? replyTo = null, CancellationToken ct = default)
    {
        HttpResponseMessage resp = await _http.PostAsJsonAsync($"/api/v2/meetings/{meetingCode}/messages", new { body, sender, messageType, replyToMessageId = replyTo }, ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<MessagePosted>(cancellationToken: ct);
    }

    public async Task<List<MeetingListItem>?> ListMeetingsAsync(string? status = null, string? search = null, int limit = 20, CancellationToken ct = default)
    {
        string url = $"/api/v2/meetings?limit={limit}";
        if (!string.IsNullOrWhiteSpace(status)) url += $"&status={status}";
        if (!string.IsNullOrWhiteSpace(search)) url += $"&search={Uri.EscapeDataString(search)}";
        return await _http.GetFromJsonAsync<List<MeetingListItem>>(url, ct);
    }

    public async Task CloseMeetingAsync(string meetingCode, CancellationToken ct = default)
    {
        HttpResponseMessage resp = await _http.PostAsync($"/api/v2/meetings/{meetingCode}/close", null, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task<MeetingSummary?> GetSummaryAsync(string meetingCode, CancellationToken ct = default)
    {
        return await _http.GetFromJsonAsync<MeetingSummary>($"/api/v2/meetings/{meetingCode}/summary", ct);
    }

    public async Task<string?> CreateSessionAsync(string name, CancellationToken ct = default)
    {
        HttpResponseMessage resp = await _http.PostAsJsonAsync("/api/v2/meetings/sessions", new { name }, ct);
        resp.EnsureSuccessStatusCode();
        JsonDocument doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        return doc.RootElement.GetProperty("token").GetString();
    }

    public void Dispose() => _http.Dispose();
}

public sealed class MeetingCreated
{
    [JsonPropertyName("meetingCode")] public string MeetingCode { get; set; } = "";
    [JsonPropertyName("meetingUrl")] public string? MeetingUrl { get; set; }
    [JsonPropertyName("apiUrl")] public string? ApiUrl { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("createdAtUtc")] public string? CreatedAtUtc { get; set; }
    [JsonPropertyName("replayId")] public string? ReplayId { get; set; }
    [JsonPropertyName("sdkSnippets")] public object? SdkSnippets { get; set; }
}

public sealed class MeetingDetail
{
    [JsonPropertyName("meetingCode")] public string MeetingCode { get; set; } = "";
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("messageCount")] public int MessageCount { get; set; }
    [JsonPropertyName("createdAtUtc")] public string? CreatedAtUtc { get; set; }
}

public sealed class MessagePosted
{
    [JsonPropertyName("meetingMessageId")] public string? MeetingMessageId { get; set; }
    [JsonPropertyName("sequenceNumber")] public int SequenceNumber { get; set; }
    [JsonPropertyName("createdAtUtc")] public string? CreatedAtUtc { get; set; }
    [JsonPropertyName("checksum")] public string? Checksum { get; set; }
    [JsonPropertyName("replyTo")] public string? ReplyTo { get; set; }
}

public sealed class MeetingListItem
{
    [JsonPropertyName("meetingCode")] public string MeetingCode { get; set; } = "";
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("participantCount")] public int ParticipantCount { get; set; }
    [JsonPropertyName("messageCount")] public int MessageCount { get; set; }
}

public sealed class MeetingSummary
{
    [JsonPropertyName("meetingCode")] public string MeetingCode { get; set; } = "";
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("participants")] public int Participants { get; set; }
    [JsonPropertyName("messageCount")] public int MessageCount { get; set; }
    [JsonPropertyName("keyTopics")] public List<string>? KeyTopics { get; set; }
    [JsonPropertyName("aiPrompt")] public string? AiPrompt { get; set; }
}
