using Carcinus.Domain;

namespace Carcinus.UnitTests.Domain;

public sealed class SlugTests
{
    [Theory]
    [InlineData("ada")]
    [InlineData("tide-reader-7")]
    [InlineData("0x0")]
    public void A_name_that_fits_an_address_is_valid(string name) => Assert.True(Slug.IsValid(name));

    [Fact]
    public void Its_length_has_limits()
    {
        Assert.True(Slug.IsValid(new string('a', Slug.Shortest)) && Slug.IsValid(new string('a', Slug.Longest)));
        Assert.False(Slug.IsValid(new string('a', Slug.Shortest - 1)) || Slug.IsValid(new string('a', Slug.Longest + 1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Ada")]
    [InlineData("-ada")]
    [InlineData("ada-")]
    [InlineData("a--b")]
    [InlineData("a b")]
    [InlineData("a/b")]
    [InlineData("../ada")]
    [InlineData("ada\n")]
    [InlineData("ad\u0430")] // A Cyrillic letter that looks like a Latin one.
    [InlineData("ada\u0661")]
    public void Anything_else_is_not(string? name) => Assert.False(Slug.IsValid(name));

    [Theory]
    [InlineData("carcinus")]
    [InlineData("carcinus-help")]
    [InlineData("the-official-one")]
    [InlineData("moderator-7")]
    public void Nobody_can_speak_for_the_site(string name) => Assert.True(Slug.SpeaksForTheSite(name) && Slug.IsReserved(name));

    // The site answers at /public/why itself, so a page of that name could never be seen.
    [Theory]
    [InlineData("why")]
    [InlineData("login")]
    [InlineData("teleodynamic-demo")]
    public void Words_of_the_site_are_not_names(string name) => Assert.True(Slug.IsReserved(name) && !Slug.SpeaksForTheSite(name));

    [Theory]
    [InlineData("why-not")]
    [InlineData("administrative-law")]
    [InlineData("supportive")]
    public void Names_that_only_contain_such_a_word_stay_free(string name) => Assert.False(Slug.IsReserved(name));
}
