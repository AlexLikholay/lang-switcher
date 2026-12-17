using Microsoft.Win32;

namespace LangSwitcher.App.Tests;

/// <summary>
/// The autostart toggle (ADR-0017, ticket 090) on a key of the test's own under HKCU, never the user's <c>Run</c> key: the
/// setting writes or removes the app's value and leaves the others alone.
/// </summary>
public sealed class AutostartTests : IDisposable
{
    private readonly string _key = $@"Software\LangSwitcher.Tests\Autostart-{Guid.NewGuid():N}";
    private readonly RecordingSink _diagnostics = new();

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);

    [Fact]
    public void On_WritesTheQuotedExecutable_AndAgainChangesNothing()
    {
        var autostart = new Autostart(_key, @"C:\Program Files\Lang Switcher\LangSwitcher.exe", _diagnostics);

        Assert.True(autostart.Apply(enabled: true));
        Assert.True(autostart.Apply(enabled: true));

        Assert.Equal("\"C:\\Program Files\\Lang Switcher\\LangSwitcher.exe\"", Value(Autostart.ValueName));
        Assert.Equal(RegistryValueKind.String, Key().GetValueKind(Autostart.ValueName));
    }

    [Fact]
    public void On_ReplacesAValueThatNamesAnotherPath()
    {
        Key(writable: true).SetValue(Autostart.ValueName, "\"C:\\old\\LangSwitcher.exe\"");

        Assert.True(new Autostart(_key, @"C:\new\LangSwitcher.exe", _diagnostics).Apply(enabled: true));

        Assert.Equal("\"C:\\new\\LangSwitcher.exe\"", Value(Autostart.ValueName));
    }

    [Fact]
    public void Off_RemovesTheValue_AndLeavesTheOthers()
    {
        using (RegistryKey key = Key(writable: true))
        {
            key.SetValue(Autostart.ValueName, "\"x.exe\"");
            key.SetValue("Other", "\"other.exe\"");
        }

        Assert.True(new Autostart(_key, @"C:\x.exe", _diagnostics).Apply(enabled: false));

        Assert.Null(Value(Autostart.ValueName));
        Assert.Equal("\"other.exe\"", Value("Other"));
    }

    [Fact]
    public void Off_WithoutTheKey_ChangesNothing()
    {
        Assert.True(new Autostart(_key, @"C:\x.exe", _diagnostics).Apply(enabled: false));

        Assert.Null(Registry.CurrentUser.OpenSubKey(_key));
    }

    [Fact]
    public void AKeyThatCannotBeWritten_IsCounted_NotThrown()
    {
        // HKCU itself refuses a value under an empty key name with a path that is no key name.
        var autostart = new Autostart(new string('x', 300), @"C:\x.exe", _diagnostics);

        Assert.False(autostart.Apply(enabled: true));
        Assert.Equal(1, _diagnostics.CountOf(AppDiagnostic.AutostartFailed));
    }

    private RegistryKey Key(bool writable = false) => writable ? Registry.CurrentUser.CreateSubKey(_key, writable: true) : Registry.CurrentUser.OpenSubKey(_key)!;

    private string? Value(string name)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_key);
        return key?.GetValue(name) as string;
    }
}
