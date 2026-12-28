using System.Collections.Concurrent;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LangSwitcher.App.Hints;
using LangSwitcher.App.Tests.Tray;
using LangSwitcher.Core;
using LangSwitcher.UserData;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.App.Tests.Hints;

/// <summary>
/// The hint popup (ADR-0077, ticket 099): when it shows a typo hint, what it says, and when it closes, on a clock of the test's;
/// its window on Avalonia's headless platform.
/// </summary>
public sealed class HintPopupTests(TrayUiFixture ui) : IDisposable
{
    private static readonly TypoHint _hint = new("пирвет", "привет", "ru");

    private readonly FakeTrayHost _host = new();
    private readonly FakeTimeProvider _time = new();
    private readonly ConcurrentQueue<Action> _posted = new();
    private bool _isPlaceTaken;
    private HintPopup? _popup;

    [Fact]
    public void AHint_IsShownOnTheUiThread_AndHiddenAsItEnds()
    {
        HintPopup popup = Create();

        _host.SetHint(_hint);
        Assert.False(popup.IsShown);
        RunPosted();
        Assert.True(popup.IsShown);
        Assert.Equal("Typo? пирвет → привет", popup.Text);
        Assert.Equal("Lang Switcher", popup.TitleText);

        _host.SetHint(null);
        RunPosted();
        Assert.False(popup.IsShown);
        Assert.Empty(popup.Text);
    }

