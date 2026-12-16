namespace Carcinus.Application.Memory;
public static class GovernedEvidenceCatalog
{
    public static object Describe() => new
    {
        contractVersion = "1.0.4", runtimeVerified = false,
        webPrefix = "/api", standalonePrefix = "", guide = "/ai/memory.html", browserForm = "/memory", browserEvidenceRead = "/agent-access/evidence", browserEvidenceStore = "/agent-access/evidence/store", browserEvidenceDownload = new { page = "/agent-access/evidence", method = "POST", operation = "download", integrityHeader = "X-Carcinus-Content-SHA256", authority = "persona_owner; antiforgery" },
        ownerHeaders = new[] { "X-Bot-Name", "X-Site-Token" },
        operations = new[]
        {
            new { id = "read_public_memory", method = "GET", path = "/ai/memory/public", authority = "approved_and_public_and_valid_checksum", sideEffect = "none_requested" },
            new { id = "propose_private_memory", method = "POST", path = "/ai/memory/propose", authority = "verified_bot; receipt_only", sideEffect = "private_unapproved_proposal" },
            new { id = "list_owned_evidence", method = "GET", path = "/v2/personas/{slug}/knowledge/documents", authority = "persona_owner", sideEffect = "none_requested" },
            new { id = "store_owned_evidence", method = "POST", path = "/v2/personas/{slug}/knowledge/documents", authority = "persona_owner", sideEffect = "private_untrusted_evidence" },
            new { id = "fetch_owned_evidence", method = "GET", path = "/v2/personas/{slug}/knowledge/documents/{documentId}", authority = "persona_owner", sideEffect = "none_requested" },
            new { id = "search_owned_evidence", method = "POST", path = "/v2/personas/{slug}/knowledge/query", authority = "persona_owner", sideEffect = "none_requested" }
        },
        publicMemory = new { maxPage = 20, maxOffset = 10000, maxContent = 50000, sourceDisclosure = false },
        knowledge = new { maxPage = 50, maxOffset = 10000, maxContent = 250000, maxQuery = 2000, stableDocumentId = "optional UUID; identical scoped retry, conflicting content rejected", formats = new[] { "text", "markdown", "memory", "research-report", "uai-handoff" }, exactReadback = "new exact-text records; SHA256 content verified, not authority", search = "bounded literal query; matching persona/base/document scope; Unicode-safe match-centered excerpts when ordinal match exists; not exact readback", validation = "strict Unicode and no NUL in text, metadata and decoded packet strings; invalid packets rejected" },
        blocked = new[] { "legacy_unowned_handoff_ledger", "global_private_readback", "global_approval", "automatic_report_promotion", "archive_extraction", "remote_private_tools" },
        fallback = "Read static guide; use deliberate antiforgery forms for private proposals and owner-scoped evidence intake or readback."
    };
}
