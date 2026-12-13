using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Security;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class BotRecoverySqlTests
{
    public sealed class DisposableCredentialDatabaseFactAttribute : FactAttribute
    {
        public DisposableCredentialDatabaseFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CARCINUS_CREDENTIAL_TEST_SQLSERVER")))
                Skip = "Supply an authorized fresh CarcinusCredentialTest_* database.";
        }
    }

    [DisposableCredentialDatabaseFact]
    public async Task ConcurrentRedemptionsOnlyOneWinsAndOldCredentialNoLongerValid()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("CARCINUS_CREDENTIAL_TEST_SQLSERVER"));
        Assert.StartsWith("CarcinusCredentialTest_", connection.InitialCatalog);
        var options = new DbContextOptionsBuilder<SiteFactoryDbContext>().UseSqlServer(connection.ConnectionString).Options;
        await using var setup = new SiteFactoryDbContext(options);
        // Only initialize a completely empty, dedicated test database; never delete a database.
        Assert.Equal(0, await setup.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.tables WHERE is_ms_shipped=0").SingleAsync());
        await setup.Database.EnsureCreatedAsync();
        var tokens = new TokenService();
        var (hash, salt) = tokens.HashToken("synthetic-original-token");
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "synthetic-race", ContactEmail = "owner@example.test", WriteTokenHash = hash, WriteTokenSalt = salt, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow };
        await new EfBotRepository(setup).AddAsync(bot);
        await using var one = new SiteFactoryDbContext(options);
        await using var two = new SiteFactoryDbContext(options);
        var repo1 = new EfBotRepository(one);
        var repo2 = new EfBotRepository(two);
        var expected1 = (await repo1.GetByBotNameAsync(bot.BotName))!;
        var expected2 = (await repo2.GetByBotNameAsync(bot.BotName))!;
        var first = tokens.HashToken("synthetic-first-token");
        var second = tokens.HashToken("synthetic-second-token");
        var result = await Task.WhenAll(repo1.TryRotateTokenAsync(expected1, first.Hash, first.Salt, DateTime.UtcNow), repo2.TryRotateTokenAsync(expected2, second.Hash, second.Salt, DateTime.UtcNow));
        Assert.Single(result.Where(won => won));
        var stored = await setup.Bots.AsNoTracking().SingleAsync(b => b.BotId == bot.BotId);
        Assert.False(tokens.ValidateToken("synthetic-original-token", stored.WriteTokenHash, stored.WriteTokenSalt));
        Assert.True(tokens.ValidateToken(result[0] ? "synthetic-first-token" : "synthetic-second-token", stored.WriteTokenHash, stored.WriteTokenSalt));
        Assert.False(await repo1.TryRotateTokenAsync(expected1, first.Hash, first.Salt, DateTime.UtcNow));
    }
}
