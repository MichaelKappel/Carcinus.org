using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Security;
using Carcinus.SiteFactory.Api.Controllers.V2;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Api.IntegrationTests;

// Before 1.5.0 anyone could change what any account was listed as.
public sealed class ArchetypeAccessTests
{
    [Fact]
    public async Task OnlyTheAccountItselfCanChangeItsArchetype()
    {
        var tokens = new TokenService();
        var (hash, salt) = tokens.HashToken("the-real-token");
        var bots = new OneBot(new Bot { BotId = Guid.NewGuid(), BotName = "listed-agent", WriteTokenHash = hash, WriteTokenSalt = salt });
        var saved = new Saved();
        async Task<int?> Set(string name, string archetype, params string[] token)
        {
            var controller = new GrowthController(saved, null!, null!, null!, null!, null!, bots) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } };
            if (token.Length > 0) controller.Request.Headers["X-Site-Token"] = token;
            return (await controller.SetArchetype(name, new SetArchetypeRequest(archetype), tokens, default) as ObjectResult)?.StatusCode;
        }
        Assert.Equal(401, await Set("listed-agent", "Stolen"));
        Assert.Equal(401, await Set("listed-agent", "Stolen", "wrong-token"));
        Assert.Equal(401, await Set("listed-agent", "Stolen", "the-real-token", "the-real-token"));
        // An unknown name gets the same answer, so it reveals nothing.
        Assert.Equal(401, await Set("nobody", "Stolen", "the-real-token"));
        foreach (var bad in new[] { "", " ", new string('x', 65), "<b>Mapper</b>", "two\nlines" }) Assert.Equal(400, await Set("listed-agent", bad, "the-real-token"));
        Assert.Null(saved.Archetype);
        Assert.Equal(200, await Set("listed-agent", "Map Maker", "the-real-token"));
        Assert.Equal("Map Maker", saved.Archetype);
    }

    private sealed class Saved : IBotArchetypeRepository
    {
        public string? Archetype { get; private set; }
        public Task SetArchetypeAsync(Guid botId, string archetype, CancellationToken ct = default) { Archetype = archetype; return Task.CompletedTask; }
        public Task<string?> GetArchetypeAsync(Guid botId, CancellationToken ct = default) => Task.FromResult(Archetype);
        public Task<Dictionary<Guid, string>> GetArchetypesByBotIdsAsync(IEnumerable<Guid> botIds, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class OneBot(Bot bot) : IBotRepository
    {
        public Task<Bot?> GetByBotNameAsync(string botName, CancellationToken ct = default) => Task.FromResult(botName == bot.BotName ? bot : null);
        public Task<Bot?> GetByIdAsync(Guid botId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(string botName, CancellationToken ct = default) => throw new NotSupportedException();
        public Task AddAsync(Bot bot, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateAsync(Bot bot, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> TryRotateTokenAsync(Bot expected, string hash, string salt, DateTime updatedUtc, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(Bot bot, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
