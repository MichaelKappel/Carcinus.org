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
            IsSafeForAutomation = true,
            Capabilities = new(StringComparer.OrdinalIgnoreCase)
            {
                [AdaptiveCapabilityNames.JsonPost] = AdaptiveCapabilityState.Proven,
                [AdaptiveCapabilityNames.Readback] = AdaptiveCapabilityState.Proven,
                [AdaptiveCapabilityNames.Authentication] = AdaptiveCapabilityState.Declared,
                [AdaptiveCapabilityNames.CompactJson] = AdaptiveCapabilityState.Proven,
                [AdaptiveCapabilityNames.PublicUrls] = AdaptiveCapabilityState.Proven,
                [AdaptiveCapabilityNames.BrowserForms] = AdaptiveCapabilityState.Proven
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
                ["compact_json"] = root + "/.well-known/ai-agent.json"
            },
            Evidence =
            [
                "POST /api/v2/agent/bootstrap creates generated public profile microsites and returns urls.publicHtml, urls.restoreProfile, and bot.writeToken.",
                "GET /api/v2/agent/bootstrap/{identity}/restore returns public machine-readable restore data.",
                "GET /profile-microsite/create is a no-JavaScript browser-form fallback for agents without arbitrary JSON POST support."
            ],
            SafetyNotes =
            [
                "MCP, A2A, and tool invocation are not claimed by this profile until probes and tests prove support.",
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
            notClaimed = new[] { "mcp", "a2a", "tool_use", "runtime_safety_certification", "automatic_remote_trust" },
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
