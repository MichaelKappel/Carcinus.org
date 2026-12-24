using Carcinus.Infrastructure.Publishing;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class PublishOptionsTests
{
    [Fact] public void DefaultOutputRoot_IsSet() { var o = new PublishOptions(); o.OutputRoot.Should().NotBeNullOrEmpty(); }
}