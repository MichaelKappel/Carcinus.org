using System.Text.Json;
using Carcinus.Web.Filters;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace Carcinus.UnitTests.Application;

public sealed class AgentProblemDetailsResultFilterTests
{
    [Fact]
    public async Task BadRequestObject_ForApiRequest_BecomesAgentProblemJson()
    {
        ResultExecutingContext context = await ExecuteAsync(new BadRequestObjectResult(new
        {
            error = "Title and content are required.",
            required = new[] { "title", "content" }
        }));

        ObjectResult result = context.Result.Should().BeOfType<ObjectResult>().Subject;
        result.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        result.ContentTypes.Should().Contain("application/problem+json");

        IDictionary<string, object?> problem = GetProblem(result);
        problem["type"].Should().Be("https://carcinus.org/problems/validation-failed");
        problem["status"].Should().Be(StatusCodes.Status400BadRequest);
        problem["detail"].Should().Be("Title and content are required.");
        problem["path"].Should().Be("/api/ai/memory/propose");
        problem["correlationId"].Should().Be("test-correlation");
        problem["discovery"].Should().NotBeNull();

        IReadOnlyDictionary<string, JsonElement> errors = problem["errors"].Should().BeAssignableTo<IReadOnlyDictionary<string, JsonElement>>().Subject;
        errors["required"][0].GetString().Should().Be("title");
    }

    [Fact]
    public async Task NotFoundObject_ForRewrittenApiRequest_UsesOriginalPath()
    {
        ResultExecutingContext context = await ExecuteAsync(
            new NotFoundObjectResult(new { error = "private_memory_not_available" }),
            path: "/ai/memory/private",
            originalPath: "/api/ai/memory/private");

        IDictionary<string, object?> problem = GetProblem(context.Result.Should().BeOfType<ObjectResult>().Subject);
        problem["type"].Should().Be("https://carcinus.org/problems/not-found");
        problem["status"].Should().Be(StatusCodes.Status404NotFound);
        problem["detail"].Should().Be("private_memory_not_available");
        problem["path"].Should().Be("/api/ai/memory/private");
    }

    [Fact]
    public async Task RateLimitedObject_IncludesProblemType()
    {
        ResultExecutingContext context = await ExecuteAsync(new ObjectResult(new { error = "Rate limited. One token per hour." })
        {
            StatusCode = StatusCodes.Status429TooManyRequests
        });

        IDictionary<string, object?> problem = GetProblem(context.Result.Should().BeOfType<ObjectResult>().Subject);
        problem["type"].Should().Be("https://carcinus.org/problems/rate-limit-exceeded");
        problem["nextStep"].Should().BeOfType<string>().Which.Should().Contain("Back off");
    }

    [Fact]
    public async Task ServerError_DoesNotEchoOriginalPayload()
    {
        ResultExecutingContext context = await ExecuteAsync(new ObjectResult(new
        {
            error = "InternalException",
            detail = "Sensitive stack detail"
        })
        {
            StatusCode = StatusCodes.Status500InternalServerError
        });

        IDictionary<string, object?> problem = GetProblem(context.Result.Should().BeOfType<ObjectResult>().Subject);
        problem["type"].Should().Be("https://carcinus.org/problems/server-error");
        problem["detail"].Should().Be("The server could not complete the request.");
        problem.Should().NotContainKey("errors");
    }

    [Fact]
    public async Task HumanHtmlRequest_IsNotNormalized()
    {
        BadRequestObjectResult original = new BadRequestObjectResult(new { error = "Nope" });

        ResultExecutingContext context = await ExecuteAsync(original, path: "/contact", accept: "text/html");

        context.Result.Should().BeSameAs(original);
    }

    [Fact]
    public async Task UaixRoute_IsNotNormalized()
    {
        ObjectResult original = new ObjectResult(new { kind = "uai.error.v1", error = "invalid_envelope" })
        {
            StatusCode = StatusCodes.Status400BadRequest
        };

        ResultExecutingContext context = await ExecuteAsync(original, path: "/api/v2/uai/exchange");

        context.Result.Should().BeSameAs(original);
    }

    [Fact]
    public async Task ExistingProblemDetails_IsNotNormalized()
    {
        ObjectResult original = new ObjectResult(new ProblemDetails
        {
            Type = "https://example.test/problem",
            Status = StatusCodes.Status400BadRequest,
            Title = "Existing Problem"
        })
        {
            StatusCode = StatusCodes.Status400BadRequest
        };

        ResultExecutingContext context = await ExecuteAsync(original);

        context.Result.Should().BeSameAs(original);
    }

    private static async Task<ResultExecutingContext> ExecuteAsync(
        IActionResult result,
        string path = "/api/ai/memory/propose",
        string? originalPath = null,
        string? accept = null)
    {
        DefaultHttpContext http = new DefaultHttpContext();
        http.TraceIdentifier = "test-correlation";
        http.Request.Path = path;
        if (originalPath is not null)
            http.Items["OriginalRequestPath"] = originalPath;
        if (accept is not null)
            http.Request.Headers.Accept = accept;

        ActionContext actionContext = new ActionContext(http, new RouteData(), new ActionDescriptor());
        List<IFilterMetadata> filters = new List<IFilterMetadata>();
        ResultExecutingContext executing = new ResultExecutingContext(actionContext, filters, result, controller: new object());
        AgentProblemDetailsResultFilter filter = new AgentProblemDetailsResultFilter();

        await filter.OnResultExecutionAsync(executing, () =>
            Task.FromResult(new ResultExecutedContext(actionContext, filters, executing.Result, controller: new object())));

        return executing;
    }

    private static IDictionary<string, object?> GetProblem(ObjectResult result)
    {
        return result.Value.Should().BeAssignableTo<IDictionary<string, object?>>().Subject;
    }
}
