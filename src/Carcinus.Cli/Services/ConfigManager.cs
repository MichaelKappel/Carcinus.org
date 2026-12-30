using System.Text.Json;

namespace Carcinus.Cli.Services;

public sealed class ConfigManager
{
    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".carcinus");
    private static readonly string DefaultConfigFile = Path.Combine(ConfigDir, "config.json");
    private string _configFile = DefaultConfigFile;
    private bool _apiUrlFromEnvironment;
    private bool _tokenFromEnvironment;
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public string? ApiUrl { get; set; }
    public string? DefaultToken { get; set; }

    public static ConfigManager Load(string? configFile = null)
    {
        string path = Path.GetFullPath(configFile ?? DefaultConfigFile);
        ConfigManager config = File.Exists(path)
            ? JsonSerializer.Deserialize<ConfigManager>(File.ReadAllText(path), JsonOpts) ?? new ConfigManager()
            : new ConfigManager();
        config._configFile = path;
        config.ApplyEnvOverrides();
        return config;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_configFile)!);
        // Environment-supplied values are session configuration, not consent to persist secrets.
        ConfigManager snapshot = new ConfigManager
        {
            ApiUrl = _apiUrlFromEnvironment ? null : ApiUrl,
            DefaultToken = _tokenFromEnvironment ? null : DefaultToken
        };
        File.WriteAllText(_configFile, JsonSerializer.Serialize(snapshot, JsonOpts));
    }

    public void Set(string key, string value)
    {
        switch (key.ToLowerInvariant())
        {
            case "api-url": ApiUrl = value; _apiUrlFromEnvironment = false; break;
            case "token": DefaultToken = value; _tokenFromEnvironment = false; break;
            default: throw new ArgumentException($"Unknown config key: {key}. Valid keys: api-url, token");
        }
        Save();
    }

    public string? Get(string key) => key.ToLowerInvariant() switch
    {
        "api-url" => ApiUrl,
        "token" => DefaultToken,
        _ => throw new ArgumentException($"Unknown config key: {key}")
    };

    public string GetDisplayValue(string key)
    {
        string? value = Get(key);
        return value is null ? "not set" : string.Equals(key, "token", StringComparison.OrdinalIgnoreCase) ? "****" : value;
    }

    public void Unset(string key)
    {
        switch (key.ToLowerInvariant())
        {
            case "api-url": ApiUrl = null; _apiUrlFromEnvironment = false; break;
            case "token": DefaultToken = null; _tokenFromEnvironment = false; break;
            default: throw new ArgumentException($"Unknown config key: {key}");
        }
        Save();
    }

    private void ApplyEnvOverrides()
    {
        if (ApiUrl is null)
        {
            ApiUrl = Environment.GetEnvironmentVariable("CARCINUS_API_URL");
            _apiUrlFromEnvironment = ApiUrl is not null;
        }
        if (DefaultToken is null)
        {
            DefaultToken = Environment.GetEnvironmentVariable("CARCINUS_TOKEN");
            _tokenFromEnvironment = DefaultToken is not null;
        }
    }

    public string GetApiUrl() =>
        ApiUrl ?? "https://carcinus.org";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ApiUrl))
            throw new InvalidOperationException(
                "API URL not configured. Run: carcinus config set api-url <url>");
    }
}
