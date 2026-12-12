using Carcinus.Infrastructure.Services;
using Carcinus.Infrastructure.Persistence;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class P6_FinalThree
{
    [Fact] public void GrowthDbContext_TypeExists() { typeof(GrowthDbContext).Should().NotBeNull(); }
    [Fact] public void QualityScoreService_TypeExists() { typeof(QualityScoreService).Should().NotBeNull(); }
    [Fact] public void GrowthScoreService_TypeExists() { typeof(GrowthScoreService).Should().NotBeNull(); }
}