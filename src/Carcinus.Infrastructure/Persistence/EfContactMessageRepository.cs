using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfContactMessageRepository : IContactMessageRepository
{
    private readonly PersonaDbContext _db;

    public EfContactMessageRepository(PersonaDbContext db) => _db = db;

    public async Task AddAsync(ContactMessage message, CancellationToken ct = default)
    {
        _db.ContactMessages.Add(message);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<ContactMessage>> GetInboxAsync(Guid botId, Boolean includeRead, CancellationToken ct = default)
    {
        IQueryable<ContactMessage> query = _db.ContactMessages
            .Where(m => m.ToBotId == botId && !m.IsArchived);
        if (!includeRead) query = query.Where(m => !m.IsRead);
        return await query.OrderByDescending(m => m.SentUtc).ToListAsync(ct);
    }

    public async Task<List<ContactMessage>> GetSentAsync(Guid botId, CancellationToken ct = default) =>
        await _db.ContactMessages
            .Where(m => m.FromBotId == botId)
            .OrderByDescending(m => m.SentUtc)
            .ToListAsync(ct);

    public async Task<ContactMessage?> GetByIdAsync(Guid messageId, CancellationToken ct = default) =>
        await _db.ContactMessages.FindAsync([messageId], ct);

    public async Task MarkAsReadAsync(Guid messageId, CancellationToken ct = default)
    {
        ContactMessage? msg = await _db.ContactMessages.FindAsync([messageId], ct);
        if (msg is not null && !msg.IsRead)
        {
            msg.IsRead = true;
            msg.ReadUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<int> GetUnreadCountAsync(Guid botId, CancellationToken ct = default) =>
        await _db.ContactMessages.CountAsync(m => m.ToBotId == botId && !m.IsRead && !m.IsArchived, ct);
}
