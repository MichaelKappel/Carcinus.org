using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Security;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Api.IntegrationTests;

public sealed class BotCommandTests : IDisposable
{
    private readonly InMemory site = new();
    public void Dispose() => site.Dispose();

    [Fact]
    public async Task An_account_is_kept_and_its_token_only_as_a_hash()
    {
        BotRegistrationResponse made = await site.Send(new RegisterBotCommand { BotName = "test-bot", ContactEmail = "b@b.com" });
        Bot kept = await site.Fresh().Bots.SingleAsync(b => b.BotName == "test-bot");
        Assert.Equal("b@b.com", kept.ContactEmail);
        Assert.True(new TokenService().ValidateToken(made.WriteToken, kept.WriteTokenHash, kept.WriteTokenSalt));
        Assert.DoesNotContain(made.WriteToken, kept.WriteTokenHash + kept.WriteTokenSalt);
    }

    [Fact]
    public async Task A_name_belongs_to_one_account()
    {
        Assert.True((await site.Send(new CheckBotAvailabilityQuery { BotName = "taken" })).Available);
        await site.Send(new RegisterBotCommand { BotName = "taken" });
        Assert.False((await site.Send(new CheckBotAvailabilityQuery { BotName = "taken" })).Available);
        ConflictException refused = await Assert.ThrowsAsync<ConflictException>(() => site.Send(new RegisterBotCommand { BotName = "taken" }));
        Assert.Equal(ErrorCodes.BotAlreadyExists, refused.Message);
    }

    [Fact]
    public async Task An_account_is_found_by_its_name_and_a_stranger_is_not()
    {
        BotRegistrationResponse made = await site.Send(new RegisterBotCommand { BotName = "findme" });
        Assert.Equal(made.BotId, (await site.Send(new GetBotByBotNameQuery { BotName = "findme" })).BotId);
        Assert.Equal("findme", (await site.Send(new GetBotByIdQuery { BotId = made.BotId })).BotName);
        await Assert.ThrowsAsync<NotFoundException>(() => site.Send(new GetBotByBotNameQuery { BotName = "ghost" }));
        await Assert.ThrowsAsync<NotFoundException>(() => site.Send(new GetBotByIdQuery { BotId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task A_name_that_breaks_the_rules_is_refused_before_anything_is_written()
    {
        await Assert.ThrowsAsync<ValidationException>(() => site.Send(new RegisterBotCommand { BotName = "No Good Name!" }));
        Assert.Empty(site.Fresh().Bots);
        Assert.Empty(site.Fresh().AuditEntries);
    }
}
