using RecDiffy.Infrastructure.Helpers;

namespace RecDiffy.Tests;

public class TextHelpersTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    public void Null_empty_and_white_space_are_blank(string? value) =>
        Assert.True(value.IsBlank());

    [Theory]
    [InlineData("a")]
    [InlineData(" a ")]
    [InlineData("0")]
    public void Any_other_character_is_not_blank(string value) =>
        Assert.False(value.IsBlank());
}