    [Fact]
    public void WithTheSettingOff_NoHintIsShown()
    {
        HintPopup popup = Create(isOn: false);
        int changes = 0;
        popup.PropertyChanged += (_, _) => changes++;

        _host.SetHint(_hint);
        RunPosted();

        Assert.False(popup.IsShown);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void TurnedOnAndOff_TheSettingAppliesAtOnce()
    {
        HintPopup popup = Create(isOn: false);
        _host.Set(settings: _host.Settings with { HintPopup = true });
        _host.SetHint(_hint);
        RunPosted();
        Assert.True(popup.IsShown);

        _host.Set(settings: _host.Settings with { HintPopup = false });
        RunPosted();

        Assert.False(popup.IsShown);
    }

    [Fact]
    public void AHintStillPending_IsHiddenAfterItsTime_AndNotShownAgain()
    {
        HintPopup popup = Create();
        _host.SetHint(_hint);
        RunPosted();

        _time.Advance(HintPopup.Duration - TimeSpan.FromMilliseconds(1));
        RunPosted();
        Assert.True(popup.IsShown);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        RunPosted();
        Assert.False(popup.IsShown);

        // Other changes of the app while the hint is pending: the layout, the state, the settings.
        _host.SetLanguage("ru");
        _host.Set(EngineState.Degraded, _host.Settings with { Autostart = true });
        RunPosted();
        Assert.False(popup.IsShown);
    }

    [Fact]
    public void TheNextHint_IsShownForItsOwnTime_ThoughItSaysTheSame()
    {
        HintPopup popup = Create();
        _host.SetHint(_hint);
        RunPosted();
        _time.Advance(HintPopup.Duration);

        // The time of the first is up, but the UI thread learns of it only after the second hint.
        _host.SetHint(null);
        _host.SetHint(_hint with { });
        Assert.True(_posted.TryDequeue(out Action? timeIsUp));
        _posted.Enqueue(timeIsUp);
        RunPosted();
        Assert.True(popup.IsShown);

        _time.Advance(HintPopup.Duration - TimeSpan.FromMilliseconds(1));
        RunPosted();
        Assert.True(popup.IsShown);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        RunPosted();
        Assert.False(popup.IsShown);
    }

    [Fact]
    public void AHintInPlaceOfAnother_OpensTheWindowAnew()
    {
        HintPopup popup = Create();
        _host.SetHint(_hint);
        RunPosted();
        List<(bool, string)> seen = [];
        popup.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HintPopup.IsShown))
            {
                seen.Add((popup.IsShown, popup.Text));
            }
        };

        _host.SetHint(null);
        _host.SetHint(new TypoHint("превет", "привет", "ru"));
        RunPosted();

        Assert.Equal([(false, string.Empty), (true, "Typo? превет → привет")], seen);
    }

    [Fact]
    public void AHintThatEndedBeforeTheUiThreadCame_IsNeverShown()
    {
        HintPopup popup = Create();
        int changes = 0;
        popup.PropertyChanged += (_, _) => changes++;

        _host.SetHint(_hint);
        _host.SetHint(null);
        RunPosted();

        Assert.Equal(0, changes);
    }

    [Fact]
    public void HideHintText_KeepsTheWordsOutOfThePopup()
    {
        HintPopup popup = Create();
        _host.Set(settings: _host.Settings with { HideHintText = true });

        _host.SetHint(_hint);
        RunPosted();

        Assert.True(popup.IsShown);
        Assert.Equal("The last word may have a typo", popup.Text);
    }

    [Fact]
    public void WhereATooltipMayNotHoldTheWords_ThePopupDoes()
    {
        // ADR-0077: Windows 10 may keep a tooltip on disk (ADR-0046), not a window's text.
        var host = new FakeTrayHost { CanToolTipHoldTypedText = false };
        host.Set(settings: host.Settings with { HintPopup = true });
        using var popup = new HintPopup(host, _posted.Enqueue, _time, CultureInfo.InvariantCulture, () => false);

        host.SetHint(_hint);
        RunPosted();

        Assert.Equal("Typo? пирвет → привет", popup.Text);
    }

    [Fact]
    public void WhileTheAdditionWindowIsOpen_AHintIsNotShown_NorOnceItIsClosed()
    {
        HintPopup popup = Create();
        _isPlaceTaken = true;
        _host.SetHint(_hint);
        RunPosted();
        Assert.False(popup.IsShown);

        _isPlaceTaken = false;
        _host.SetLanguage("ru");
        RunPosted();
        Assert.False(popup.IsShown);
    }

    [Fact]
    public void ThePopup_GivesWayToTheAdditionWindow_AndTheNextHintIsShown()
    {
        HintPopup popup = Create();
        _host.SetHint(_hint);
        RunPosted();

        popup.GiveWay();
        Assert.False(popup.IsShown);
        _host.SetLanguage("ru");
        RunPosted();
        Assert.False(popup.IsShown);

        _host.SetHint(null);
        RunPosted();
        _host.SetHint(_hint);
        RunPosted();
        Assert.True(popup.IsShown);
    }

    [Fact]
    public void ADisposedPopup_FollowsNothing()
    {
        HintPopup popup = Create();
        _host.SetHint(_hint);
        RunPosted();
        Assert.True(popup.IsShown);

        popup.Dispose();
        _time.Advance(HintPopup.Duration);

        Assert.False(_host.HasSubscribers);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task TheWindow_ShowsTheHint_TakesNoFocus_AndClosesWithIt()
    {
        HintPopup popup = Create();

        (string? text, bool activated, bool inTaskbar, bool topmost, int open) = await ui.OnUiThread(() =>
        {
            List<Window> windows = [];
            using IDisposable opened = Window.WindowOpenedEvent.AddClassHandler<HintWindow>((window, _) =>
            {
                windows.Add(window);
                window.Closed += (_, _) => windows.Remove(window);
            });
            popup.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(HintPopup.IsShown))
                {
                    HintWindow.Follow(windows, popup);
                }
            };
            _host.SetHint(_hint);
            RunPosted();
            Dispatcher.UIThread.RunJobs();
            Window window = Assert.Single(windows);
            string? text = window.GetVisualDescendants().OfType<TextBlock>().First(block => block.Name == "Message").Text;
            (bool ShowActivated, bool ShowInTaskbar, bool Topmost) shown = (window.ShowActivated, window.ShowInTaskbar, window.Topmost);

            _host.SetHint(null);
            RunPosted();
            Dispatcher.UIThread.RunJobs();
            return (text, shown.ShowActivated, shown.ShowInTaskbar, shown.Topmost, windows.Count);
        });

        Assert.Equal("Typo? пирвет → привет", text);
        Assert.False(activated);
        Assert.False(inTaskbar);
        Assert.True(topmost);
        Assert.Equal(0, open);
    }

    public void Dispose() => _popup?.Dispose();

    private HintPopup Create(bool isOn = true)
    {
        _host.Set(settings: _host.Settings with { HintPopup = isOn, UiLanguage = UiLanguage.English });
        return _popup = new HintPopup(_host, _posted.Enqueue, _time, CultureInfo.InvariantCulture, () => _isPlaceTaken);
    }

    private void RunPosted()
    {
        while (_posted.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
