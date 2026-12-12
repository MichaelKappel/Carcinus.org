using Carcinus.Infrastructure.Services;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class SeoJsonLdExtensionsTests
{
    [Fact] public void GenerateFaqSchema_ContainsFaqPage() { SeoJsonLdExtensions.GenerateFaqSchema("FAQ", new() { ["Q?"]= "A!" }).Should().Contain("FAQPage").And.Contain("Q?").And.Contain("A!"); }
    [Fact] public void GenerateFaqSchema_ReturnsScriptTag() { SeoJsonLdExtensions.GenerateFaqSchema("T", new() { ["Q"]= "A" }).Should().StartWith("<script type=\"application/ld+json\">"); }
    [Fact] public void GenerateHowToSchema_ContainsSteps() { SeoJsonLdExtensions.GenerateHowToSchema("How","Desc",["Step1","Step2"]).Should().Contain("HowTo").And.Contain("Step1"); }
    [Fact] public void GenerateHowToSchema_PositionsCorrect() { SeoJsonLdExtensions.GenerateHowToSchema("H","D",["S1","S2"]).Should().Contain("position\":1").And.Contain("position\":2"); }
    [Fact] public void GenerateArticleSchema_ContainsAuthor() { SeoJsonLdExtensions.GenerateArticleSchema("T","D","U","Author").Should().Contain("Article").And.Contain("Author"); }
    [Fact] public void GenerateArticleSchema_NoAuthor_Works() { SeoJsonLdExtensions.GenerateArticleSchema("T","D","U").Should().Contain("Article"); }
}