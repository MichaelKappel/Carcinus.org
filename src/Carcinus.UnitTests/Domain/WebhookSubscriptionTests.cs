using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class WebhookSubscriptionTests
{
    [Theory]
    [InlineData("SiteCreated", new[] { "SiteCreated" })]
    [InlineData(" SiteCreated , SitePublished,, ", new[] { "SiteCreated", "SitePublished" })]
    [InlineData("", new string[0])]
    [InlineData("  ,  ", new string[0])]
    public void Stored_events_are_read_as_a_clean_list(string stored, string[] expected) =>
        new WebhookSubscription { EventTypes = stored }.GetEventArray().Should().Equal(expected);
}
