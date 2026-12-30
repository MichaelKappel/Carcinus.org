using System.Text.RegularExpressions;
using Carcinus.Domain.Interfaces;
using Carcinus.Web;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Razor.Compilation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.WholeSite;

// How the parts of the program fit together, asked of the running program itself.
public sealed partial class WholeSiteTests
{
    // Two actions behind one address answer with an error, and only when somebody asks.
    [Fact]
    public void NoAddressIsServedTwice()
    {
        // Where only the kind of the last part differs, both can be told apart.
        static string Shape(string path) => Regex.Replace(path.Trim('/').ToLowerInvariant(), @"\{[^:}?=]+", "{");
        (string Address, string? DisplayName)[] addresses = site.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>().Where(e => e.Metadata.GetMetadata<IHttpMethodMetadata>() != null)
            .SelectMany(e => e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Select(m => (Address: $"{m} /{Shape(e.RoutePattern.RawText!)}", e.DisplayName))).ToArray();
        Assert.True(addresses.Length > 300, addresses.Length + " addresses were found");
        Assert.Equal([], addresses.GroupBy(a => a.Address).Where(g => g.Select(a => a.DisplayName).Distinct().Count() > 1 || g.Count() > 1).Select(g => $"{g.Key}: {string.Join(" and ", g.Select(a => a.DisplayName))}"));
    }

    // A view that no address shows is still compiled, translated and kept up to date by whoever finds it.
    [Fact]
    public void EveryViewIsShown()
    {
        ViewsFeature views = new ViewsFeature();
        site.Services.GetRequiredService<ApplicationPartManager>().PopulateFeature(views);
        string code = string.Concat(ThisSite.Code("Carcinus.Web").Select(f => f.Text));
        HashSet<string> shown = SitePages.Pages.Select(p => $"/Views/Home/{p.View}.cshtml")
            // By its name in the code, or by the name of an action that says nothing else.
            .Concat(Regex.Matches(code, "\"~(/Views/[^\"]+)\"").Select(m => m.Groups[1].Value))
            .Concat(site.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>().SelectMany(a => new[] { a.ActionName, "Index" }.Select(name => $"/Views/{a.ControllerName}/{name}.cshtml")))
            .Append("/Views/Shared/Error.cshtml").ToHashSet();
        string[] all = [.. views.ViewDescriptors.Select(v => v.RelativePath).Where(v => !Path.GetFileName(v).StartsWith('_')).Order(StringComparer.Ordinal)];
        Assert.True(all.Length > 70, all.Length + " views were found");
        Assert.Equal([], all.Where(v => !shown.Contains(v)));
        Assert.Equal([], SitePages.Pages.Select(p => $"/Views/Home/{p.View}.cshtml").Except(all));
    }

    // Something that lives as long as the program must not keep something of one request, such as a connection to the database.
    [Fact]
    public void ServicesAreCheckedWhenTheProgramStarts()
    {
        Assert.Throws<InvalidOperationException>(() => site.Services.GetRequiredService<IBotRepository>());
        using IServiceScope scope = site.Services.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IBotRepository>());
    }
}
