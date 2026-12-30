using Carcinus.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class DatabaseSetupTests
{
    // The host can start the site before its database. The pages that need none must answer meanwhile.
    [Fact]
    public async Task ADatabaseThatIsNotThereYetIsReportedOnceAndTriedAgain()
    {
        WrittenDown log = new WrittenDown();
        // Nothing is registered, so each step fails as it would without a server.
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        using CancellationTokenSource stopping = new CancellationTokenSource();
        DatabaseSetup.Prepare(services, log, stopping.Token, TimeSpan.FromMilliseconds(20));
        Assert.Equal(["SiteFactory migrations", "Growth tables", "Persona tables"], log.Lines.Take(3).Select(l => l.Text.Split(" at ")[1].Split(" (")[0]));
        for (int i = 0; i < 200 && log.Lines.Length < 9; i++) await Task.Delay(20);
        Assert.True(log.Lines.Length >= 9, log.Text);
        Assert.Equal(3, log.Lines.Count(l => l.Level >= LogLevel.Warning));

        await stopping.CancelAsync();
        await Task.Delay(100);
        int tries = log.Lines.Length;
        await Task.Delay(100);
        Assert.Equal(tries, log.Lines.Length);
    }
}
