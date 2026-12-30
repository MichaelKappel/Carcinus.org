using Carcinus.Endpoints.Controllers;
using Carcinus.Endpoints.Filters;
using Carcinus.Endpoints.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Carcinus.Endpoints;

public static class DependencyInjection
{
    /// <summary>The addresses of the API. Every host serves these same ones, so a rule is written once.</summary>
    public static IMvcBuilder AddEndpoints(this IMvcBuilder mvc)
    {
        mvc.Services.TryAddScoped<SanitizeInputFilter>();
        return mvc.AddApplicationPart(typeof(PublicReadController).Assembly);
    }

    /// <summary>What every request passes before it reaches an address, in this order: an id, safe headers, readable errors, the format asked for, limits, the audit trail.</summary>
    public static IApplicationBuilder UseEndpointRules(this IApplicationBuilder app) => app
        .UseMiddleware<CorrelationIdMiddleware>()
        .UseMiddleware<ContentSecurityPolicyMiddleware>()
        .UseMiddleware<StructuredErrorResponseMiddleware>()
        .UseMiddleware<AgentContentNegotiationMiddleware>()
        .UseMiddleware<RateLimitingMiddleware>()
        .UseMiddleware<AuditMiddleware>();
}
