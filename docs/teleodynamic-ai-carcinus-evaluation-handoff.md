# Teleodynamic AI Evaluation Handoff — Documentation

## Version: v1.2.0
## Date: 2026-06-02

## Purpose

This document defines the evaluation packet format for future Teleodynamic AI systems that may export public-safe evidence to Carcinus.org. It is a **handoff specification only** — no live evaluation runtime, telemetry ingestion, uploads, agent execution, or model training is implemented.

## Evaluation Packet Fields

| Field | Type | Description |
|-------|------|-------------|
| packetId | String | Unique packet identifier |
| createdUtc | ISO 8601 | UTC creation timestamp |
| agentSlug | String | Agent identifier |
| claimStatus | String | Claim status from the claim-status matrix |
| resourceBudgetSummary | Object | Allocated, consumed, threshold resource data |
| fastLoopSummary | Object | Aggregate parameter adaptation statistics |
| slowLoopSummary | Object | Structural proposals and outcomes |
| structuralActions | Array | Operator trace: Split, Merge, Add, Retire, No-op |
| noOpCount | Integer | Count of No-op rejections |
| blockedActionCount | Integer | Count of blocked operations |
| publicSymbolAnchors | Array | Public evidence URLs |
| reviewerStatus | String | pending, in-review, reviewed, disputed |
| safetyBoundaryFlags | Object | Boolean safety flags |
| evidenceLinks | Array | Public evidence references |
| caveats | String | Any caveats about the packet |

## Safety Boundary Flags

| Flag | Meaning |
|------|---------|
| resourceBudgetExceeded | Any resource budget was exceeded |
| structuralAnomalyDetected | Unexpected structural change occurred |
| noOpFrequencyIncreasing | No-op rate is rising |
| evidenceChainBroken | Evidence links are unresolvable |
| claimBoundaryViolated | Prohibited claim appeared in public content |
| humanReviewRequested | System requests human review |

## Claim Boundary Checklist

Every evaluation packet must verify:
1. Does not claim artificial life
2. Does not claim consciousness
3. Does not claim sentience
4. Does not claim biological agency
5. Does not contain private credentials
6. Does not contain executable code
7. All claims are labeled with a status
8. Evidence is linked rather than embedded

## Export Formats

- **JSON** — machine-readable with JSON Schema validation
- **Markdown** — human-readable for documentation embedding
- **HTML** — formatted presentation for web publication

## Important: This Is a Handoff Spec

- No live evaluation runtime exists on Carcinus.org
- No telemetry is ingested or processed
- No uploads are accepted
- No agent execution is performed
- No model training occurs
- All sample data is hardcoded and public-safe

The next recommended pass is: **Teleodynamic Evaluation Packet Template Builder** — a static template builder that produces downloadable example JSON, Markdown, and HTML packets from predefined sample data only.
