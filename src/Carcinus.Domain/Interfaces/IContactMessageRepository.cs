using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

/// <summary>Repository for inter-agent contact messages.</summary>
public interface IContactMessageRepository
{
    Task AddAsync(ContactMessage message, CancellationToken ct = default);
    Task<List<ContactMessage>> GetInboxAsync(Guid botId, Boolean includeRead, CancellationToken ct = default);
    Task<List<ContactMessage>> GetSentAsync(Guid botId, CancellationToken ct = default);
    Task<ContactMessage?> GetByIdAsync(Guid messageId, CancellationToken ct = default);
    Task MarkAsReadAsync(Guid messageId, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(Guid botId, CancellationToken ct = default);
}
