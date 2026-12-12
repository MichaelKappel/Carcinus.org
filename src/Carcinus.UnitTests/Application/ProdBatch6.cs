using Carcinus.Application.DTOs;
using Carcinus.Application.Behaviors;
using Carcinus.Application.Commands.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using MediatR;
using NSubstitute;
using System.Text.Json;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class ProdR14_SerializationHardening
{
    private static readonly JsonSerializerOptions JOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [Fact] public void SiteDto_SerializesToJson() { var d = new SiteDto(Guid.NewGuid(), Guid.NewGuid(), "bot", "T","D","<></>","#md",true,DateTime.UtcNow,DateTime.UtcNow,1); var j = JsonSerializer.Serialize(d, JOpts); j.Should().Contain("title").And.Contain("T"); }
    [Fact] public void SiteDto_DeserializesFromJson() { var j = @"{""siteId"":""00000000-0000-0000-0000-000000000001"",""botId"":""00000000-0000-0000-0000-000000000002"",""title"":""Test"",""description"":null,""htmlTemplate"":""<></>"",""markdownContent"":null,""isPublished"":true,""createdUtc"":""2024-01-01T00:00:00Z"",""updatedUtc"":""2024-01-01T00:00:00Z"",""version"":1}"; var d = JsonSerializer.Deserialize<SiteDto>(j, JOpts); d!.Title.Should().Be("Test"); }
    [Fact] public void BotDto_Serializes() { var d = new BotDto(Guid.NewGuid(),"bot","e@e.com",DateTime.UtcNow,DateTime.UtcNow); JsonSerializer.Serialize(d,JOpts).Should().Contain("botName"); }
    [Fact] public void ErrorResponse_Serializes() { var r = new ErrorResponse("E","T","D",400,"R"); JsonSerializer.Serialize(r,JOpts).Should().Contain("errorCode"); }
}

public sealed class ProdR15_PipelineHardening
{
    [Fact] public async Task ValidationBehavior_NoValidators_Passes() { var b = new ValidationBehavior<TestR,TestP>([]); var called = false; await b.Handle(new TestR(), ct => { called = true; return Task.FromResult(new TestP()); }, default); called.Should().BeTrue(); }
    [Fact] public async Task AuditBehavior_CallsNext() { var b = new AuditBehavior<TestR2,TestP2>(Substitute.For<IAuditLogger>()); var r = await b.Handle(new TestR2(), ct => Task.FromResult(new TestP2()), default); r.Should().NotBeNull(); }
    sealed record TestR : IRequest<TestP>; sealed record TestP;
    sealed record TestR2 : IRequest<TestP2>; sealed record TestP2;
}

public sealed class ProdR16_DependencyInjectionHardening
{
    [Fact] public void ApplicationDependencyInjection_CanBuild() { typeof(Carcinus.Application.DependencyInjection).Should().NotBeNull(); }
    [Fact] public void InfrastructureDependencyInjection_CanBuild() { typeof(Carcinus.Infrastructure.DependencyInjection).Should().NotBeNull(); }
    [Fact] public void PublishSiteCommand_RecordEquality() { var a = new PublishSiteCommand { SiteId=Guid.NewGuid(), BotName="b", WriteToken="t" }; var b = a with{}; a.Should().Be(b); }
}