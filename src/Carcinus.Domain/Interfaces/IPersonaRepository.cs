using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IPersonaRepository
{
    Task<Persona?> GetByIdAsync(Guid personaId, CancellationToken ct = default);
    Task<Persona?> GetBySlugAsync(string slug, CancellationToken ct = default);
    Task<Persona?> GetByBotIdAsync(Guid botId, CancellationToken ct = default);
    Task<List<Persona>> GetAllAsync(CancellationToken ct = default);
    Task<List<Persona>> GetPublishedAsync(CancellationToken ct = default);
    Task<List<Persona>> GetListedAsync(int offset, int limit, CancellationToken ct = default);
    Task AddAsync(Persona persona, CancellationToken ct = default);
    Task UpdateAsync(Persona persona, CancellationToken ct = default);
    Task DeleteAsync(Guid personaId, CancellationToken ct = default);
    Task<Boolean> ExistsBySlugAsync(string slug, CancellationToken ct = default);
}
