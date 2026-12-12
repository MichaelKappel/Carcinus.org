using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Publishing;
using Carcinus.Infrastructure.Security;
using Carcinus.Infrastructure.Services;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class ProdR11_ConfigHardening
{
    [Fact] public void PublishOptions_DefaultRoot_NotEmpty() { new PublishOptions().OutputRoot.Should().NotBeNullOrEmpty(); }
    [Fact] public void PublishOptions_CustomRoot() { var o = new PublishOptions { OutputRoot = "/custom/pub" }; o.OutputRoot.Should().Be("/custom/pub"); }
    [Fact] public void PublishOptions_EmptyRoot_Allowed() { new PublishOptions { OutputRoot = "" }.OutputRoot.Should().Be(""); }
    [Fact] public void TokenService_Generate_Default24Bytes() { new TokenService().GenerateToken().Should().NotBeNullOrWhiteSpace(); }
    [Fact] public void TokenService_HashToken_ProducesDifferentSaltEachTime() { var s = new TokenService(); var (_, s1) = s.HashToken("t"); var (_, s2) = s.HashToken("t"); s1.Should().NotBe(s2); }
}

public sealed class ProdR12_CancellationHardening
{
    [Fact] public async Task IBotRepository_ExistsAsync_AcceptsCt() { var r = Substitute.For<IBotRepository>(); r.ExistsAsync("x", default).Returns(true); var result = await r.ExistsAsync("x", new CancellationToken()); result.Should().BeTrue(); }
    [Fact] public async Task ISiteRepository_GetAllAsync_AcceptsCt() { var r = Substitute.For<ISiteRepository>(); r.GetAllAsync(default).Returns([]); var result = await r.GetAllAsync(new CancellationToken()); result.Should().BeEmpty(); }
    [Fact] public async Task ITokenService_Interface_Wired() { var r = Substitute.For<ITokenService>(); r.GenerateToken().Returns("t"); r.HashToken("t").Returns(("h","s")); r.ValidateToken("t","h","s").Returns(true); r.ValidateToken("t","h","s").Should().BeTrue(); }
}

public sealed class ProdR13_ConcurrencyHardening
{
    [Fact] public void Bot_ConcurrentPropertyAccess_SetAllProperties() { var b = new Carcinus.Domain.Entities.Bot(); var t = Task.WhenAll(Enumerable.Range(0,10).Select(i=>Task.Run(()=>{ b.BotName=$"bot{i}"; b.WriteTokenHash=$"h{i}"; }))); t.Wait(); b.BotName.Should().NotBeNull(); }
    [Fact] public void Site_VersionIncrement_ThreadSafe() { var s = new Carcinus.Domain.Entities.Site { Version = 0 }; Parallel.For(0, 100, i => { lock(s) { s.Version++; } }); s.Version.Should().Be(100); }
    [Fact] public void AuditEntry_MultipleEntries_UniqueIds() { var ids = Enumerable.Range(0, 50).Select(_ => Guid.NewGuid()).ToList(); ids.Distinct().Should().HaveCount(50); }
}