using Carcinus.Infrastructure.Services;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class SeoMetadataServiceTests
{
    private readonly SeoMetadataService _sut = new();

    [Fact] public void GenerateMetaTags_HasOgTitle() { _sut.GenerateMetaTags("T","D","U").Should().Contain("og:title").And.Contain("T"); }
    [Fact] public void GenerateMetaTags_HasOgDescription() { _sut.GenerateMetaTags("T","D","U").Should().Contain("og:description").And.Contain("D"); }
    [Fact] public void GenerateMetaTags_HasTwitterCard() { _sut.GenerateMetaTags("T","D","U").Should().Contain("twitter:card"); }
    [Fact] public void GenerateMetaTags_HasCanonical() { _sut.GenerateMetaTags("T","D","U").Should().Contain("canonical").And.Contain("U"); }
    [Fact] public void GenerateMetaTags_HasOgImage() { _sut.GenerateMetaTags("T","D","U","/img.png").Should().Contain("og:image"); }
    [Fact] public void GenerateMetaTags_HasTwitterImage() { _sut.GenerateMetaTags("T","D","U","/img.png").Should().Contain("twitter:image"); }
    [Fact] public void GenerateMetaTags_HtmlEncodes() { _sut.GenerateMetaTags("<script>","D","U").Should().NotContain("<script>"); }

    [Fact] public void GenerateRobotsTxt_HasSitemap() { _sut.GenerateRobotsTxt("https://test.com").Should().Contain("Sitemap:"); }
    [Fact] public void GenerateRobotsTxt_HasGPTBot() { _sut.GenerateRobotsTxt("http://x.com").Should().Contain("GPTBot"); }
    [Fact] public void GenerateRobotsTxt_HasClaudeBot() { _sut.GenerateRobotsTxt("http://x.com").Should().Contain("ClaudeBot"); }

    [Fact] public void ValidateHtml_AllPresent_Passes() { var r = _sut.ValidateHtml("<title>T</title><meta name=\"description\" content=\"D\"><link rel=\"canonical\" href=\"U\"><script type=\"application/ld+json\">{}</script><meta property=\"og:title\" content=\"T\"><meta name=\"twitter:card\" content=\"summary\">"); r.Passes.Should().BeTrue(); r.Score.Should().Be(100); }
    [Fact] public void ValidateHtml_NoTitle_ScoreReduced() { var r = _sut.ValidateHtml("no title here"); r.HasTitle.Should().BeFalse(); r.Score.Should().BeLessThan(100); }
    [Fact] public void ValidateHtml_NoDescription_Warns() { var r = _sut.ValidateHtml("<title>T</title>"); r.Warnings.Should().Contain(w => w.Contains("description")); }
    [Fact] public void ValidateHtml_NoJsonLd_Warns() { var r = _sut.ValidateHtml("<title>T</title>"); r.Warnings.Should().Contain(w => w.Contains("JSON-LD")); }
    [Fact] public void ValidateHtml_NoCanonical_Warns() { var r = _sut.ValidateHtml("<title>T</title>"); r.Warnings.Should().Contain(w => w.Contains("canonical")); }
}