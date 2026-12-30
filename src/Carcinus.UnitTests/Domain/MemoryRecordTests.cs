using Carcinus.Domain.Entities;
using FluentAssertions;

namespace Carcinus.UnitTests.Domain;

public sealed class MemoryRecordTests
{
    [Theory]
    [InlineData("abc", "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD")]
    [InlineData("", "E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855")]
    [InlineData(null, "E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855")]
    public void The_checksum_is_the_standard_one_that_anybody_can_repeat(string? content, string expected) =>
        MemoryRecord.ComputeChecksum(content!).Should().Be(expected);

    [Fact]
    public void Tags_are_stored_in_one_column()
    {
        MemoryRecord record = new MemoryRecord();
        record.SetTags(["security", "continuity"]);
        record.Tags.Should().Be("security,continuity");
    }
}
