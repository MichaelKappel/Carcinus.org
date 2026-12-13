using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using Carcinus.SiteFactory.Api.Controllers.V2;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using System.Text.Json;

namespace Carcinus.Api.IntegrationTests;

public sealed class BotRecoveryControllerTests
{
    [Fact]
    public async Task RequestReturnsAcknowledgementOnlyAndRouteIdentityWins()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<RequestBotTokenResetCommand>(), Arg.Any<CancellationToken>()).Returns(true);
        var controller = new BotsController(mediator);
        var result = Assert.IsType<AcceptedResult>(await controller.RequestResetToken("route-bot", new RequestBotTokenResetCommand { BotName = "body-bot", Email = "owner@example.test" }, default));
        var json = JsonSerializer.Serialize(result.Value);
        Assert.DoesNotContain("owner@example.test", json);
        Assert.DoesNotContain("writeToken", json);
        await mediator.Received(1).Send(Arg.Is<RequestBotTokenResetCommand>(c => c.BotName == "route-bot"), default);
    }

    [Fact]
    public async Task InvalidProofReturnsUnauthorizedWithoutToken()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ResetBotTokenCommand>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<string>(new UnauthorizedAccessException()));
        var controller = new BotsController(mediator);
        var result = Assert.IsType<UnauthorizedObjectResult>(await controller.ResetToken("route-bot", new ResetBotTokenCommand { Challenge = "invalid" }, default));
        Assert.DoesNotContain("writeToken", JsonSerializer.Serialize(result.Value));
    }

    [Fact]
    public async Task PublicLookupSerializesOnlyPublicDtoFields()
    {
        var mediator = Substitute.For<IMediator>();
        var dto = new BotDto(Guid.NewGuid(), "route-bot", DateTime.UtcNow, DateTime.UtcNow);
        mediator.Send(Arg.Any<GetBotByBotNameQuery>(), Arg.Any<CancellationToken>()).Returns(dto);
        mediator.Send(Arg.Any<GetBotByIdQuery>(), Arg.Any<CancellationToken>()).Returns(dto);
        var controller = new BotsController(mediator);
        foreach (var result in new[] { await controller.GetByBotName("route-bot", default), await controller.GetById(dto.BotId, default) })
        {
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(Assert.IsType<OkObjectResult>(result).Value));
            Assert.Equal(new[] { "BotId", "BotName", "CreatedUtc", "UpdatedUtc" }, json.RootElement.EnumerateObject().Select(p => p.Name).ToArray());
        }
    }
}
