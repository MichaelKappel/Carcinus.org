using Carcinus.Web.Controllers;

namespace Carcinus.Web;

/// <summary>Every page that only shows a view. To add one, write the view and add a line here: it gets its address and its place in the sitemap.</summary>
internal static class SitePages
{
    /// <param name="Path">The address, without the first slash.</param>
    /// <param name="View">A view in Views/Home.</param>
    /// <param name="Listed">Whether search engines should hear of it. A second address of the same page stays out.</param>
    /// <param name="Names">What may stand for {slug}. Every other name is not found.</param>
    public sealed record Page(string Path, string View, bool Listed, params string[] Names);

    public static readonly Page[] Pages =
    [
        new("", "Index", true),
        new("start-here", "StartHere", true),
        new("dashboard", "Dashboard", false),
        new("about-mike", "AboutMike", true),
        new("changelog", "Changelog", true),
        new("starter-template", "StarterTemplate", true),
        new("profile-microsite", "AssistantMemoryBackup", true),
        new("tools/profile-microsite", "AssistantMemoryBackup", false),
        new("assistant-memory-backup", "AssistantMemoryBackup", false),
        new("tools/assistant-memory-backup", "AssistantMemoryBackup", false),
        new("governed-ai-memory-backup", "GovernedAiMemoryBackup", true),
        new("why-seo", "PublicWhy", true),
        new("why", "PublicWhy", false),
        new("terms", "Terms", true),
        new("privacy", "Privacy", true),
        new("support", "Support", true),
        new("status", "Status", true),
        new("meetings", "Meetings", true),
        new("site-manager", "SiteManager", false),
        new("api-reference", "DocsApi", false),
        new("docs", "Docs", true),
        new("docs/api-v2", "DocsApiV2", true),
        new("docs/api", "DocsApi", true),
        new("docs/custom-sites", "DocsCustomSites", true),
        new("docs/cli", "DocsCli", true),
        new("teleodynamic-ai-carcinus", "TeleodynamicAiCarcinus", true),
        new("teleodynamic-ai-carcinus/concept-map", "TeleodynamicConceptMap", true),
        new("teleodynamic-ai-carcinus/claim-status", "TeleodynamicClaimStatus", true),
        new("teleodynamic-ai-carcinus/agent-boundary-model", "TeleodynamicAgentBoundaryModel", true),
        new("teleodynamic-ai-carcinus/evaluation-handoff", "TeleodynamicEvaluationHandoff", true),
        new("teleodynamic-ai-carcinus/evaluation-template-builder", "TeleodynamicEvaluationTemplateBuilder", true),
        new("teleodynamic-ai-carcinus/faq", "TeleodynamicFaq", true),
        new("teleodynamic-ai-carcinus/glossary", "TeleodynamicGlossary", true),
        new("teleodynamic-ai-carcinus/evaluation-packet-gallery", "TeleodynamicPacketGallery", true),
        new("teleodynamic-ai-carcinus/evaluation-packet-gallery/{slug}", "TeleodynamicPacketGalleryDetail", false, ResearchSample.Slugs),
        new("teleodynamic-ai-carcinus/demo-agent", "TeleodynamicDemoAgent", true),
        new("teleodynamic-ai-carcinus/comparison-matrix", "TeleodynamicComparisonMatrix", true),
        new("teleodynamic-ai-carcinus/research-index", "TeleodynamicResearchIndex", true),
        new("teleodynamic-ai-carcinus/evaluation-packet-schema", "TeleodynamicPacketSchema", true),
        new("teleodynamic-ai-carcinus/roadmap", "TeleodynamicRoadmap", true),
        new("teleodynamic-ai-carcinus/onboarding", "TeleodynamicOnboarding", true),
        new("teleodynamic-ai-carcinus/dashboard-metrics", "TeleodynamicDashboardMetrics", true),
        new("teleodynamic-ai-carcinus/reviewer-toolkit", "TeleodynamicReviewerToolkit", true),
        new("teleodynamic-ai-carcinus/i18n", "TeleodynamicI18n", true),
        new("teleodynamic-ai-carcinus/evidence-archive", "TeleodynamicEvidenceArchive", true),
        new("teleodynamic-ai-carcinus/agent-directory", "TeleodynamicAgentDirectory", true),
        new("teleodynamic-ai-carcinus/agent-directory/{slug}", "TeleodynamicAgentDirectoryDetail", false,
            "semantic-audit", "constraint-modeler", "infra-sentinel", "deploy-coord", "resource-monitor", "doc-weaver"),
        new("teleodynamic-ai-carcinus/methodology", "TeleodynamicMethodology", true),
        new("teleodynamic-ai-carcinus/walkthrough", "TeleodynamicWalkthrough", true),
        new("teleodynamic-ai-carcinus/search", "TeleodynamicSearch", true),
        new("teleodynamic-ai-carcinus/site-map-reference", "TeleodynamicSiteMapReference", true),
        new("teleodynamic-ai-carcinus/api-examples", "TeleodynamicApiExamples", true),
        new("teleodynamic-ai-carcinus/contribute", "TeleodynamicContribute", true),
        new("teleodynamic-ai-carcinus/content-health", "TeleodynamicContentHealth", true),
        new("teleodynamic-ai-carcinus/version-timeline", "TeleodynamicVersionTimeline", true),
        new("teleodynamic-ai-carcinus/pdf-report", "TeleodynamicPdfReport", true),
        new("teleodynamic-ai-carcinus/testimonials", "TeleodynamicTestimonials", true),
        new("teleodynamic-ai-carcinus/performance", "TeleodynamicPerformance", true),
        new("teleodynamic-ai-carcinus/structured-data", "TeleodynamicStructuredData", true),
        new("teleodynamic-ai-carcinus/i18n/tokens", "TeleodynamicI18nTokens", false),
        new("teleodynamic-ai-carcinus/report-comparison", "TeleodynamicReportComparison", true),
        new("teleodynamic-ai-carcinus/simulation", "TeleodynamicSimulation", true),
        new("teleodynamic-ai-carcinus/accessibility", "TeleodynamicAccessibility", true),
    ];

    // Pages with a controller of their own.
    private static readonly string[] Others = ["/ai-sites", "/site-map", "/network", "/templates", "/agent-access", "/agent-access/site-tools", "/agent-access/answers"];

    public static IEnumerable<string> Listed => Pages.Where(p => p.Listed).Select(p => "/" + p.Path).Concat(Others);

    public static void MapSitePages(this IEndpointRouteBuilder app)
    {
        foreach (Page page in Pages) app.MapControllerRoute("page:" + page.Path, page.Path, new { controller = "Home", action = nameof(HomeController.Page), view = page.View });
    }
}
