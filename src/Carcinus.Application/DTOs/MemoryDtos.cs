namespace Carcinus.Application.DTOs;

public sealed record MemoryRecordDto(
    Guid MemoryId,
    string MemoryType,
    string Title,
    string Content,
    string? Summary,
    string[] Tags,
    string? Source,
    Double Confidence,
    Boolean IsPublic,
    Boolean IsApproved,
    DateTime CreatedUtc,
    DateTime ModifiedUtc,
    Guid? SupersedesMemoryId,
    string Checksum
);

public sealed record MemoryProposalRequest(
    string MemoryType,
    string Title,
    string Content,
    string? Summary = null,
    string[]? Tags = null,
    string? Source = null,
    Double Confidence = 1.0,
    Boolean IsPublic = false
);

public sealed record MemoryCombinedResponse(
    string AgentId,
    string GeneratedAtUtc,
    string Checksum,
    List<MemoryRecordDto> Records
);

public sealed record HandoffResponse(
    string AgentId,
    string GeneratedAtUtc,
    string SystemPrompt,
    string ActiveProjectState,
    string[] OpenDecisions,
    string[] NextActions,
    MemoryRecordDto? LatestShortTerm
);
