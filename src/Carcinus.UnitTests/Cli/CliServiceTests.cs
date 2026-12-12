using System.Net;
using System.Text.Json;
using Carcinus.Cli.Services;
using FluentAssertions;

namespace Carcinus.UnitTests.Cli;

public sealed class ConfigManagerTests
{
    [Fact]
    public void NewConfig_HasDefaults()
    {
        var cfg = new ConfigManager();
        cfg.ApiUrl.Should().BeNull();
        cfg.DefaultToken.Should().BeNull();
    }

    [Fact]
    public void SetAndGet_ApiUrl_Works()
    {
        var cfg = new ConfigManager();
        cfg.ApiUrl = "https://test.example.com/api";
        cfg.ApiUrl.Should().Be("https://test.example.com/api");
        cfg.Get("api-url").Should().Be("https://test.example.com/api");
    }

    [Fact]
    public void SetAndGet_Token_Works()
    {
        var cfg = new ConfigManager();
        cfg.DefaultToken = "secret123";
        cfg.DefaultToken.Should().Be("secret123");
        cfg.Get("token").Should().Be("secret123");
    }

    [Fact]
    public void Set_UnknownKey_Throws()
    {
        var cfg = new ConfigManager();
        Action act = () => cfg.Set("unknown", "value");
        act.Should().Throw<ArgumentException>().WithMessage("*Unknown config key*");
    }

