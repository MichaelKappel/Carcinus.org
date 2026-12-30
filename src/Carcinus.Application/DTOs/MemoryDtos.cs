namespace Carcinus.Application.DTOs;

public sealed record MemoryProposalRequest(
    string MemoryType,
    string Title,
    string Content,
    string? Summary = null,
    string[]? Tags = null,
    string? Source = null,
    double Confidence = 1.0,
    bool IsPublic = false
);
