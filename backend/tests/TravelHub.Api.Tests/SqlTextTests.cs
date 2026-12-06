using TravelHub.Api.Data;

namespace TravelHub.Api.Tests;

public class SqlTextTests
{
    [Theory]
    [InlineData("sapa", "%sapa%")]
    [InlineData("sa pa", "%sapa%")]
    [InlineData(" ha  long ", "%halong%")]
    [InlineData("50%_off", @"%50\%\_off%")]
    public void Contains_ignoring_spaces_drops_every_space_and_still_escapes_wildcards(string text, string pattern) =>
        Assert.Equal(pattern, SqlText.ContainsIgnoringSpaces(text));
}
