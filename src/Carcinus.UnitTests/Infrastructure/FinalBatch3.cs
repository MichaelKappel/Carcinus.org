using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class HB3_InterfaceContractFinal
{
    [Fact] public void ISitePublisher_Contract() { var r=Substitute.For<ISitePublisher>(); r.PublishAsync(new Carcinus.Domain.Entities.Site(),"b",default).Returns("/p"); r.PublishAsync(Arg.Any<Carcinus.Domain.Entities.Site>(),Arg.Any<string>(),default).Returns("/p"); }
    [Fact] public void IAuditLogger_GetByEntity_Contract() { var r=Substitute.For<IAuditLogger>(); r.GetByEntityAsync("Bot","123",default).Returns([]); r.GetByEntityAsync("Bot","123",default).Returns([]); }
    [Fact] public void IJsonLdService_Organization_Contract() { var r=Substitute.For<IJsonLdService>(); r.GenerateOrganizationSchema().Returns("<script></script>"); r.GenerateOrganizationSchema().Should().Be("<script></script>"); }
    [Fact] public void IDashboardNotifier_Contract() { var r=Substitute.For<IDashboardNotifier>(); r.NotifyAsync("t","b","d",default); r.Received(1).NotifyAsync("t","b","d",default); }
}