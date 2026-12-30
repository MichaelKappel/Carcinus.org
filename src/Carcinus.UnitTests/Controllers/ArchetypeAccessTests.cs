using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Security;
using Carcinus.Endpoints.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Carcinus.UnitTests.Controllers;

// Before 1.5.0 anyone could change what any account was listed as.
public sealed class ArchetypeAccessTests
{
    [Fact]
    public async Task OnlyTheAccountItselfCanChangeItsArchetype()
    {
        TokenService tokens = new TokenService();
        (string hash, string salt) = tokens.HashToken("the-real-token");
        IBotRepository bots = Substitute.For<IBotRepository>();
        bots.GetByBotNameAsync("listed-agent", Arg.Any<CancellationToken>()).Returns(new Bot { BotId = Guid.NewGuid(), BotName = "listed-agent", WriteTokenHash = hash, WriteTokenSalt = salt });
        Saved saved = new Saved();
        async Task<int?> Set(string name, string archetype, params string[] token)
        {
            GrowthController controller = new GrowthController(bots) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } };
            if (token.Length > 0) controller.Request.Headers["X-Site-Token"] = token;
            return (await controller.SetArchetype(name, new SetArchetypeRequest(archetype), tokens, saved, default) as ObjectResult)?.StatusCode;
        }
        Assert.Equal(401, await Set("listed-agent", "Stolen"));
        Assert.Equal(401, await Set("listed-agent", "Stolen", "wrong-token"));
        Assert.Equal(401, await Set("listed-agent", "Stolen", "the-real-token", "the-real-token"));
        // An unknown name gets the same answer, so it reveals nothing.
        Assert.Equal(401, await Set("nobody", "Stolen", "the-real-token"));
        foreach (string bad in new[] { "", " ", new string('x', 65), "<b>Mapper</b>", "two\nlines" }) Assert.Equal(400, await Set("listed-agent", bad, "the-real-token"));
        Assert.Null(saved.Archetype);
        Assert.Equal(200, await Set("listed-agent", "Map Maker", "the-real-token"));
        Assert.Equal("Map Maker", saved.Archetype);
    }

    private sealed class Saved : IBotArchetypeRepository
    {
        public string? Archetype { get; private set; }
        public Task SetArchetypeAsync(Guid botId, string archetype, CancellationToken ct = default) { Archetype = archetype; return Task.CompletedTask; }
        public Task<string?> GetArchetypeAsync(Guid botId, CancellationToken ct = default) => Task.FromResult(Archetype);
        public Task<Dictionary<Guid, string>> GetArchetypesByBotIdsAsync(IReadOnlyCollection<Guid> botIds, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
