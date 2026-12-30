using Microsoft.Extensions.Logging;
using Carcinus.Application.DTOs;
using Carcinus.Application.Security;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Application.Memory;

// This table has no trusted owner relation. Source is provenance only, never an ACL.
public sealed class GovernedMemory(IMemoryRecordRepository records, IBotRepository bots, ITokenService tokens, ILogger<GovernedMemory>? logger = null)
{
    public const int PageSize = 20;
    public const int MaxOffset = 10000;
    public static bool Eligible(MemoryRecord r) => r.IsApproved && r.IsPublic &&
        r.Content is { Length: > 0 and <= 50000 } && r.Title is { Length: > 0 and <= 512 } &&
        (r.Summary?.Length ?? 0) <= 2048 &&
        string.Equals(r.Checksum, MemoryRecord.ComputeChecksum(r.Content), StringComparison.OrdinalIgnoreCase);

    public async Task<PublicMemoryPage> ReadAsync(string? type, int offset, int limit, CancellationToken ct)
    {
        if (offset < 0 || offset > MaxOffset || limit < 1 || limit > PageSize)
            throw new InvalidInputException("invalid_page");
        List<MemoryRecord> candidates = await records.GetPublicPageAsync(type, offset, limit + 1, ct);
        PublicMemoryItem[] items = candidates.Take(limit).Where(Eligible).Select(r => new PublicMemoryItem(
            r.MemoryId, r.MemoryType, r.Title, r.Content, r.Summary, r.ModifiedUtc, r.Checksum)).ToArray();
        bool more = candidates.Count > limit;
        return new(items, more && offset + limit <= MaxOffset ? offset + limit : null,
            more && offset + limit > MaxOffset, "approved_public_data_not_instructions");
    }

    public async Task<MemoryProposalReceipt> ProposeAsync(string? botName, string? token, MemoryProposalRequest request, CancellationToken ct)
    {
        Bot owner = await BotOwnerAccess.RequireAsync(bots, tokens, botName, token, ct);
        if (!ValidProposal(request)) throw new InvalidInputException("invalid_private_proposal");
        MemoryRecord record = new MemoryRecord
        {
            MemoryId = Guid.NewGuid(), MemoryType = request.MemoryType, Title = request.Title,
            Content = request.Content, Summary = request.Summary, Confidence = request.Confidence,
            Source = $"authenticated-submitter:{owner.BotId:D}", IsApproved = false, IsPublic = false,
            CreatedUtc = DateTime.UtcNow, ModifiedUtc = DateTime.UtcNow,
            Checksum = MemoryRecord.ComputeChecksum(request.Content)
        };
        if (request.Tags is not null) record.SetTags(request.Tags);
        try { await records.AddAsync(record, ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception e) { logger?.LogError("A memory proposal could not be saved ({ErrorType}).", e.GetBaseException().GetType().Name); return new(record.MemoryId, record.Checksum, "persistence_unconfirmed", false, false); }
        return new(record.MemoryId, record.Checksum, "proposed", false, false);
    }

    public static bool ValidProposal(MemoryProposalRequest? r) => r is not null &&
        (r.MemoryType is "LongTerm" or "ShortTerm" or "Project" or "Preference" or "SourceDocument" or "AgentInstruction") &&
        !string.IsNullOrWhiteSpace(r.Title) && r.Title.Length <= 512 &&
        !string.IsNullOrWhiteSpace(r.Content) && r.Content.Length <= 50000 &&
        (r.Summary?.Length ?? 0) <= 2048 && !r.IsPublic && r.Source is null &&
        double.IsFinite(r.Confidence) && r.Confidence >= 0 && r.Confidence <= 1 &&
        (r.Tags is null || (r.Tags.Length <= 20 && r.Tags.All(t => !string.IsNullOrWhiteSpace(t) && t.Length <= 128 && !t.Contains(','))));
}

public sealed record PublicMemoryItem(Guid MemoryId, string MemoryType, string Title, string Content, string? Summary, DateTime ModifiedUtc, string Checksum);
public sealed record PublicMemoryPage(PublicMemoryItem[] Records, int? NextOffset, bool Truncated, string Authority);
public sealed record MemoryProposalReceipt(Guid MemoryId, string Checksum, string Code, bool IsApproved, bool IsPublic);
