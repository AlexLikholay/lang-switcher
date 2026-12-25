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

    /// <summary>ADR-0071: the first letter in the other case, and any apostrophe, are what an application may have changed.</summary>
    [Theory]
    [InlineData("Ghbdtn", "ghbdtn")]
    [InlineData("ghbdtn", "Ghbdtn")]
    [InlineData("x \u041f\u0440\u0438 ", "\u043f\u0440\u0438 ")]
    [InlineData("(Ghbdtn", "(ghbdtn")]
    [InlineData("don\u2019t", "don't")]
    [InlineData("don\u02BCt", "don't")]
    [InlineData("\u2018nj", "'nj")]
    [InlineData("don't", "don\u2019t")]
    [InlineData("\u2018Nj", "'nj")]
    [InlineData("\u2019Nj", "\u02BCnj")]
    public void TheFirstLettersCase_AndTheApostrophe_DoNotCount(string read, string expected) =>
        Assert.Equal(CaretTextMatch.EndsWithToken, CaretTextComparison.Compare(read, expected));

    /// <summary>ADR-0071: nothing else may differ.</summary>
    [Theory]
    [InlineData("gHbdtn", "ghbdtn")]
    [InlineData("ghbdtN", "ghbdtn")]
    [InlineData("(ghBdtn", "(ghbdtn")]
    [InlineData("Rhbdtn", "ghbdtn")]
    [InlineData("don`t", "don't")]
    [InlineData("don\u201Dt", "don't")]
    [InlineData("Dont", "don't")]
    [InlineData("a B", "a b")]
    public void AnyOtherChange_Differs(string read, string expected) =>
        Assert.Equal(CaretTextMatch.Differs, CaretTextComparison.Compare(read, expected));

    /// <summary>ADR-0071: what must be right before the token stays as it is.</summary>
    [Theory]
    [InlineData("\nGhbdtn", "StartsALine", "EndsWithToken")]
    [InlineData(" Ghbdtn", "StartsALine", "Differs")]
    [InlineData(" Ghbdtn", "StandsAlone", "EndsWithToken")]
    [InlineData("xGhbdtn", "StandsAlone", "Differs")]
    public void ACapitalisedToken_StandsWhereItMust(string read, string rule, string match) =>
        Assert.Equal(Enum.Parse<CaretTextMatch>(match), CaretTextComparison.Compare(read, "ghbdtn", Enum.Parse<CaretTextRule>(rule)));

    [Theory]
    [InlineData("x ghbdt", "ghbdtn")]
    [InlineData("x Ghbdt", "ghbdtn")]
    [InlineData("don\u2019", "don't")]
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