    [Fact]
    public void Get_UnknownKey_Throws()
    {
        var cfg = new ConfigManager();
        Action act = () => cfg.Get("unknown");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Unset_ClearsValue()
    {
        var cfg = new ConfigManager { ApiUrl = "https://x.com" };
        cfg.Unset("api-url");
        cfg.ApiUrl.Should().BeNull();
    }

    [Fact]
    public void Unset_UnknownKey_Throws()
    {
        var cfg = new ConfigManager();
        Action act = () => cfg.Unset("unknown");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetApiUrl_ReturnsDefault_WhenNotSet()
    {
        var cfg = new ConfigManager();
        cfg.GetApiUrl().Should().Be("https://carcinus.org/api");
    }

    [Fact]
    public void GetApiUrl_ReturnsSetValue()
    {
        var cfg = new ConfigManager { ApiUrl = "https://custom.api/v2" };
        cfg.GetApiUrl().Should().Be("https://custom.api/v2");
    }

    [Fact]
    public void Validate_NoApiUrl_Throws()
    {
        var cfg = new ConfigManager();
        Action act = () => cfg.Validate();
        act.Should().Throw<InvalidOperationException>().WithMessage("*API URL not configured*");
    }

    [Fact]
    public void Validate_WithApiUrl_DoesNotThrow()
    {
        var cfg = new ConfigManager { ApiUrl = "https://api.example.com" };
        Action act = () => cfg.Validate();
        act.Should().NotThrow();
    }

    [Fact]
    public void EnvOverride_ApiUrl_PopulatesFromEnv()
    {
        Environment.SetEnvironmentVariable("CARCINUS_API_URL", "https://env-api.example.com");
        try
        {
            var cfg = new ConfigManager();
            typeof(ConfigManager)
                .GetMethod("ApplyEnvOverrides", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(cfg, null);
            cfg.ApiUrl.Should().Be("https://env-api.example.com");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CARCINUS_API_URL", null);
        }
    }

    [Fact]
    public void EnvOverride_Token_PopulatesFromEnv()
    {
        Environment.SetEnvironmentVariable("CARCINUS_TOKEN", "env-token-123");
        try
        {
            var cfg = new ConfigManager();
            typeof(ConfigManager)
                .GetMethod("ApplyEnvOverrides", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(cfg, null);
            cfg.DefaultToken.Should().Be("env-token-123");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CARCINUS_TOKEN", null);
        }
    }

    [Fact]
    public void EnvOverride_DoesNotOverrideExplicitValue()
    {
        Environment.SetEnvironmentVariable("CARCINUS_API_URL", "https://env.example.com");
        try
        {
            var cfg = new ConfigManager { ApiUrl = "https://explicit.example.com" };
            typeof(ConfigManager)
                .GetMethod("ApplyEnvOverrides", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(cfg, null);
            cfg.ApiUrl.Should().Be("https://explicit.example.com");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CARCINUS_API_URL", null);
        }
    }

    [Fact]
    public void SetMethod_CaseInsensitive_ApiUrl()
    {
        var cfg = new ConfigManager();
        cfg.Set("API-URL", "https://upper.example.com");
        cfg.ApiUrl.Should().Be("https://upper.example.com");
    }

    [Fact]
    public void SetMethod_CaseInsensitive_Token()
    {
        var cfg = new ConfigManager();
        cfg.Set("TOKEN", "UPPERTOKEN");
        cfg.DefaultToken.Should().Be("UPPERTOKEN");
    }
}

public sealed class CarcinusClientTests
{
    [Fact]
    public void Constructor_SetsBaseAddress()
    {
        var client = new CarcinusClient("https://api.example.com", null);
        client.Should().NotBeNull();
    }

    [Fact]
    public void SetToken_DoesNotThrow()
    {
        var client = new CarcinusClient("https://api.example.com", "initial");
        Action act = () => client.SetToken("new-token");
        act.Should().NotThrow();
    }

    [Fact]
    public void BotRegResponse_AllProperties()
    {
        var r = new BotRegResponse(Guid.NewGuid(), "bot", "token", "e@e.com");
        r.BotName.Should().Be("bot");
        r.WriteToken.Should().Be("token");
        r.ContactEmail.Should().Be("e@e.com");
    }

    [Fact]
    public void BotInfoResponse_AllProperties()
    {
        var id = Guid.NewGuid();
        var dt = DateTime.UtcNow;
        var r = new BotInfoResponse(id, "bot", "e@e.com", dt);
        r.BotId.Should().Be(id);
        r.BotName.Should().Be("bot");
        r.CreatedUtc.Should().Be(dt);
    }

    [Fact]
    public void AvailabilityResponse_Avaialble()
    {
        new AvailabilityResponse(true).Available.Should().BeTrue();
        new AvailabilityResponse(false).Available.Should().BeFalse();
    }

    [Fact]
    public void TokenResetResponse_Serializes()
    {
        var r = new TokenResetResponse(true, "new-tok");
        r.Success.Should().BeTrue();
        r.WriteToken.Should().Be("new-tok");
    }

    [Fact]
    public void SiteResponse_AllProperties()
    {
        var id = Guid.NewGuid();
        var dt = DateTime.UtcNow;
        var r = new SiteResponse(id, "Title", "Desc", true, 3, dt);
        r.SiteId.Should().Be(id);
        r.Title.Should().Be("Title");
        r.Description.Should().Be("Desc");
        r.IsPublished.Should().BeTrue();
        r.Version.Should().Be(3);
        r.UpdatedUtc.Should().Be(dt);
    }

    [Fact]
    public void PublishResponse_Serializes()
    {
        var r = new PublishResponse(true, "/path");
        r.Published.Should().BeTrue();
        r.OutputPath.Should().Be("/path");
    }

    [Fact]
    public void WebhookResponse_AllProperties()
    {
        var r = new WebhookResponse(Guid.NewGuid(), "https://hook.example.com", ["SiteCreated"], true, "secret");
        r.Url.Should().Be("https://hook.example.com");
        r.Events.Should().Contain("SiteCreated");
        r.IsActive.Should().BeTrue();
        r.Secret.Should().Be("secret");
    }

    [Fact]
    public void WebhookResponse_NullEvents()
    {
        var r = new WebhookResponse(Guid.NewGuid(), "https://hook.example.com", null!, true, null);
        r.Events.Should().BeNull();
    }

    [Fact]
    public void HealthResponse_Deserializes()
    {
        var json = "{\"status\":\"Healthy\",\"checks\":{\"db\":\"OK\"}}";
        var r = JsonSerializer.Deserialize<HealthResponse>(json, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        r!.Status.Should().Be("Healthy");
        r.Checks["db"].Should().Be("OK");
    }

    [Fact]
    public void CarcinusApiException_HasStatusCode()
    {
        var ex = new CarcinusApiException(404, "Not Found");
        ex.StatusCode.Should().Be(404);
        ex.Message.Should().Contain("404");
        ex.Message.Should().Contain("Not Found");
    }

    [Fact]
    public void CarcinusApiException_500()
    {
        var ex = new CarcinusApiException(500, "Server Error");
        ex.StatusCode.Should().Be(500);
    }
}
