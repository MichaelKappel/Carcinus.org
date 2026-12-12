using Carcinus.Application.DTOs;
using Carcinus.Domain.Factories;
using FluentAssertions;
using DomainSiteFactory = Carcinus.Domain.Factories.SiteFactory;

namespace Carcinus.UnitTests.Domain.Hardening;

public sealed class R5_ContractHardening
{
    [Fact] public void ErrorResponse_NullRecoveryInstructions_Ok() { var r = new ErrorResponse("C","T","D",400,null,null); r.RecoveryInstructions.Should().BeNull(); }
    [Fact] public void ErrorResponse_ValidationErrors_DictionaryWorks() { var r = new ErrorResponse("C","T","D",400,"R",new(){{"prop",["err"]}}); r.ValidationErrors!["prop"].Should().ContainSingle(); }
    [Fact] public void UpdateSiteRequest_NullAll_NoneChanged() { var r = new UpdateSiteRequest(null,null,null,null,null); r.Title.Should().BeNull(); r.IsPublished.Should().BeNull(); }
    [Fact] public void SiteFactory_ApplyUpdate_NullAll_PreservesOriginal() { var s = DomainSiteFactory.Create(Guid.NewGuid(), "OG","OGD","<orig></orig>","#og"); DomainSiteFactory.ApplyUpdate(s, null, null, null, null, null); s.Title.Should().Be("OG"); s.Description.Should().Be("OGD"); }
    [Fact] public void SiteFactory_ApplyUpdate_NullDescEmptyString() { var s = DomainSiteFactory.Create(Guid.NewGuid(), "T","D","<></>",null); DomainSiteFactory.ApplyUpdate(s, null, "", null, null, null); s.Description.Should().Be(""); }
    [Fact] public void BotFactory_Create_EmptyEmail_Ok() { var b = BotFactory.Create("b","","h","s"); b.ContactEmail.Should().Be(""); }
}
