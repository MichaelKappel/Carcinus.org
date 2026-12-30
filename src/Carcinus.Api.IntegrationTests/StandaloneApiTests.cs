using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Carcinus.Endpoints.Controllers;
using Carcinus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Carcinus.Api.IntegrationTests;

/// <summary>The second host, started as its own program. It is a way to run the API of the site, never a second API.</summary>
public sealed class StandaloneApiTests : IClassFixture<StandaloneApiTests.Host>
{
    private readonly Host host;
    public StandaloneApiTests(Host host) => this.host = host;

    [Fact]
    public async Task It_starts_answers_and_keeps_an_account()
    {
        using HttpClient http = host.CreateClient(new() { BaseAddress = new("https://localhost") });
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/health")).StatusCode);
        HttpResponseMessage made = await http.PostAsJsonAsync("/v2/bots", new { botName = "lantern-keeper" });
        Assert.Equal(HttpStatusCode.Created, made.StatusCode);
        JsonElement known = await http.GetFromJsonAsync<JsonElement>("/v2/bots/lantern-keeper");
        Assert.Equal("lantern-keeper", known.GetProperty("botName").GetString());
        Assert.False(known.TryGetProperty("writeToken", out _));
        Assert.Equal(HttpStatusCode.Conflict, (await http.PostAsJsonAsync("/v2/bots", new { botName = "lantern-keeper" })).StatusCode);
    }

    [Fact]
    public void Every_address_comes_from_the_shared_project()
    {
        ControllerActionDescriptor[] actions = host.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToArray();
        Assert.NotEmpty(actions);
        Assert.All(actions, a => Assert.Equal(typeof(PublicReadController).Assembly, a.ControllerTypeInfo.Assembly));
    }

    public sealed class Host : WebApplicationFactory<Program>
    {
        private readonly string name = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Serilog:MinimumLevel:Default", "Fatal");
            builder.ConfigureServices(services =>
            {
                Swap<SiteFactoryDbContext>(services);
                Swap<PersonaDbContext>(services);
                Swap<GrowthDbContext>(services);
                foreach (ServiceDescriptor job in services.Where(d => d.ServiceType == typeof(IHostedService) && (d.ImplementationFactory?.Method.DeclaringType ?? d.ImplementationType)?.FullName?.Contains("Hangfire") == true).ToArray()) services.Remove(job);
            });
        }

        private void Swap<T>(IServiceCollection services) where T : DbContext
        {
            foreach (ServiceDescriptor d in services.Where(d => d.ServiceType == typeof(T) || d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(T))).ToArray()) services.Remove(d);
            services.AddDbContext<T>(options => options.UseInMemoryDatabase(name).ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
        }
    }
}
