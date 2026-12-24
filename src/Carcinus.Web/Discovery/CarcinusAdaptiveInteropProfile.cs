using UAIX.AdaptiveInteroperability;

namespace Carcinus.Web.Discovery;

public static class CarcinusAdaptiveInteropProfile
{
    public static AdaptiveCapabilityProfile Create(string baseUrl = "https://carcinus.org")
    {
        string root = NormalizeBaseUrl(baseUrl);
        return new AdaptiveCapabilityProfile
        {
            AgentId = "carcinus-public-profile-runtime",
            DisplayName = "Carcinus.org public profile restore and handoff",
            AgentKind = "runtime-orchestrator",
            PublicBaseUrl = new Uri(root),
            IsSafeForAutomation = false,
            Capabilities = new(StringComparer.OrdinalIgnoreCase)
            {
                [AdaptiveCapabilityNames.JsonPost] = AdaptiveCapabilityState.Declared,
                [AdaptiveCapabilityNames.Readback] = AdaptiveCapabilityState.Declared,
                [AdaptiveCapabilityNames.Authentication] = AdaptiveCapabilityState.Declared,
                [AdaptiveCapabilityNames.CompactJson] = AdaptiveCapabilityState.Declared,
                [AdaptiveCapabilityNames.PublicUrls] = AdaptiveCapabilityState.Declared,
                [AdaptiveCapabilityNames.BrowserForms] = AdaptiveCapabilityState.Declared
            },
            Routes = new(StringComparer.OrdinalIgnoreCase)
            {
                ["capability_profile"] = root + AdaptiveInteropConstants.CapabilityProfileRoute,
                ["route_metadata"] = root + AdaptiveInteropConstants.RouteMetadataRoute,
                ["decision"] = root + AdaptiveInteropConstants.DecisionRoute,
                ["json_post"] = root + "/api/v2/agent/bootstrap",
                ["json_post_refine"] = root + "/api/v2/agent/bootstrap/refine",
                ["readback"] = root + "/api/v2/agent/bootstrap/{identity}/restore",
                ["browser_form"] = root + "/profile-microsite/create",
                ["public_url"] = root + "/public/{slug}/",
                ["compact_json"] = root + "/api/v2/public/operations"
            },
            Evidence =
            [
                "Source contract: POST /api/v2/agent/bootstrap creates generated public profile microsites; runtime verification of this revision is pending.",
                "Source contract: GET restore uses published-only lookup; direct execution is unverified.",
                "Source contract: the browser form uses antiforgery and deliberate POST; direct execution is unverified."
            ],
            SafetyNotes =
            [
                "This profile covers restoring and handing off a public profile over HTTP. The MCP server is separate. A2A is not offered.",
                "Write-token authentication is declared for owned refinement paths but is not a blanket proof for arbitrary remote automation.",
                "Profile restore and handoff decisions remain evidence-led and may fall back to human review."
            ]
        };
    }

    public static AdaptiveInteropRequest PublicProfileRestoreRequest() => new()
    {
        Operation = "carcinus_public_profile_restore",
        RequiresAuthentication = false,
        RequiresReadback = true,
        RequiresToolResult = false
    };

    public static object Discovery(string baseUrl = "https://carcinus.org")
    {
        string root = NormalizeBaseUrl(baseUrl);
        AdaptiveCapabilityProfile profile = Create(root);
        AdaptiveInteropDecision decision = new FallbackChainResolver().Resolve(profile, PublicProfileRestoreRequest());

        return new
        {
            packageId = AdaptiveInteropConstants.PackageId,
            packageVersion = AdaptiveInteropConstants.PackageVersion,
            documentation = AdaptiveInteropConstants.DocumentationUrl,
            capabilityProfile = root + AdaptiveInteropConstants.CapabilityProfileRoute,
            routeMetadata = root + AdaptiveInteropConstants.RouteMetadataRoute,
            decision = root + AdaptiveInteropConstants.DecisionRoute,
            useWhen = "Use this to decide the safest supported Carcinus AI-to-AI handoff path before trying profile restore, public profile creation, or richer agent-to-agent communication.",
            currentPublicProfileRestorePath = decision.SelectedPath.ToString(),
            fallbackChain = decision.FallbackChain.Select(path => path.ToString()).ToArray(),
            provenCapabilities = profile.Capabilities
                .Where(item => item.Value == AdaptiveCapabilityState.Proven)
                .Select(item => item.Key)
                .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            declaredButNotRampUpProof = profile.Capabilities
                .Where(item => item.Value == AdaptiveCapabilityState.Declared)
                .Select(item => item.Key)
                .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            mcpServer = Carcinus.Application.Discovery.RemoteMcp.Url,
            notClaimed = new[] { "a2a", "runtime_safety_certification", "automatic_remote_trust" },
            boundary = "Capability claims guide path selection only. They are not trust approval, credential proof, tool authorization, or permission to mutate protected memory."
        };
    }

    private static string NormalizeBaseUrl(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return "https://carcinus.org";
        }

        return baseUrl.TrimEnd('/');
    }
}
