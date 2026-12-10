namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>How the verifier compares the text read before the caret with the token (ticket 071).</summary>
public sealed class CaretTextComparisonTests
{
    [Theory]
    [InlineData("ghbdtn", "ghbdtn")]
    [InlineData("x ghbdtn", "ghbdtn")]
    [InlineData("руддщ", "руддщ")]
    [InlineData("abc", "")]
    public void TextThatEndsWithTheToken_EndsWithIt(string read, string expected) =>
        Assert.Equal(CaretTextMatch.EndsWithToken, CaretTextComparison.Compare(read, expected));

    [Theory]
    [InlineData("x ghbdt", "ghbdtn")]
    [InlineData("ghbd", "ghbdtn")]
    [InlineData("x g", "ghbdtn")]
    [InlineData("xa", "aa")]
    public void TheTokenWithoutItsLastKeys_LacksThem(string read, string expected) =>
        Assert.Equal(CaretTextMatch.LastKeysMissing, CaretTextComparison.Compare(read, expected));

    [Theory]
    [InlineData("ghbdtm", "ghbdtn")]
    [InlineData("ghbdtn ", "ghbdtn")]
    [InlineData("GHBDTN", "ghbdtn")]
    [InlineData("", "ghbdtn")]
    [InlineData("x", "ghbdtn")]
    [InlineData("tn", "ghbdtn")]
    public void AnythingElse_Differs(string read, string expected) =>
        Assert.Equal(CaretTextMatch.Differs, CaretTextComparison.Compare(read, expected));
}
