namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>From a Windows language id to the language a language pack names (ARCHITECTURE §5.2).</summary>
public sealed class LanguageTagTests
{
    [Theory]
    [InlineData(0x0409, "en")]
    [InlineData(0x0809, "en")]
    [InlineData(0x0419, "ru")]
    [InlineData(0x0819, "ru")]
    [InlineData(0x0422, "uk")]
    public void PackLanguageOf_IsThePrimarySubtagOfTheLocaleName(int languageId, string language) =>
        Assert.Equal(language, LanguageTags.PackLanguageOf((ushort)languageId));

    [Fact]
    public void PackLanguageOf_IsUndeterminedForALanguageWindowsCannotName() =>
        Assert.Equal("und", LanguageTags.PackLanguageOf(0x007F));
}
