using System.Data.Common;
using System.Text.Json;
using Carcinus.Application.DTOs;
using Carcinus.Application.Network;
using Carcinus.Domain;
using Carcinus.Endpoints;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure.Security;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Carcinus.UnitTests.Infrastructure;

/// <summary>What a caller hears when something goes wrong, and what is written down for the people who run the site.</summary>
public sealed class StructuredErrorResponseMiddlewareTests
{
    private const string Private = "PRIVATE_TEXT_OF_A_CALLER";
    private readonly WrittenDown<StructuredErrorResponseMiddleware> log = new();

    public static TheoryData<RefusedException, int, string> Refusals => new()
    {
        { new NotFoundException(ErrorCodes.BotNotFound), 404, "Bot Not Found" },
        { new UnauthorizedException(ErrorCodes.InvalidWriteToken), 401, "Invalid Write Token" },
        { new ConflictException(ErrorCodes.BotAlreadyExists), 409, "Bot Already Exists" },
        { new InvalidInputException("The title is too long."), 400, "Invalid Input" }
    };

    [Theory, MemberData(nameof(Refusals), DisableDiscoveryEnumeration = true)]
    public async Task A_refusal_is_an_answer(RefusedException refusal, int status, string title)
    {
        (HttpResponse sent, JsonElement body) = await Answer("/api/v2/sites", () => throw refusal);
        Assert.Equal(status, sent.StatusCode);
        Assert.Equal("application/problem+json", sent.ContentType);
        Assert.Equal(title, body.GetProperty("title").GetString());
        Assert.Equal(status, body.GetProperty("statusCode").GetInt32());
        Assert.Equal(refusal.Message, body.GetProperty("errorCode").GetString());
        Assert.Equal(LogLevel.Warning, Assert.Single(log.Lines).Level);
    }

    // A new kind of refusal must not turn into a fault, only because nobody taught the website about it.
    [Fact]
    public void Every_kind_of_refusal_has_a_status_below_500()
    {
        Type[] kinds = new[] { typeof(RefusedException), typeof(NetworkRefusal), typeof(AppRefusal) }.SelectMany(t => t.Assembly.GetTypes()).Distinct().Where(t => t.IsSubclassOf(typeof(RefusedException))).ToArray();
        Assert.True(kinds.Length >= 6);
        foreach (Type kind in kinds)
        {
            Exception refusal = (Exception)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(kind);
            Assert.True(StructuredErrorResponseMiddleware.StatusOf(refusal) < 500, kind.Name);
        }
    }

    // What is missing in a dictionary of this program is not the caller's mistake. Its text could hold anything.
    [Theory]
    [InlineData("/api/v2/sites")]
    [InlineData("/api/v2/meetings")]
    [InlineData("/memory/submit")]
    public async Task Whatever_else_is_thrown_is_a_fault_and_its_text_stays_inside(string path)
    {
        Action[] faults = [() => _ = new Dictionary<string, int>()[Private], () => _ = Array.Empty<int>().Single(), () => throw new Exception(Private), () => throw new InvalidOperationException(Private), () => throw new ArgumentException(Private), () => throw new UnauthorizedAccessException(Private), () => _ = File.ReadAllText("/" + Private)];
        foreach (Action fault in faults)
        {
            (HttpResponse sent, JsonElement body) = await Answer(path, fault);
            Assert.Equal(500, sent.StatusCode);
            Assert.DoesNotContain(Private, body.GetRawText());
            Assert.DoesNotContain("sequence", body.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
        Assert.All(log.Lines, l => { Assert.Equal(LogLevel.Error, l.Level); Assert.DoesNotContain(Private, l.Text); Assert.Contains(nameof(StructuredErrorResponseMiddlewareTests), l.Text); });
        Assert.Equal(faults.Length, log.Lines.Length);
    }

    [Theory]
    [InlineData("/api/v2/sites", "unavailable")]
    [InlineData("/api/v2/meetings", "persistence_unconfirmed")]
    public async Task A_database_that_does_not_answer_is_worth_another_try(string path, string code)
    {
        foreach (Exception down in new Exception[] { new DbUpdateException(Private, new Down(Private)), new Down(Private), new InvalidOperationException(Private, new Down(Private)), new TimeoutException(Private) })
        {
            (HttpResponse sent, JsonElement body) = await Answer(path, () => throw down);
            Assert.Equal(503, sent.StatusCode);
            Assert.Equal(code, body.GetProperty("errorCode").GetString());
            Assert.Contains("minute", body.GetProperty("recoveryInstructions").GetString());
            Assert.DoesNotContain(Private, body.GetRawText() + log.Text);
        }
        Assert.Contains("DbUpdateException < Down", log.Text);
    }

    [Fact]
    public async Task Fields_that_were_refused_are_named()
    {
        (HttpResponse sent, JsonElement body) = await Answer("/api/v2/sites", () => throw new ValidationException([new ValidationFailure("Title", "The title is missing."), new ValidationFailure("Title", "The title is missing."), new ValidationFailure("BotName", "Choose a name.")]));
        Assert.Equal(400, sent.StatusCode);
        Assert.Equal("The title is missing.", Assert.Single(body.GetProperty("validationErrors").GetProperty("Title").EnumerateArray()).GetString());
        Assert.True(body.GetProperty("validationErrors").TryGetProperty("BotName", out _));
    }

    [Fact]
    public async Task A_reference_in_the_answer_leads_to_the_line_in_the_log()
    {
        (_, JsonElement body) = await Answer("/api/v2/meetings", () => throw new Exception(Private));
        Assert.Contains(body.GetProperty("correlationId").GetString()!, log.Text);
    }

    [Fact]
    public async Task A_caller_that_went_away_is_no_fault()
    {
        DefaultHttpContext context = new DefaultHttpContext { RequestAborted = new CancellationToken(true) };
        await Assert.ThrowsAsync<OperationCanceledException>(() => new StructuredErrorResponseMiddleware(_ => throw new OperationCanceledException(), log).InvokeAsync(context));
        Assert.Empty(log.Lines);
    }

    [Fact]
    public void The_place_of_a_fault_names_code_and_never_data()
    {
        Action fails = () => { try { throw new Down(Private); } catch (Down e) { throw new InvalidOperationException(Private, e); } };
        Exception fault = Record.Exception(fails)!;
        Assert.Equal("InvalidOperationException < Down", Faults.Kind(fault));
        Assert.Contains(nameof(The_place_of_a_fault_names_code_and_never_data), Faults.Place(fault));
        Assert.DoesNotContain(Private, Faults.Place(fault));
        Assert.DoesNotContain("/", Faults.Place(fault));
        Assert.Equal("unknown", Faults.Place(new Exception(Private)));
    }

    private async Task<(HttpResponse Sent, JsonElement Body)> Answer(string path, Action fails)
    {
        DefaultHttpContext context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        await new StructuredErrorResponseMiddleware(_ => { fails(); return Task.CompletedTask; }, log).InvokeAsync(context);
        context.Response.Body.Position = 0;
        return (context.Response, JsonDocument.Parse(context.Response.Body).RootElement);
    }

    private sealed class Down(string message) : DbException(message);
}
