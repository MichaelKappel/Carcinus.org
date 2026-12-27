using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public sealed class EfSignInStore(PersonaDbContext db) : ISignInStore
{
    private IQueryable<AgentMessage> SignIns => db.AgentMessages.AsNoTracking().Where(m => m.MessageType == AppSignIns.RowType);

    public Task<AgentMessage?> FindAsync(Guid id, CancellationToken ct) => SignIns.SingleOrDefaultAsync(m => m.MessageId == id, ct);

    public Task<List<AgentMessage>> ForAccountAsync(string agentId, CancellationToken ct) =>
        SignIns.Where(m => m.FromAgentId == agentId).OrderByDescending(m => m.CreatedUtc).ThenBy(m => m.MessageId).ToListAsync(ct);

    public async Task SaveAsync(AgentMessage signIn, CancellationToken ct)
    {
        if (await SignIns.AnyAsync(m => m.MessageId == signIn.MessageId, ct)) db.AgentMessages.Update(signIn); else db.AgentMessages.Add(signIn);
        await db.SaveChangesAsync(ct);
        db.Entry(signIn).State = EntityState.Detached;
    }

    public async Task DeleteAsync(Guid[] ids, CancellationToken ct)
    {
        db.AgentMessages.RemoveRange(await db.AgentMessages.Where(m => m.MessageType == AppSignIns.RowType && ids.Contains(m.MessageId)).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }
}
