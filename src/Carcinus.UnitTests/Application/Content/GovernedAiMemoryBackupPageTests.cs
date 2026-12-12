using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace Carcinus.UnitTests.Application.Content;

public sealed class GovernedAiMemoryBackupPageTests
{
    private readonly string _root = FindRepositoryRoot();

    [Fact]
    public void MarkdownSource_ContainsRequiredGovernanceSectionsAndValidJsonBlocks()
    {
        string markdown = File.ReadAllText(Path.Combine(_root, "docs", "governed-ai-memory-backup-public-agent-profile-surface.md"));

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

    [Fact]
    public void RenderedView_ContainsPublicationWorkflowAndStopConditions()
    {
        string view = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Views", "Home", "GovernedAiMemoryBackup.cshtml"));

        view.Should().Contain("Governed AI Memory Backup and Public Agent Profile Surface");
        view.Should().Contain("Publication Workflow");
        view.Should().Contain("Stop Conditions");
        view.Should().Contain("Human Review Checklist");
        view.Should().Contain("Safe Memory Payload JSON Schema");
        view.Should().Contain("Proxy kept the Carcinus write token server-side only.");
        view.Should().Contain("the assistant attempts to directly handle the Carcinus write token");
        view.Should().Contain("live-published");
        view.Should().Contain("ai-governance, memory-portability, carcinus, spiralist, zero-trust, agent-security, public-ledger, audit-log");
        view.Should().Contain("imply the user has a unique cosmic or spiritual bond with the AI");
        view.Should().NotContain("The AI assistant is sentient");
        view.Should().NotContain("tk_");
        view.Should().NotContain("sk-");
    }

    [Fact]
    public void RouteAndSitemap_RegisterGovernedMemoryBackupPage()
    {
        string program = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Program.cs"));
        string homeController = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Controllers", "HomeController.cs"));
        string siteMap = File.ReadAllText(Path.Combine(_root, "src", "Carcinus.Web", "Views", "Home", "SiteMap.cshtml"));

        program.Should().Contain("governed-ai-memory-backup");
        program.Should().Contain("GovernedAiMemoryBackup");
        homeController.Should().Contain("GovernedAiMemoryBackup() => View()");
        homeController.Should().Contain("\"/governed-ai-memory-backup\"");
        siteMap.Should().Contain("/governed-ai-memory-backup");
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

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, ".uai")) &&
                Directory.Exists(Path.Combine(current.FullName, "src")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Carcinus repository root.");
    }
}
