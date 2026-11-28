using LangSwitcher.Platform.Abstractions;
using Microsoft.Win32;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// What LayoutMapDump runs: layouts that are not installed are loaded for the capture only, and the user's layout
/// list and keyboard settings are left as they were (ticket 010).
/// </summary>
[Collection(KeyboardLayoutCollection.Name)]
public sealed class LayoutMapCaptureTests
{
    [Fact]
    public void Capture_LeavesTheLayoutListAndTheKeyboardSettingsAsTheyWere()
    {
        IReadOnlyList<Hkl> layouts = Hkl.Installed();
        IReadOnlyList<string> settings = KeyboardSettings();

        LayoutMapCapture.Capture(CapturedLayouts.Klids);

        Assert.Equal(layouts, Hkl.Installed());
        Assert.Equal(settings, KeyboardSettings());
    }

    [Fact]
    public void Capture_NamesALayoutByItsKlidWithTheKeyboardsOwnLanguage()
    {
        CapturedLayout russian = Assert.Single(LayoutMapCapture.Capture(["00000419"]));

        Assert.Equal(new LayoutId("00000419"), russian.Layout.Id);
        Assert.Equal("ru", russian.Layout.Language);
        Assert.Equal("Russian", russian.Name);
    }

    [Theory]
    [InlineData("0000FFFF")] // Windows would hand out its default layout instead
    [InlineData("0000041a")]
    [InlineData("419")]
    public void Capture_RejectsWhatIsNotTheKlidOfAKeyboard(string klid)
    {
        IReadOnlyList<Hkl> layouts = Hkl.Installed();

        Assert.Throws<ArgumentException>(() => LayoutMapCapture.Capture([klid]));
        Assert.Equal(layouts, Hkl.Installed());
    }

    /// <summary>
    /// The user's keyboard settings: the layout list Windows restores at sign-in (Keyboard Layout) and the language
    /// profile (International\User Profile), one line per registry value.
    /// </summary>
    private static List<string> KeyboardSettings()
    {
        var lines = new List<string>();
        AddValues(Registry.CurrentUser, "Keyboard Layout", lines);
        AddValues(Registry.CurrentUser, @"Control Panel\International\User Profile", lines);
        return lines;
    }

    private static void AddValues(RegistryKey parent, string path, List<string> lines)
    {
        using RegistryKey? key = parent.OpenSubKey(path);
        if (key is null)
        {
            return;
        }

        foreach (string name in key.GetValueNames().Order(StringComparer.Ordinal))
        {
            object? value = key.GetValue(name);
            lines.Add($@"{key.Name}\{name}={(value is string[] values ? string.Join("|", values) : value)}");
        }

        foreach (string subKey in key.GetSubKeyNames().Order(StringComparer.Ordinal))
        {
            AddValues(key, subKey, lines);
        }
    }
}
