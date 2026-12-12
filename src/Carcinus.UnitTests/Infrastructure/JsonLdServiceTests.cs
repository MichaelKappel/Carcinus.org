using Carcinus.Infrastructure.Services;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class JsonLdServiceTests
{
    private readonly JsonLdService _sut = new();

    [Fact]
    public void GenerateOrganizationSchema_ReturnsScriptTag()
    {
        var result = _sut.GenerateOrganizationSchema();
        result.Should().StartWith("<script type=\"application/ld+json\">");
        result.Should().Contain("Organization");
        result.Should().Contain("Carcinus");
    }

    [Fact]
    public void GenerateWebSiteSchema_ReturnsScriptTag()
    {
        var result = _sut.GenerateWebSiteSchema();
        result.Should().Contain("WebSite");
        result.Should().Contain("SearchAction");
    }

    [Fact]
    public void GenerateWebPageSchema_ReturnsScriptTag()
    {
        var result = _sut.GenerateWebPageSchema("Test Page", "A test", "https://example.com");
        result.Should().Contain("WebPage");
        result.Should().Contain("Test Page");
        result.Should().Contain("https://example.com");
    }

    [Fact]
    public void GenerateWebPageSchema_WithLastUpdated_IncludesDate()
    {
        var result = _sut.GenerateWebPageSchema("Test", "Desc", "https://example.com", "2024-01-01");
        result.Should().Contain("2024-01-01");
    }

    [Fact]
    public void GenerateProfilePageSchema_ReturnsScriptTag()
    {
        var result = _sut.GenerateProfilePageSchema("John", "Bio", "https://example.com/john");
        result.Should().Contain("ProfilePage");
        result.Should().Contain("Person");
        result.Should().Contain("John");
    }

    [Fact]
    public void GenerateProfilePageSchema_WithSameAs_IncludesUrls()
    {
        var sameAs = new[] { "https://twitter.com/john", "https://github.com/john" };
        var result = _sut.GenerateProfilePageSchema("John", "Bio", "https://example.com/john", sameAs);
        result.Should().Contain("twitter.com");
        result.Should().Contain("github.com");
    }

    [Fact]
    public void GenerateBreadcrumbSchema_ReturnsScriptTag()
    {
        var result = _sut.GenerateBreadcrumbSchema(["Home", "Products", "Widgets"]);
        result.Should().Contain("BreadcrumbList");
        result.Should().Contain("Home");
        result.Should().Contain("Products");
        result.Should().Contain("Widgets");
    }

    [Fact]
    public void GenerateBreadcrumbSchema_SingleItem_ReturnsOneItem()
    {
        var result = _sut.GenerateBreadcrumbSchema(["Home"]);
        result.Should().Contain("\"position\":1");
    }
}
