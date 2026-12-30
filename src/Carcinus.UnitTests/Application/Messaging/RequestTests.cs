using Carcinus.Application;
using Carcinus.Application.Behaviors;
using Carcinus.Application.Messaging;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.UnitTests.Infrastructure;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Carcinus.UnitTests.Application.Messaging;

/// <summary>What happens around every command and query, with the registrations of the program itself.</summary>
public sealed class RequestTests
{
    public sealed record Rename(string Name) : ICommand<string>;
    public sealed record Remove : ICommand<bool>;
    public sealed record Look(string Name = "x") : IQuery<string>;

    private sealed class RenameRules : AbstractValidator<Rename>
    {
        public RenameRules() => RuleFor(r => r.Name).NotEmpty();
    }

    private sealed class Handler(List<string> handled) : IRequestHandler<Rename, string>, IRequestHandler<Remove, bool>, IRequestHandler<Look, string>
    {
        public Task<string> Handle(Rename request, CancellationToken ct) { handled.Add("rename"); return Task.FromResult("now " + request.Name); }
        public Task<bool> Handle(Remove request, CancellationToken ct) { handled.Add("remove"); return Task.FromResult(true); }
        public Task<string> Handle(Look request, CancellationToken ct) { handled.Add("look"); return request.Name == "broken" ? throw new NotFoundException() : Task.FromResult("seen"); }
    }

    private readonly List<string> handled = [];
    private readonly IAuditLogger audit = Substitute.For<IAuditLogger>();
    private readonly WrittenDown log = new();

    private ServiceProvider Services() => new ServiceCollection().AddApplication().AddLogging(l => l.AddProvider(log)).AddSingleton(audit).AddSingleton(handled)
        .AddTransient<IRequestHandler<Rename, string>, Handler>().AddTransient<IRequestHandler<Remove, bool>, Handler>().AddTransient<IRequestHandler<Look, string>, Handler>()
        .AddTransient<IValidator<Rename>, RenameRules>().BuildServiceProvider();

    private async Task<T> Send<T>(IRequest<T> request)
    {
        await using ServiceProvider services = Services();
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    [Fact]
    public async Task A_command_reaches_its_handler_and_the_audit_trail()
    {
        Assert.Equal("now Ada", await Send(new Rename("Ada")));
        await audit.Received(1).LogAsync(Arg.Is<AuditEntry>(e => e.EntityType == "Rename" && e.ActorType == "Pipeline"), Arg.Any<CancellationToken>());
    }

    // In the library that this code replaced, a request without an answer went around every rule.
    [Fact]
    public async Task A_command_that_only_says_done_is_audited_too()
    {
        Assert.True(await Send(new Remove()));
        await audit.Received(1).LogAsync(Arg.Is<AuditEntry>(e => e.EntityType == "Remove"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_query_leaves_no_trace_in_the_audit_trail()
    {
        Assert.Equal("seen", await Send(new Look()));
        await audit.DidNotReceiveWithAnyArgs().LogAsync(default!, default);
    }

    [Fact]
    public async Task A_command_that_breaks_its_rules_reaches_nobody()
    {
        ValidationException refused = await Assert.ThrowsAsync<ValidationException>(() => Send(new Rename("")));
        Assert.Equal("Name", Assert.Single(refused.Errors).PropertyName);
        Assert.Empty(handled);
        await audit.DidNotReceiveWithAnyArgs().LogAsync(default!, default);
    }

    [Fact]
    public async Task A_fault_of_the_handler_comes_out_as_it_is() => await Assert.ThrowsAsync<NotFoundException>(() => Send(new Look("broken")));

    [Fact]
    public async Task A_change_that_is_saved_is_reported_as_saved_even_when_the_audit_trail_is_down()
    {
        audit.LogAsync(default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("a secret in the text"));
        Assert.Equal("now Ada", await Send(new Rename("Ada")));
        (LogLevel Level, string Text) entry = Assert.Single(log.Lines, l => l.Level == LogLevel.Error);
        Assert.Contains("Rename is missing in the audit trail (InvalidOperationException)", entry.Text);
        Assert.DoesNotContain("secret", entry.Text);
    }

    [Theory]
    [InlineData(2900, LogLevel.Information)]
    [InlineData(3100, LogLevel.Warning)]
    public async Task Only_an_unusually_slow_request_is_worth_a_warning(int milliseconds, LogLevel expected)
    {
        Clock clock = new Clock();
        WrittenDown<TimingBehavior<Look, string>> lines = new WrittenDown<TimingBehavior<Look, string>>();
        string answer = await new TimingBehavior<Look, string>(lines, clock)
            .Handle(new Look(), _ => { clock.Passed += TimeSpan.FromMilliseconds(milliseconds); return Task.FromResult("seen"); }, default);
        Assert.Equal("seen", answer);
        Assert.Equal((expected, $"Look took {milliseconds} ms"), Assert.Single(lines.Lines));
    }

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Passed;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Passed.Ticks;
    }
}
