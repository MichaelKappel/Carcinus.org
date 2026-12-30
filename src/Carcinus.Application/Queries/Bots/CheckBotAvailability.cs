using System.Text.Json.Serialization;
using Carcinus.Application.Messaging;
using Carcinus.Domain;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Application.Queries.Bots;

public sealed record CheckBotAvailabilityQuery : IQuery<AvailabilityResult>
{
    public string BotName { get; init; } = string.Empty;
}

/// <param name="Reason">Why nobody can register this name now.</param>
public sealed record AvailabilityResult(bool Available, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null);

public sealed class CheckBotAvailabilityQueryHandler(IBotRepository bots) : IRequestHandler<CheckBotAvailabilityQuery, AvailabilityResult>
{
    // The same rules as for the registration, or a name would be free here and refused there.
    public async Task<AvailabilityResult> Handle(CheckBotAvailabilityQuery query, CancellationToken ct)
    {
        string? reason = !Slug.IsValid(query.BotName) ? $"A name needs {Slug.Rule}." : Slug.IsReserved(query.BotName) ? Slug.WhyReserved : await bots.ExistsAsync(query.BotName, ct) ? "This name is taken." : null;
        return new(reason == null, reason);
    }
}
