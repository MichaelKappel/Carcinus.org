using System.Reflection;

namespace Carcinus.Web;

/// <summary>The version of the running Web assembly, not a deployment configuration value.</summary>
public static class SiteRelease
{
    public static string Version { get; } = typeof(SiteRelease).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? throw new InvalidOperationException("The Web assembly has no release version.");

    public static IApplicationBuilder UseSiteReleaseHeader(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["X-Carcinus-Version"] = SiteRelease.Version;
                return Task.CompletedTask;
            });
            await next();
        });
}
