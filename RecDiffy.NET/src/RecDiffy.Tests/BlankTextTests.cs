namespace RecDiffy.Tests;

public class BlankTextTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData("\u00a0")]
    public void Null_empty_and_white_space_are_blank(string? value)
    {
        Assert.True(value.IsBlank());
        Assert.False(value.HasText());
    }

    [Theory]
    [InlineData("a")]
    [InlineData(" a ")]
    [InlineData("0")]
    public void Any_other_character_is_text(string value)
    {
        Assert.False(value.IsBlank());
        Assert.True(value.HasText());
    }
}
