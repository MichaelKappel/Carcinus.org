using Carcinus.Endpoints;
using Carcinus.Endpoints.Controllers;
using Carcinus.Endpoints.Filters;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure.Collaboration;
using Microsoft.AspNetCore.Mvc;
namespace Carcinus.UnitTests.Controllers;
public sealed class CollaborationRouteSafetyTests
{
    [Fact]
    public void WebhooksOnlyExposeInventoryAndRevocation()
    {
        Assert.DoesNotContain(typeof(WebhooksController).GetMethods(), m => m.IsDefined(typeof(HttpPostAttribute), false));
        Assert.Contains(typeof(WebhooksController).GetMethods(), m => m.IsDefined(typeof(HttpDeleteAttribute), false));
    }
    [Fact]
    public void MutationsHaveNoSafeVerbAttributes()
    {
        foreach (System.Reflection.MethodInfo m in new[] { typeof(MeetingsController), typeof(DirectedCollaborationController) }.SelectMany(t => t.GetMethods()).Where(m => m.IsDefined(typeof(HttpPostAttribute), false)))
        { Assert.False(m.IsDefined(typeof(HttpGetAttribute), false)); Assert.False(m.IsDefined(typeof(HttpHeadAttribute), false)); }
    }
}
