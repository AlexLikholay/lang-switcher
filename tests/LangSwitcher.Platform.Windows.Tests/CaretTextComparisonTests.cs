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

    /// <summary>The read asks for one character more than the token (ADR-0043): what is right before it, or nothing at the text's start.</summary>
    [Theory]
    [InlineData("ghbdtn", "EndsWithToken")]
    [InlineData(" ghbdtn", "EndsWithToken")]
    [InlineData("\u00A0ghbdtn", "EndsWithToken")]
    [InlineData("\rghbdtn", "EndsWithToken")]
    [InlineData("xghbdtn", "Differs")]
    [InlineData("-ghbdtn", "Differs")]
    [InlineData("\uFFFCghbdtn", "Differs")]
    [InlineData(" ghbdt", "LastKeysMissing")]
    [InlineData(" ghbdtm", "Differs")]
    public void ATokenThatMustStandAlone_HasWhiteSpaceOrTheStartBeforeIt(string read, string match) =>
        Assert.Equal(Enum.Parse<CaretTextMatch>(match), CaretTextComparison.Compare(read, "ghbdtn", CaretTextRule.StandsAlone));

    /// <summary>The first word of a line (ADR-0064): a line break or the text's start is right before it, no other white space.</summary>
    [Theory]
    [InlineData("ghbdtn", "EndsWithToken")]
    [InlineData("\nghbdtn", "EndsWithToken")]
    [InlineData("\r\nghbdtn", "EndsWithToken")]
    [InlineData("\rghbdtn", "EndsWithToken")]
    [InlineData("\vghbdtn", "EndsWithToken")]
    [InlineData("\fghbdtn", "EndsWithToken")]
    [InlineData("\u0085ghbdtn", "EndsWithToken")]
    [InlineData("\u2028ghbdtn", "EndsWithToken")]
    [InlineData("\u2029ghbdtn", "EndsWithToken")]
    [InlineData(" ghbdtn", "Differs")]
    [InlineData("\tghbdtn", "Differs")]
    [InlineData("\u00A0ghbdtn", "Differs")]
    [InlineData("\uFFFCghbdtn", "Differs")]
    [InlineData("xghbdtn", "Differs")]
    [InlineData("\nghbdt", "LastKeysMissing")]
    [InlineData("ghbdtm", "Differs")]
    public void ATokenThatMustStartALine_HasALineBreakOrNothingBeforeIt(string read, string match) =>
        Assert.Equal(Enum.Parse<CaretTextMatch>(match), CaretTextComparison.Compare(read, "ghbdtn", CaretTextRule.StartsALine));

    /// <summary>ADR-0065: Slack, Teams and Discord give the page's line break before the first word of an empty field.</summary>
    [Theory]
    [InlineData("\nghbdtn", "ghbdtn")]
    [InlineData("\r\nghbdtn", "ghbdtn")]
    [InlineData("\u2029ghbdtn", "ghbdtn")]
    public void ALineBreakBeforeTheField_IsLeftOut(string read, string field) =>
        Assert.Equal(field, CaretTextComparison.WithinField(read, "ghbdtn".Length + 1, () => true, () => field));

    /// <summary>A new line of the message (Shift+Enter): its line break is the field's own.</summary>
    [Fact]
    public void ALineBreakOfTheField_Stays() =>
        Assert.Equal("\nghbdtn", CaretTextComparison.WithinField("\nghbdtn", 7, () => false, () => throw new InvalidOperationException("Read, though nothing is before the field.")));

    [Fact]
    public void WhereTheFieldsOwnTextCannotBeRead_TheTextStaysAsRead() =>
        Assert.Equal("\nghbdtn", CaretTextComparison.WithinField("\nghbdtn", 7, () => true, () => null));

    /// <summary>Only a line break is looked into: leaving out anything else could make a token stand alone that is joined to other text.</summary>
    [Theory]
    [InlineData("ghbdtn")]
    [InlineData("xghbdtn")]
    [InlineData(" ghbdtn")]
    [InlineData("\uFFFCghbdtn")]
    [InlineData("")]
    public void WithoutALineBreakBeforeTheToken_TheFieldIsNotAskedFor(string read) =>
        Assert.Equal(read, CaretTextComparison.WithinField(
            read, 7, () => throw new InvalidOperationException("The field was asked for."), () => throw new InvalidOperationException("The field was read.")));
}
