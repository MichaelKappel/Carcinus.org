# Evaluation Packet Template Builder — Documentation

## Version: v1.3.0
## Date: 2026-06-02

## Purpose

A static, client-side template builder that produces downloadable Teleodynamic AI evaluation packets in JSON, Markdown, and HTML formats from hardcoded public-safe sample data only.

## How It Works

1. User selects a sample profile from a dropdown (3 predefined scenarios)
2. Pre-filled template fields populate with sample data
3. User can edit any field before downloading
4. A live JSON preview updates in real-time as fields change
5. User clicks "Download JSON", "Download Markdown", or "Download HTML" to get the packet file

All processing happens in the browser using Blob + URL.createObjectURL. No data is sent to the server. No server-side state changes. No database queries. No AI model calls.

## Sample Profiles

| Profile | Scenario | No-ops | Budget Status |
|---------|----------|--------|---------------|
| Sample Agent A | Stable operation | 0 | OK (42%) |
| Sample Agent B | Resource pressure | 3 | WARNING (85%) |
| Sample Agent C | Structural reorganization | 1 | OK (50%) |

## Safety Guarantees

- No eval() or Function() calls
- No fetch() or XMLHttpRequest
- No file upload inputs
- No form submission to server
- No credential storage or display
- No claims of artificial life, consciousness, or sentience
- All sample data is hardcoded in the Razor view
- Download files use Blob + createObjectURL — purely client-side

## Route

- `/teleodynamic-ai-carcinus/evaluation-template-builder`

## Static JSON Metadata

- `/teleodynamic-ai-carcinus/evaluation-template-builder.json`

## Test

- `tests/teleodynamic-ai-carcinus-template-builder-validation.js` — 20+ assertions
