using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class QuarantineServiceTests : IAsyncLifetime
{
    private GrowthDbContext _db = null!;
    private QuarantineService _sut = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<GrowthDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new GrowthDbContext(options);
        _sut = new QuarantineService(_db);
        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task IsQuarantined_Nonexistent_ReturnsFalse()
    {
        var result = await _sut.IsQuarantinedAsync(Guid.NewGuid());
        result.Should().BeFalse();
    }

    [Fact]
    public async Task Quarantine_NewBot_CreatesAssignment()
    {
        var botId = Guid.NewGuid();
        await _sut.QuarantineAsync(botId, "Test reason");

        var quarantined = await _sut.IsQuarantinedAsync(botId);
        quarantined.Should().BeTrue();
    }

    [Fact]
    public async Task Quarantine_ExistingAssignment_UpdatesIt()
    {
        var botId = Guid.NewGuid();
        await _sut.QuarantineAsync(botId, "First reason");
        await _sut.QuarantineAsync(botId, "Updated reason");

        var assignment = await _db.BotArchetypeAssignments
            .FirstOrDefaultAsync(a => a.BotId == botId);
        assignment.Should().NotBeNull();
        assignment!.QuarantineReason.Should().Be("Updated reason");
    }

    [Fact]
    public async Task Release_QuarantinedBot_ClearsQuarantine()
    {
        var botId = Guid.NewGuid();
        await _sut.QuarantineAsync(botId, "reason");
        await _sut.ReleaseAsync(botId);

        var quarantined = await _sut.IsQuarantinedAsync(botId);
        quarantined.Should().BeFalse();
    }

    [Fact]
    public async Task Release_Nonexistent_DoesNotThrow()
    {
        var act = () => _sut.ReleaseAsync(Guid.NewGuid());
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Quarantine_SetsTimestamp()
    {
        var botId = Guid.NewGuid();
        var before = DateTime.UtcNow;
        await _sut.QuarantineAsync(botId, "reason");

        var assignment = await _db.BotArchetypeAssignments
            .FirstOrDefaultAsync(a => a.BotId == botId);
        assignment.Should().NotBeNull();
        assignment!.QuarantinedUtc.Should().BeAfter(before);
    }

    [Fact]
    public async Task Release_ClearsTimestamp()
    {
        var botId = Guid.NewGuid();
        await _sut.QuarantineAsync(botId, "reason");
        await _sut.ReleaseAsync(botId);

        var assignment = await _db.BotArchetypeAssignments
            .FirstOrDefaultAsync(a => a.BotId == botId);
        assignment.Should().NotBeNull();
        assignment!.QuarantinedUtc.Should().BeNull();
    }

    [Fact]
    public async Task Release_ClearsReason()
    {
        var botId = Guid.NewGuid();
        await _sut.QuarantineAsync(botId, "spam");
        await _sut.ReleaseAsync(botId);

        var assignment = await _db.BotArchetypeAssignments
            .FirstOrDefaultAsync(a => a.BotId == botId);
        assignment.Should().NotBeNull();
        assignment!.QuarantineReason.Should().BeNull();
    }

    [Fact]
    public async Task Quarantine_CreatesWithArchetypeId()
    {
        var botId = Guid.NewGuid();
        await _sut.QuarantineAsync(botId, "reason");

        var assignment = await _db.BotArchetypeAssignments
            .FirstOrDefaultAsync(a => a.BotId == botId);
        assignment.Should().NotBeNull();
        assignment!.ArchetypeId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Quarantine_SetsAssignedTimestamp()
    {
        var botId = Guid.NewGuid();
        await _sut.QuarantineAsync(botId, "reason");

        var assignment = await _db.BotArchetypeAssignments
            .FirstOrDefaultAsync(a => a.BotId == botId);
        assignment.Should().NotBeNull();
        assignment!.AssignedUtc.Should().BeAfter(DateTime.MinValue);
    }

    [Fact]
    public async Task MultipleQuarantines_SameBotId_NoDuplicate()
    {
        var botId = Guid.NewGuid();
        await _sut.QuarantineAsync(botId, "r1");
        await _sut.QuarantineAsync(botId, "r2");
        await _sut.QuarantineAsync(botId, "r3");

        var count = await _db.BotArchetypeAssignments
            .CountAsync(a => a.BotId == botId);
        count.Should().Be(1);
    }
}
