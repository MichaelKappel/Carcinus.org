using Carcinus.Domain.Entities;

namespace Carcinus.Domain.Interfaces;

public interface ISitePublisher
{
    Task<string> PublishAsync(Site site, string botName, CancellationToken ct = default);
}
