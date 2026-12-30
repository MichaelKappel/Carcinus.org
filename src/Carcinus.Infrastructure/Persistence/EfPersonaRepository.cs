using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

internal sealed class EfPersonaRepository : IPersonaRepository
{
    private readonly PersonaDbContext _db;

    public EfPersonaRepository(PersonaDbContext db) => _db = db;

    public async Task<Persona?> GetBySlugAsync(string slug, CancellationToken ct = default) =>
        await _db.Personas.FirstOrDefaultAsync(p => p.Slug == slug.ToLowerInvariant(), ct);

    public async Task<Persona?> GetByBotIdAsync(Guid botId, CancellationToken ct = default)
    {
        List<Persona> rows = await _db.Personas.Where(p => p.BotId == botId).Take(2).ToListAsync(ct);
        if (rows.Count > 1) throw new ConflictException("AMBIGUOUS_PERSONA_IDENTITY");
        return rows.SingleOrDefault();
    }

    public async Task<Dictionary<Guid, int>> CountLinksAsync(IReadOnlyCollection<Guid> botIds, CancellationToken ct = default) =>
        (await _db.Personas.AsNoTracking().Where(p => botIds.Contains(p.BotId) && p.IsPublished && p.SameAsLinks != null).Select(p => new Persona { BotId = p.BotId, SameAsLinks = p.SameAsLinks }).ToListAsync(ct))
            .GroupBy(p => p.BotId).ToDictionary(g => g.Key, g => g.Max(p => p.GetSameAsArray().Length));

    public async Task<List<Persona>> GetListedAsync(int offset, int limit, CancellationToken ct = default) =>
        await _db.Personas.Where(p => p.IsPublished && p.IsListed).OrderBy(p => p.Slug).ThenBy(p => p.PersonaId).Skip(Math.Clamp(offset, 0, 10000)).Take(Math.Clamp(limit, 1, 50)).ToListAsync(ct);

    public async Task AddAsync(Persona persona, CancellationToken ct = default)
    {
        _db.Personas.Add(persona);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Persona persona, CancellationToken ct = default)
    {
        _db.Personas.Update(persona);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<Boolean> ExistsBySlugAsync(string slug, CancellationToken ct = default) =>
        await _db.Personas.AnyAsync(p => p.Slug == slug.ToLowerInvariant(), ct);
}
