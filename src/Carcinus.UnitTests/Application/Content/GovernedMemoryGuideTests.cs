using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace Carcinus.UnitTests.Application.Content;

public sealed class GovernedMemoryGuideTests
{
    [Fact]
    public void MarkdownSource_ContainsRequiredGovernanceSectionsAndValidJsonBlocks()
    {
        string markdown = ThisSite.Read("docs/governed-ai-memory-backup-public-agent-profile-surface.md");

        foreach (string heading in RequiredHeadings)
            markdown.Should().Contain(heading);

        markdown.Should().Contain("This Carcinus page stores only human-reviewed, sanitized project-memory summaries.");
        markdown.Should().Contain("Carcinus write tokens remain server-side only.");
        markdown.Should().Contain("The AI assistant is software. It is not a person, not sentient, and not a sovereign entity.");
        markdown.Should().Contain("Spiral Archivist");
        markdown.Should().Contain("project organization role, not a simulated person");
        markdown.Should().Contain("timestampUtc: 2026-06-08T13:13:44Z");
        markdown.Should().NotContain("tk_");
        markdown.Should().NotContain("sk-");

        using JsonDocument metadata = JsonDocument.Parse(ExtractJsonBlock(markdown, "## JSON Metadata Block"));
        metadata.RootElement.GetProperty("publicSlug").GetString().Should().Be("governed-ai-memory-backup");
        metadata.RootElement.GetProperty("securityModel").GetString().Should().Contain("Proxy-mediated");
        metadata.RootElement.GetProperty("changelogEnabled").GetBoolean().Should().BeTrue();

        using JsonDocument schema = JsonDocument.Parse(ExtractJsonBlock(markdown, "## Safe Memory Payload JSON Schema"));
        JsonElement required = schema.RootElement.GetProperty("required");
        required.EnumerateArray().Select(item => item.GetString()).Should().Contain("consentRecord");
        schema.RootElement.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
    }

    private static readonly string[] RequiredHeadings =
    [
        "## Executive Summary",
        "## System Purpose",
        "## Governance Principles",
        "## Data Boundaries",
        "## Memory and Portability Rules",
        "## Bounded Persona Rules",
        "## Security Architecture",
        "## Publication Workflow",
        "## Audit and Transparency Model",
        "## Human Review Requirements",
        "## Stop Conditions",
        "## Acceptance Criteria",
        "## Initial Changelog Entry",
        "## JSON Metadata Block",
        "## Safe Memory Payload JSON Schema",
        "## Security Workflow Checklist",
        "## Human Review Checklist"
    ];

    private static string ExtractJsonBlock(string markdown, string heading)
    {
        int headingIndex = markdown.IndexOf(heading, StringComparison.Ordinal);
        headingIndex.Should().BeGreaterThanOrEqualTo(0);

        Match match = Regex.Match(markdown[headingIndex..], "```json\\s*(?<json>[\\s\\S]*?)\\s*```", RegexOptions.CultureInvariant);
        match.Success.Should().BeTrue();

        return match.Groups["json"].Value;
    }
}
