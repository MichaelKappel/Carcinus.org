using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Factories;
using Carcinus.Domain.Interfaces;
using Carcinus.Domain.ValueObjects;
using FluentAssertions;
using NSubstitute;
using DomainSiteFactory = Carcinus.Domain.Factories.SiteFactory;

namespace Carcinus.UnitTests.Application.Hardening;

public sealed class ProdR5_CommandEdgeHardening
{
    private readonly IBotRepository _bR = Substitute.For<IBotRepository>();
    private readonly ISiteRepository _sR = Substitute.For<ISiteRepository>();
    private readonly ITokenService _tS = Substitute.For<ITokenService>();
    private readonly ISitePublisher _sP = Substitute.For<ISitePublisher>();
    private readonly MediatR.IMediator _m = Substitute.For<MediatR.IMediator>();

    [Fact] public async Task RegisterBot_BotNameWithHyphens_Works() { _bR.ExistsAsync("my-bot-name", default).Returns(false); _tS.GenerateToken().Returns("t"); _tS.HashToken("t").Returns(("h","s")); var h = new RegisterBotCommandHandler(_bR, _tS, _m); var r = await h.Handle(new RegisterBotCommand { BotName = "my-bot-name" }, default); r.BotName.Should().Be("my-bot-name"); }
    [Fact] public async Task RegisterBot_BotNameNumericOnly_Works() { _bR.ExistsAsync("123456", default).Returns(false); _tS.GenerateToken().Returns("t"); _tS.HashToken("t").Returns(("h","s")); var h = new RegisterBotCommandHandler(_bR, _tS, _m); var r = await h.Handle(new RegisterBotCommand { BotName = "123456" }, default); r.BotName.Should().Be("123456"); }
    [Fact] public async Task CreateSite_LongTitle_Works() { var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" }; _bR.GetByBotNameAsync("b",default).Returns(bot); _tS.ValidateToken("t","h","s").Returns(true); var h = new CreateSiteCommandHandler(_sR, _bR, _tS, _m); var longTitle = new string('A', 512); var r = await h.Handle(new CreateSiteCommand { BotName="b", Title=longTitle, HtmlTemplate="<html></html>", WriteToken="t" }, default); r.Title.Should().Be(longTitle); }
    [Fact] public async Task PublishSite_AlreadyPublished_StillPublishes() { var sid=Guid.NewGuid(); var bot = new Bot { BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="h",WriteTokenSalt="s"}; var site = new Site { SiteId=sid,BotId=bot.BotId,Title="P",HtmlTemplate="<></>",IsPublished=true,CreatedUtc=DateTime.UtcNow,UpdatedUtc=DateTime.UtcNow }; _bR.GetByBotNameAsync("b",default).Returns(bot); _sR.GetByIdAsync(sid,default).Returns(site); _tS.ValidateToken("t","h","s").Returns(true); _sP.PublishAsync(site,"b",default).Returns("/p"); var h = new PublishSiteCommandHandler(_sR,_bR,_sP,_tS,_m); var r = await h.Handle(new PublishSiteCommand { SiteId=sid,BotName="b",WriteToken="t" },default); r.Should().Be("/p"); }
}

public sealed class ProdR6_FactoryHardening
{
    [Fact] public void BotFactory_Create_AllFieldsPopulated() { var b = BotFactory.Create("bb","ee@ee.com","hh","ss"); b.BotName.Should().Be("bb"); b.ContactEmail.Should().Be("ee@ee.com"); b.WriteTokenHash.Should().Be("hh"); b.WriteTokenSalt.Should().Be("ss"); b.BotId.Should().NotBe(Guid.Empty); b.Sites.Should().BeEmpty(); }
    [Fact] public void BotFactory_ResetToken_ChangesTimestamp() { var b = new Bot { BotId=Guid.NewGuid(),BotName="b",WriteTokenHash="oh",WriteTokenSalt="os",UpdatedUtc=DateTime.UtcNow.AddDays(-1) }; var old = b.UpdatedUtc; BotFactory.ResetToken(b,"nh","ns"); b.WriteTokenHash.Should().Be("nh"); b.UpdatedUtc.Should().BeAfter(old); }
    [Fact] public void SiteFactory_ApplyUpdate_MultipleUpdates_IncrementsEach() { var s = DomainSiteFactory.Create(Guid.NewGuid(),"T","D","<></>",null); s.Version = 1; DomainSiteFactory.ApplyUpdate(s,"T2",null,null,null,null); DomainSiteFactory.ApplyUpdate(s,"T3",null,null,null,null); s.Version.Should().Be(3); }
}

public sealed class ProdR7_ValueObjectHardening
{
    [Fact] public void Email_Create_MixedCase_Normalized() { Email.Create("User@Domain.Com")!.Value.Should().Be("user@domain.com"); }
    [Theory] [InlineData("my-bot")] [InlineData("test-123")] [InlineData("abc")] public void BotName_Valid(string n) { BotName.Create(n).Value.Should().Be(n); }
    [Fact] public void BotName_ImplicitConversion() { string s = BotName.Create("hello"); s.Should().Be("hello"); }
}
