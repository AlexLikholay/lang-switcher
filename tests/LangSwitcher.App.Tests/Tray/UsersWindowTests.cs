using LangSwitcher.App.Tray;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App.Tests.Tray;

/// <summary>The window the user came to the tray from (ticket 096), past the taskbar, the overflow and the menu.</summary>
public sealed class UsersWindowTests
{
    private static readonly ForegroundWindow _slack = new("Chrome_WidgetWin_1", IsOwn: false, Handle: 1);
    private static readonly ForegroundWindow _notepad = new("Notepad", IsOwn: false, Handle: 2);
    private static readonly ForegroundWindow _taskbar = new("Shell_TrayWnd", IsOwn: false, Handle: 3);
    private static readonly ForegroundWindow _overflow = new("TopLevelWindowForOverflowXamlIsland", IsOwn: false, Handle: 4);
    private static readonly ForegroundWindow _own = new("Avalonia-1", IsOwn: true, Handle: 5);

    private readonly UsersWindow _users = new();

    [Fact]
    public void TheTaskbarTheOverflowAndTheMenu_AreNotTheUsersWindow()
    {
        Note(_slack, _notepad, _taskbar, _overflow, _own);

        Assert.Equal(_notepad, _users.Find(window => AppTrayHost.IsTray(window, [])));
    }

    [Fact]
    public void ASettingsWindow_IsTheUsers()
    {
        Note(_notepad, _own, _taskbar);

        Assert.Equal(_own, _users.Find(window => AppTrayHost.IsTray(window, [_own.Handle])));
    }

    [Fact]
    public void ManyNotesOfTheTray_KeepTheUsersWindow()
    {
        Note(_notepad);
        Note([.. Enumerable.Repeat(_taskbar, 100)]);

        Assert.Equal(_notepad, _users.Find(window => AppTrayHost.IsTray(window, [])));
    }

    [Fact]
    public void WithNoWindowKnown_ThereIsNone()
    {
        Note(default(ForegroundWindow), _taskbar);

        Assert.Null(_users.Find(window => AppTrayHost.IsTray(window, [])));
    }

    private void Note(params ForegroundWindow[] windows)
    {
        foreach (ForegroundWindow window in windows)
        {
            _users.Note(window);
        }
    }
}
