namespace LangSwitcher.UserData.Tests;

/// <summary>
/// The syntax of a hotkey chord in the settings (ticket 061): modifiers in the order Ctrl, Alt, Shift, Win, each at most
/// once, then one key; a key other than F1–F24 and Pause needs Ctrl, Alt or Win, so that no chord swallows
/// what the user types or edits with (a letter, Space, Shift+Insert).
/// </summary>
public sealed class HotkeyChordTests
{
    [Theory]
    [InlineData("Ctrl+Shift+K")]
    [InlineData("Ctrl+Alt+P")]
    [InlineData("Alt+F12")]
    [InlineData("Win+Space")]
    [InlineData("Ctrl+Alt+Shift+Win+0")]
    [InlineData("Ctrl+9")]
    [InlineData("F1")]
    [InlineData("F24")]
    [InlineData("Shift+F9")]
    [InlineData("Pause")]
    [InlineData("Ctrl+Pause")]
    [InlineData("Ctrl+Insert")]
    [InlineData("Alt+Delete")]
    [InlineData("Ctrl+Home")]
    [InlineData("Ctrl+End")]
    [InlineData("Ctrl+PageUp")]
    [InlineData("Ctrl+PageDown")]
    public void AValidChord_IsAccepted(string chord) => Assert.True(HotkeyChord.IsValid(chord));

    [Theory]
    [InlineData("")]
    [InlineData("K")]
    [InlineData("5")]
    [InlineData("Space")]
    [InlineData("Shift+K")]
    [InlineData("Shift+Space")]
    [InlineData("Insert")]
    [InlineData("Shift+Ctrl+K")]
    [InlineData("Win+Ctrl+K")]
    [InlineData("Ctrl+Ctrl+K")]
    [InlineData("ctrl+K")]
    [InlineData("Ctrl+k")]
    [InlineData("Ctrl+")]
    [InlineData("+K")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Shift")]
    [InlineData("Ctrl+F0")]
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+F01")]
    [InlineData("Ctrl+Enter")]
    [InlineData("Ctrl+K+L")]
    [InlineData(" Ctrl+K")]
    [InlineData("Ctrl + K")]
    [InlineData("Ctrl+К")]
    public void AnInvalidChord_IsRefused(string chord) => Assert.False(HotkeyChord.IsValid(chord));
}
