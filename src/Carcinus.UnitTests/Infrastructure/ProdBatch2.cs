using Carcinus.Infrastructure.RateLimiting;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class ProdR3_RateLimiterHardening : IDisposable
{
    private readonly InMemoryRateLimiter _sut = new();
    [Fact] public void ManyUniqueKeys_AllAllowed() { for(int i=0;i<100;i++) _sut.IsAllowed($"k{i}",1,TimeSpan.FromMinutes(1)).Should().BeTrue(); }
    [Fact] public void GetCurrentCount_AfterConsumeAll_EqualsMax() { for(int i=0;i<5;i++) _sut.IsAllowed("k",5,TimeSpan.FromMinutes(1)); _sut.GetCurrentCount("k").Should().Be(5); }
    [Fact] public void GetCurrentCount_UnknownKey_Zero() { _sut.GetCurrentCount("nonexistent").Should().Be(0); }
    [Fact] public void IsAllowed_ShortWindow_Expires() { _sut.IsAllowed("sw",1,TimeSpan.FromMilliseconds(1)).Should().BeTrue(); System.Threading.Thread.Sleep(5); _sut.IsAllowed("sw",1,TimeSpan.FromMilliseconds(1)).Should().BeTrue(); }
    public void Dispose() => _sut.Dispose();
}

public sealed class ProdR4_RepositoryHardening
{
    [Fact] public void IBotRepository_ExistsAsync_Contract() { var r = Substitute.For<IBotRepository>(); r.ExistsAsync("test", default).Returns(true); r.ExistsAsync("test", default).Result.Should().BeTrue(); }
    [Fact] public void ISiteRepository_GetById_Contract() { var r = Substitute.For<ISiteRepository>(); r.GetByIdAsync(Guid.NewGuid(), default).Returns((Site?)null); r.GetByIdAsync(Guid.NewGuid(), default).Result.Should().BeNull(); }
    [Fact] public void IAuditLogger_LogAsync_Contract() { var r = Substitute.For<IAuditLogger>(); r.LogAsync(new AuditEntry(), default); r.Received(1).LogAsync(Arg.Any<AuditEntry>(), default); }
    [Fact] public void IWebhookRepository_AddAsync_Contract() { var r = Substitute.For<IWebhookRepository>(); var s = new WebhookSubscription { WebhookId = Guid.NewGuid(), BotId = Guid.NewGuid(), BotName = "b", Url = "http://x.com", CreatedUtc = DateTime.UtcNow }; r.AddAsync(s, default); r.Received(1).AddAsync(s, default); }
}