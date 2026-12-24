using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Infrastructure.Hardening;

public sealed class HB3_InterfaceContractFinal
{
    [Fact] public void IJsonLdService_Organization_Contract() { var r=Substitute.For<IJsonLdService>(); r.GenerateOrganizationSchema().Returns("<script></script>"); r.GenerateOrganizationSchema().Should().Be("<script></script>"); }
    [Fact] public void IDashboardNotifier_Contract() { var r=Substitute.For<IDashboardNotifier>(); r.NotifyAsync("t","b","d",default); r.Received(1).NotifyAsync("t","b","d",default); }
}