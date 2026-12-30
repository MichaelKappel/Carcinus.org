using System.Text.Json;
using Carcinus.Domain.Uai;
using Carcinus.Web.Controllers.Api;
using Carcinus.Web.Discovery;
using Carcinus.Web.Uai;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UAIX.AdaptiveInteroperability;

namespace Carcinus.UnitTests.Application.Discovery;

public sealed class AdaptiveInteroperabilityDogfoodTests
{
    [Fact]
    public void CarcinusProfile_DeclaresChangedCapabilitiesWithoutClaimingProof()
    {
        AdaptiveCapabilityProfile profile = CarcinusAdaptiveInteropProfile.Create();

        profile.AgentId.Should().Be("carcinus-public-profile-runtime");
        profile.IsProven(AdaptiveCapabilityNames.JsonPost).Should().BeFalse();
        profile.IsSafeForAutomation.Should().BeFalse();
        profile.IsProven(AdaptiveCapabilityNames.Readback).Should().BeFalse();
        profile.IsProven(AdaptiveCapabilityNames.CompactJson).Should().BeFalse();
        profile.IsProven(AdaptiveCapabilityNames.PublicUrls).Should().BeFalse();
        profile.IsProven(AdaptiveCapabilityNames.BrowserForms).Should().BeFalse();
        profile.StateOf(AdaptiveCapabilityNames.Authentication).Should().Be(AdaptiveCapabilityState.Declared);
        profile.StateOf(AdaptiveCapabilityNames.Mcp).Should().Be(AdaptiveCapabilityState.Missing);
        profile.StateOf(AdaptiveCapabilityNames.A2A).Should().Be(AdaptiveCapabilityState.Missing);
        profile.StateOf(AdaptiveCapabilityNames.ToolUse).Should().Be(AdaptiveCapabilityState.Missing);
    }

    [Fact]
    public void PublicProfileRestore_DoesNotClaimProvenMutationOrRemoteTools()
    {
        AdaptiveCapabilityProfile profile = CarcinusAdaptiveInteropProfile.Create();
        AdaptiveInteropDecision decision = new FallbackChainResolver().Resolve(
            profile,
            CarcinusAdaptiveInteropProfile.PublicProfileRestoreRequest());

        decision.SelectedPath.Should().NotBe(AdaptiveInteropPath.JsonPostWithReadback);
        decision.FallbackChain.Should().Contain(AdaptiveInteropPath.NoOpHumanReview);
        decision.FallbackChain.Should().NotContain(AdaptiveInteropPath.MCP);
        decision.FallbackChain.Should().NotContain(AdaptiveInteropPath.A2A);
    }

    [Fact]
    public void AuthenticationRequiredWork_FallsBackUntilAuthIsProven()
    {
        AdaptiveCapabilityProfile profile = CarcinusAdaptiveInteropProfile.Create();
        AdaptiveInteropDecision decision = new FallbackChainResolver().Resolve(
            profile,
            new AdaptiveInteropRequest
            {
                Operation = "owned_profile_refinement",
                RequiresAuthentication = true,
                RequiresReadback = true
            });

        decision.SelectedPath.Should().NotBe(AdaptiveInteropPath.JsonPostWithReadback);
        decision.HumanReviewRequired.Should().BeTrue();
    }

    [Fact]
    public void Discovery_PublishesPackageRoutesAndBoundaries()
    {
        string json = JsonSerializer.Serialize(CarcinusAdaptiveInteropProfile.Discovery("https://carcinus.org"));

        json.Should().Contain(AdaptiveInteropConstants.PackageId);
        json.Should().Contain(AdaptiveInteropConstants.PackageVersion);
        json.Should().Contain(AdaptiveInteropConstants.CapabilityProfileRoute);
        json.Should().Contain(AdaptiveInteropConstants.RouteMetadataRoute);
        json.Should().Contain(AdaptiveInteropConstants.DecisionRoute);
        json.Should().Contain("https://carcinus.org/mcp");
        json.Should().Contain("a2a");
        json.Should().Contain("notClaimed");
    }

    [Fact]
    public void CapabilityEnvelope_ValidatesAgainstOfficialUaixUaiPackage()
    {
        CapabilityController controller = new()
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        OkObjectResult ok = controller.GetCapability().Should().BeOfType<OkObjectResult>().Subject;
        UaiEnvelope envelope = ok.Value.Should().BeAssignableTo<UaiEnvelope>().Subject;

        UaixPackageEnvelopeValidation validation = UaixPackageEnvelopeValidator.ValidateEnvelopeShape(envelope);

        validation.PackageId.Should().Be("UAIX.UAI");
        validation.PackageVersion.Should().Be("1.0.5");
        validation.UaiVersion.Should().Be("1.0");
        validation.Profile.Should().Be(UaiProfiles.CapabilityStatement);
        validation.IsValid.Should().BeTrue(string.Join("; ", validation.Errors));
        validation.Errors.Should().BeEmpty();
    }
}
