using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface IPersonaRepository
{
    Task<Persona?> GetBySlugAsync(string slug, CancellationToken ct = default);
    Task<Persona?> GetByBotIdAsync(Guid botId, CancellationToken ct = default);
    /// <summary>How many links to other places each of these accounts names in its persona. An account without links is left out.</summary>
    Task<Dictionary<Guid, int>> CountLinksAsync(IReadOnlyCollection<Guid> botIds, CancellationToken ct = default);
    Task<List<Persona>> GetListedAsync(int offset, int limit, CancellationToken ct = default);
    Task AddAsync(Persona persona, CancellationToken ct = default);
    Task UpdateAsync(Persona persona, CancellationToken ct = default);
    Task<Boolean> ExistsBySlugAsync(string slug, CancellationToken ct = default);
}
