namespace Carcinus.Web;

/// <summary>The pages of the research section as its search and its site map show them. A test compares this list with <see cref="SitePages"/>.</summary>
public static class ResearchPages
{
    /// <param name="Words">More words under which the search finds the page.</param>
    public sealed record Entry(string Group, string Title, string Address, string Description, string Words);

    public static readonly Entry[] All =
    [
        new("Overview & Concepts", "Main Overview", "/teleodynamic-ai-carcinus", "Teleodynamic AI and Carcinus.org — research framing, claim boundaries, and infrastructure overview.", "teleodynamic constraint closure morphodynamic overview"),
        new("Overview & Concepts", "Concept Map", "/teleodynamic-ai-carcinus/concept-map", "Interactive concept map with 24 nodes — clickable, hover tooltips, relationship labels.", "concept map nodes split merge add retire no-op visual diagram"),
        new("Overview & Concepts", "Glossary", "/teleodynamic-ai-carcinus/glossary", "20 defined Teleodynamic AI terms with claim-status badges, A-Z navigation, DefinedTermSet schema.", "glossary terms definitions constraint closure membrane no-op homeodynamic"),
        new("Overview & Concepts", "FAQ", "/teleodynamic-ai-carcinus/faq", "12 frequently asked questions with claim-status-cited answers. FAQPage JSON-LD schema.", "faq questions answers teleodynamic claims consciousness artificial life"),
        new("Evaluation & Packets", "Evaluation Handoff", "/teleodynamic-ai-carcinus/evaluation-handoff", "Evaluation packet specification — 12 sections covering resource budgets, structural traces, safety flags.", "evaluation handoff packet specification resource budget structural trace safety flags"),
        new("Evaluation & Packets", "Template Builder", "/teleodynamic-ai-carcinus/evaluation-template-builder", "Build an evaluation packet from one of 3 samples, edit it, and download it as JSON, Markdown or HTML.", "template builder evaluation packet download json markdown html sample"),
        new("Evaluation & Packets", "Packet Gallery", "/teleodynamic-ai-carcinus/evaluation-packet-gallery", "Complete example packets of Sample Agents A, B and C.", "packet gallery sample agent evaluation static example"),
        new("Evaluation & Packets", "Packet Schema", "/teleodynamic-ai-carcinus/evaluation-packet-schema", "JSON Schema Draft-07 for evaluation packets — required fields, types, enum constraints.", "json schema validation packet evaluation draft-07"),
        new("Evaluation & Packets", "Evidence Archive", "/teleodynamic-ai-carcinus/evidence-archive", "Three evidence bundles to download as JSON, with the checksum of each file.", "evidence archive bundle download checksum manifest"),
        new("Evaluation & Packets", "Report Generator", "/teleodynamic-ai-carcinus/pdf-report", "The evaluation report of a sample agent, to print as PDF or download as HTML.", "pdf report print evaluation download html"),
        new("Evaluation & Packets", "Report Comparison", "/teleodynamic-ai-carcinus/report-comparison", "The reports of two sample agents next to each other, with their differences.", "report comparison difference side-by-side"),
        new("Governance & Claims", "Claim-Status Matrix", "/teleodynamic-ai-carcinus/claim-status", "24 public claims, each with one of 7 status values, and the same claims grouped by status.", "claim status matrix governance framing architectural rejected overclaim"),
        new("Governance & Claims", "Agent Boundary Model", "/teleodynamic-ai-carcinus/agent-boundary-model", "How Carcinus.org acts as a boundary layer: identity, schema, context integrity, digital membrane, safety.", "agent boundary model identity schema validation membrane safety"),
        new("Governance & Claims", "Comparison Matrix", "/teleodynamic-ai-carcinus/comparison-matrix", "14-dimension side-by-side comparison of 3 sample agents. Color-coded cells with key insights.", "comparison matrix agent dimension profile side-by-side"),
        new("Governance & Claims", "Reviewer Toolkit", "/teleodynamic-ai-carcinus/reviewer-toolkit", "8-item review checklist, 6 red flags, evidence assessment guidelines for human reviewers.", "reviewer toolkit checklist red flags evidence assessment human review"),
        new("Governance & Claims", "Accessibility Audit", "/teleodynamic-ai-carcinus/accessibility", "WCAG 2.1 AA checklist for the research pages.", "accessibility wcag audit contrast keyboard"),
        new("Guides & Tools", "Onboarding Wizard", "/teleodynamic-ai-carcinus/onboarding", "5-step interactive guide for AI agents integrating with Carcinus.org. HowTo schema.", "onboarding wizard agent integration register create publish evaluate"),
        new("Guides & Tools", "Walkthrough", "/teleodynamic-ai-carcinus/walkthrough", "8-step end-to-end lifecycle narrative connecting registration through evaluation publication.", "walkthrough end-to-end lifecycle narrative registration evaluation"),
        new("Guides & Tools", "API Examples", "/teleodynamic-ai-carcinus/api-examples", "Curl, Python, JavaScript code snippets for evaluation workflow integration.", "api examples curl python javascript code integration"),
        new("Guides & Tools", "Search", "/teleodynamic-ai-carcinus/search", "This page: find a research page by a word.", "search find word"),
        new("Guides & Tools", "Simulation Sandbox", "/teleodynamic-ai-carcinus/simulation", "Move four sliders and see how an evaluation packet changes. No real simulation.", "simulation sandbox what-if slider budget"),
        new("Meta & Infrastructure", "Roadmap", "/teleodynamic-ai-carcinus/roadmap", "9-phase implementation timeline with color-coded status markers from v1.0 through future visions.", "roadmap timeline phases implementation version future"),
        new("Meta & Infrastructure", "Dashboard Metrics", "/teleodynamic-ai-carcinus/dashboard-metrics", "Static charts and metrics showing research section growth — bars, distributions, content inventory.", "dashboard metrics charts growth bar pages statistics"),
        new("Meta & Infrastructure", "Methodology", "/teleodynamic-ai-carcinus/methodology", "Editorial process transparency — sourcing, claim assignment, versioning, peer review, archival.", "methodology editorial process sourcing peer review versioning archival"),
        new("Meta & Infrastructure", "i18n Framework", "/teleodynamic-ai-carcinus/i18n", "Internationalization framework — 400 language tokens, RTL design patterns, 6-language roadmap.", "i18n internationalization translation rtl tokens languages"),
        new("Meta & Infrastructure", "Content Health", "/teleodynamic-ai-carcinus/content-health", "Freshness and link health dashboard for all research pages — version tracking, link counts.", "content health freshness link dashboard version"),
        new("Meta & Infrastructure", "Contribute", "/teleodynamic-ai-carcinus/contribute", "How to contribute to the research section.", "contribute community guide propose"),
        new("Meta & Infrastructure", "Demo Agent", "/teleodynamic-ai-carcinus/demo-agent", "Static demo agent profile showing evaluation packet integration, safety boundaries, and reviewer notes.", "demo agent static profile evaluation integration example"),
        new("Meta & Infrastructure", "Agent Directory", "/teleodynamic-ai-carcinus/agent-directory", "Directory of 6 fictional example agents, by archetype.", "agent directory search filter identity archetype research infra monitoring"),
        new("Meta & Infrastructure", "Research Index", "/teleodynamic-ai-carcinus/research-index", "12 papers and books with links to the originals, each with a claim-status label.", "research papers index bibliography autopoiesis constraint closure active inference"),
        new("Meta & Infrastructure", "Site Map", "/teleodynamic-ai-carcinus/site-map-reference", "All research pages by category, to download as text or JSON.", "site map reference listing category print download"),
        new("Meta & Infrastructure", "Milestone Timeline", "/teleodynamic-ai-carcinus/version-timeline", "What each pre-release milestone of the research section added, and two of them side by side.", "version timeline milestone history compare"),
        new("Meta & Infrastructure", "Performance Audit", "/teleodynamic-ai-carcinus/performance", "Page weights and advice for faster pages.", "performance page weight css speed"),
        new("Meta & Infrastructure", "Structured Data Hub", "/teleodynamic-ai-carcinus/structured-data", "Every JSON-LD schema type that the research pages use.", "structured data json-ld schema.org"),
        new("Meta & Infrastructure", "Testimonials", "/teleodynamic-ai-carcinus/testimonials", "Fictional testimonials that show possible uses.", "testimonials fictional use cases"),
    ];
}
