# Carcinus.org — Teleodynamic AI Section Long-Term Memory

## Project State: v1.4.0 (2026-06-02)

### Architecture
- .NET 10 ASP.NET Core MVC + Clean Architecture + CQRS
- Razor views with Bootstrap 5 dark theme
- Static JSON metadata files for all research section pages
- IIS deployment on Windows Server at E:\Sites\Carcinus.org\Carcinus.org
- All research pages are static MVC views — no database, no API, no runtime AI
- 14 hard safety boundaries enforced across all pages

### Research Section Pages (11 total)

| # | Route | Purpose |
|---|-------|---------|
| 1 | /teleodynamic-ai-carcinus | Main overview — hero, executive summary, 10 sections, Quick Nav |
| 2 | /teleodynamic-ai-carcinus/concept-map | Static SVG concept map — 24 nodes, 10 relationship types, accessible text |
| 3 | /teleodynamic-ai-carcinus/claim-status | Claim-Status Matrix — 24 rows, 7 status values, full governance tool |
| 4 | /teleodynamic-ai-carcinus/agent-boundary-model | Agent Boundary Model — identity, boundaries, context, membrane, safety |
| 5 | /teleodynamic-ai-carcinus/evaluation-handoff | Evaluation Handoff — packet specification, 12 sections, sample data |
| 6 | /teleodynamic-ai-carcinus/evaluation-template-builder | Template Builder — client-side JS, 3 sample profiles, JSON/MD/HTML download |
| 7 | /teleodynamic-ai-carcinus/evaluation-packet-gallery | Packet Gallery — index with 3 summary cards |
| 8 | /teleodynamic-ai-carcinus/evaluation-packet-gallery/{slug} | Packet Gallery Detail — full packet rendering (3 hardcoded samples) |
| 9 | /teleodynamic-ai-carcinus/faq | FAQ — 12 Q&A pairs, FAQPage JSON-LD schema, claim-status citations |
| 10 | /teleodynamic-ai-carcinus/glossary | Glossary — 20 terms, A-Z nav, DefinedTermSet JSON-LD schema |
| 11 | /teleodynamic-ai-carcinus/demo-agent | Demo Agent — static profile with evaluation integration |

### Static JSON Metadata Files (9 total)
- /teleodynamic-ai-carcinus.json
- /teleodynamic-ai-carcinus/concept-map.json
- /teleodynamic-ai-carcinus/claim-status.json
- /teleodynamic-ai-carcinus/evaluation-handoff.json
- /teleodynamic-ai-carcinus/evaluation-template-builder.json
- /teleodynamic-ai-carcinus/evaluation-packet-gallery.json
- /teleodynamic-ai-carcinus/faq.json
- /teleodynamic-ai-carcinus/glossary.json
- /public/teleodynamic-demo/teleodynamic-evaluation.json

### Navigation State
- Main nav: "Research" link to main overview
- Footer: Teleodynamic AI, FAQ, Glossary, Packet Gallery, Template Builder, Demo Agent
- All pages: breadcrumbs, cross-links in 4-card Explore Further sections
- Main page: Quick Nav directory listing all 9 sub-pages

### Safety Boundaries (All Enforced)
1. No live AI runtime — all content is static Razor views
2. No autonomous learning — no model training or parameter updates
3. No model training — no ML pipelines
4. No active inference — no inference engines
5. No chemical organization simulation
6. No glyph interpreter
7. No autonomous structural edits
8. No metabolic/endogenous resource loop
9. No background self-maintenance tasks
10. No webhook replay or arbitrary external fetches
11. No credential or private key storage
12. No hype language — all claims bounded
13. All claims carry visible status labels
14. Static/public-safe metadata only

### Claim Status Distribution (across 24 rows)
- Framing claims: 7
- Architectural claims: 3
- Implemented static support: 1
- Future handoff: 3
- Research hypothesis: 1
- Not claimed: 6
- Rejected overclaim: 3

### Tests
- 683 unit tests (pre-existing, blocked by McpServer build errors)
- 33 integration tests
- 4 Node.js validation test suites (v1.2.0-v1.4.0)

### Deployment Commands
```bash
dotnet build src/Carcinus.Web/Carcinus.Web.csproj
dotnet publish src/Carcinus.Web -c Release -o publish
robocopy publish E:\Sites\Carcinus.org\Carcinus.org /E /XF "appsettings*.json" "web.config"
iisreset /restart
```

### Next Pass: v1.5.0 — 5 Slices
1. Agent Evaluation Comparison Matrix — side-by-side comparison of 3 sample agents
2. Research Papers Index — curated reading list with claim-status annotations
3. Interactive Concept Map — clickable HTML/CSS nodes with hover tooltips
4. Accessibility Audit — axe-core, contrast fixes, ARIA labels
5. JSON Schema Definition — formal validation schema for evaluation packets
