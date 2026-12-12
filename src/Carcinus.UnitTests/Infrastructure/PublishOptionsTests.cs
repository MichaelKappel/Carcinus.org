using Carcinus.Infrastructure.Publishing;
using FluentAssertions;

namespace Carcinus.UnitTests.Infrastructure;

public sealed class PublishOptionsTests
{
    [Fact] public void DefaultOutputRoot_IsSet() { var o = new PublishOptions(); o.OutputRoot.Should().NotBeNullOrEmpty(); }
    [Fact] public void OutputRoot_SetAndGet() { var o = new PublishOptions { OutputRoot = "/custom/path" }; o.OutputRoot.Should().Be("/custom/path"); }
}