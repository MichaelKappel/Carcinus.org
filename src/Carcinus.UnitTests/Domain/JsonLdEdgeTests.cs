using Carcinus.Infrastructure.Services;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class JsonLdEdgeTests
{
    private readonly JsonLdService _sut = new();

    [Fact] public void Organization_ContainsUrl() { _sut.GenerateOrganizationSchema().Should().Contain("https://carcinus.org"); }
    [Fact] public void WebSite_ContainsSearchAction() { _sut.GenerateWebSiteSchema().Should().Contain("SearchAction"); }
    [Fact] public void WebPage_LastUpdatedNull_NoDate() { var r = _sut.GenerateWebPageSchema("T","D","U"); r.Should().Contain("WebPage"); r.Should().NotContain("lastReviewed"); }
    [Fact] public void WebPage_LastUpdatedProvided_HasDate() { _sut.GenerateWebPageSchema("T","D","U","2024-01-01").Should().Contain("lastReviewed"); }
    [Fact] public void ProfilePage_NoSameAs_NoUrls() { _sut.GenerateProfilePageSchema("N","D","U").Should().Contain("ProfilePage"); }
    [Fact] public void Breadcrumb_SingleItem_HasPosition1() { _sut.GenerateBreadcrumbSchema(["Home"]).Should().Contain("position\":1"); }
}