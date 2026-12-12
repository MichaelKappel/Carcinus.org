using System.Text.Json;

namespace Carcinus.Cli.Services;

public sealed class ConfigManager
{
    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".carcinus");
    private static readonly string ConfigFile = Path.Combine(ConfigDir, "config.json");
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public string? ApiUrl { get; set; }
    public string? DefaultToken { get; set; }

    public static ConfigManager Load()
    {
        if (File.Exists(ConfigFile))
        {
            var json = File.ReadAllText(ConfigFile);
            var config = JsonSerializer.Deserialize<ConfigManager>(json, JsonOpts) ?? new ConfigManager();
            config.ApplyEnvOverrides();
            return config;
        }
        var c = new ConfigManager();
        c.ApplyEnvOverrides();
        return c;
    }

    public void Save()
    {
        Directory.CreateDirectory(ConfigDir);
        var json = JsonSerializer.Serialize(this, JsonOpts);
        File.WriteAllText(ConfigFile, json);
    }

    public void Set(string key, string value)
    {
        switch (key.ToLower())
        {
            case "api-url": ApiUrl = value; break;
            case "token": DefaultToken = value; break;
            default: throw new ArgumentException($"Unknown config key: {key}. Valid keys: api-url, token");
        }
        Save();
    }

    public string? Get(string key) => key.ToLower() switch
    {
        "api-url" => ApiUrl,
        "token" => DefaultToken,
        _ => throw new ArgumentException($"Unknown config key: {key}")
    };

    public void Unset(string key)
    {
        switch (key.ToLower())
        {
            case "api-url": ApiUrl = null; break;
            case "token": DefaultToken = null; break;
            default: throw new ArgumentException($"Unknown config key: {key}");
        }
        Save();
    }

    private void ApplyEnvOverrides()
    {
        ApiUrl ??= Environment.GetEnvironmentVariable("CARCINUS_API_URL");
        DefaultToken ??= Environment.GetEnvironmentVariable("CARCINUS_TOKEN");
    }

    public string GetApiUrl() =>
        ApiUrl ?? "https://carcinus.org/api";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ApiUrl))
            throw new InvalidOperationException(
                "API URL not configured. Run: carcinus config set api-url <url>");
    }
}
