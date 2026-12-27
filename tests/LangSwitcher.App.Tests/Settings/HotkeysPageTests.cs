using System.Globalization;
using LangSwitcher.App.Settings;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Settings;

/// <summary>
/// The settings window's hotkeys page (ADR-0014, ticket 094): the manual conversion hotkey, the chords taken from a key
/// capture, their conflicts with our own hotkeys and with other applications', and the reset. The posted work runs when the
/// test says so, as the UI thread's would.
/// </summary>
public sealed class HotkeysPageTests : IDisposable
{
    private const byte K = 0x25;
    private const byte F9 = 0x43;
    private const byte PauseKey = 0x45;
    private const byte Escape = 0x01;
    private const byte Enter = 0x1C;
    private const byte LeftCtrl = 0x1D;

    private readonly Queue<Action> _posted = [];
    private readonly FakeSettingsHost _host = new();
    private readonly SettingsViewModel _viewModel;
    private readonly HotkeysPage _page;

    public HotkeysPageTests()
    {
        _viewModel = new SettingsViewModel(_host, _posted.Enqueue, CultureInfo.InvariantCulture);
        _page = _viewModel.Pages.OfType<HotkeysPage>().Single();
        _viewModel.SelectedPage = _page;
    }

    private HotkeySettings Hotkeys => _host.Settings.Hotkeys;

    private FakeCapture Capture => _host.Captures[^1];

    private HotkeyRow ConvertSelection => _page.Chords[0];

    private HotkeyRow PauseRow => _page.Chords[1];

    public void Dispose() => _viewModel.Dispose();

    // The manual conversion hotkey.

    [Fact]
    public void TheTriggers_AreReadAndSaved()
    {
        Assert.Equal(["Right Ctrl twice", "Right Shift twice", "Pause key"], _page.Triggers.Select(trigger => trigger.Text));
        Assert.Equal([true, false, false], _page.Triggers.Select(trigger => trigger.IsSelected));

        _page.Triggers[1].IsSelected = true;

        Assert.Equal(ManualConversionTrigger.DoubleRightShift, Hotkeys.ManualConversion);
        Assert.Equal([false, true, false], _page.Triggers.Select(trigger => trigger.IsSelected));
        Assert.True(_page.IsDoubleTap);
    }

    [Fact]
    public void ATriggerUnselected_ChangesNothing()
    {
        _page.Triggers[0].IsSelected = false;

        Assert.Empty(_host.Saved);
        Assert.True(_page.Triggers[0].IsSelected);
    }

    [Fact]
    public void ThePauseTrigger_IsSaved_AndHasNoInterval()
    {
        _page.Triggers[2].IsSelected = true;

        Assert.Equal(ManualConversionTrigger.Pause, Hotkeys.ManualConversion);
        Assert.False(_page.IsDoubleTap);
        Assert.Empty(_page.TriggerMessage);
    }

    [Fact]
    public void ThePauseTrigger_IsRefused_WhereAChordIsPause()
    {
        SetHotkeys(new HotkeySettings { AddLastWord = "Pause" });

        _page.Triggers[2].IsSelected = true;

        Assert.Empty(_host.Saved);
        Assert.Equal([true, false, false], _page.Triggers.Select(trigger => trigger.IsSelected));
        Assert.Equal("Pause is already used here: Add the last word to the dictionary. Nothing was changed.", _page.TriggerMessage);

        _page.Triggers[1].IsSelected = true;
        Assert.Empty(_page.TriggerMessage);
    }

    [Fact]
    public void ThePauseTrigger_IsRefused_WhereAnotherApplicationHasPause()
    {
        _host.Availability = chord => chord == new KeyChord(ModifierState.None, new ScanCode(PauseKey, false)) ? HotkeyAvailability.Taken : HotkeyAvailability.Free;

        _page.Triggers[2].IsSelected = true;

        Assert.Empty(_host.Saved);
        Assert.Equal("Pause is already used by another application or by Windows. Nothing was changed.", _page.TriggerMessage);
    }

    [Fact]
    public void TheInterval_IsReadAndSaved_AndOnlyTheRangeIsOffered()
    {
        Assert.Equal(300, _page.DoubleTapInterval);
        Assert.Equal([150, 200, 250, 300, 350, 400, 450, 500, 550, 600], _page.DoubleTapIntervals);

        _page.DoubleTapInterval = 450;

        Assert.Equal(TimeSpan.FromMilliseconds(450), Hotkeys.DoubleTapInterval);
        Assert.Equal(450, _page.DoubleTapInterval);
    }

    [Theory]
    [InlineData(100, 150)]
    [InlineData(900, 600)]
    public void TheInterval_StaysInTheRange(int asked, int saved)
    {
        _page.DoubleTapInterval = asked;

        Assert.Equal(TimeSpan.FromMilliseconds(saved), Hotkeys.DoubleTapInterval);
    }

    [Fact]
    public void AnIntervalOfTheSettingsFile_IsOfferedToo()
    {
        SetHotkeys(new HotkeySettings { DoubleTapInterval = TimeSpan.FromMilliseconds(333) });

        Assert.Equal(333, _page.DoubleTapInterval);
        Assert.Equal([150, 200, 250, 300, 333, 350, 400, 450, 500, 550, 600], _page.DoubleTapIntervals);
    }

    // The chords.

    [Fact]
    public void EveryChord_HasItsRow_UnassignedByDefault()
    {
        Assert.Equal(
            [
                "Convert the selection in any application", "Pause or resume", "Add the last word to the dictionary",
                "Add the selected word to the dictionary", "Accept the typo hint",
            ],
            _page.Chords.Select(row => row.Name));
        Assert.All(_page.Chords, row => Assert.Equal("Not assigned", row.ChordText));
        Assert.All(_page.Chords, row => Assert.False(row.ClearCommand.CanExecute(null)));
    }

    [Fact]
    public void EachRow_WritesItsOwnHotkey()
    {
        byte key = 0x3B; // F1, F2, …
        foreach (HotkeyRow row in _page.Chords)
        {
            Press(row, key++, kind: KeyKind.Function);
        }

        Assert.Equal(new HotkeySettings { ConvertSelection = "F1", Pause = "F2", AddLastWord = "F3", AddSelection = "F4", AcceptTypoFix = "F5" }, Hotkeys);
        Assert.Equal(["F1", "F2", "F3", "F4", "F5"], _page.Chords.Select(row => row.ChordText));
    }

    [Fact]
    public void Listening_TheRowSaysSo_UntilTheChordIsPressed()
    {
        ConvertSelection.AssignCommand.Execute(null);
        Assert.True(ConvertSelection.IsListening);
        Assert.Equal(("Press the keys…", "Cancel"), (ConvertSelection.ChordText, ConvertSelection.AssignText));

        Capture.Press(LeftCtrl, kind: KeyKind.LeftCtrl);
        RunPosted();
        Assert.True(ConvertSelection.IsListening);
        Assert.Empty(ConvertSelection.Message);
        Capture.Press(K, ModifierState.Ctrl);
        RunPosted();

        Assert.False(ConvertSelection.IsListening);
        Assert.False(Capture.IsOpen);
        Assert.Equal("Ctrl+K", Hotkeys.ConvertSelection);
        Assert.Equal(("Ctrl+K", "Assign"), (ConvertSelection.ChordText, ConvertSelection.AssignText));
        Assert.Empty(ConvertSelection.Message);
    }

    [Fact]
    public void KeysThatMakeNoChord_AreRefused_AndTheRowListensOn()
    {
        // The button pressed with Enter held: its auto-repeat is the first key of the capture.
        ConvertSelection.AssignCommand.Execute(null);
        Capture.Press(Enter, kind: KeyKind.Enter);
        Capture.Release(Enter, KeyKind.Enter);
        RunPosted();

        Assert.True(ConvertSelection.IsListening);
        Assert.StartsWith("These keys cannot be a hotkey.", ConvertSelection.Message, StringComparison.Ordinal);
        Assert.Empty(_host.Saved);

        Capture.Press(F9, kind: KeyKind.Function);
        RunPosted();
        Assert.Equal("F9", Hotkeys.ConvertSelection);
        Assert.Empty(ConvertSelection.Message);
    }

    [Fact]
    public void Escape_EndsListening_AndChangesNothing()
    {
        SetHotkeys(new HotkeySettings { ConvertSelection = "F9" });
        ConvertSelection.AssignCommand.Execute(null);

        Capture.Press(Escape, kind: KeyKind.Escape);
        RunPosted();

        Assert.False(ConvertSelection.IsListening);
        Assert.False(Capture.IsOpen);
        Assert.Empty(_host.Saved);
        Assert.Equal("F9", ConvertSelection.ChordText);
    }

    [Fact]
    public void AKeyPostedAfterTheChord_ChangesNothing()
    {
        ConvertSelection.AssignCommand.Execute(null);

        Capture.Press(K, ModifierState.Ctrl);
        Capture.Press(F9, kind: KeyKind.Function);
        RunPosted();

        Assert.Equal("Ctrl+K", Hotkeys.ConvertSelection);
        _ = Assert.Single(_host.Saved);
    }

    [Fact]
    public void AssignPressedAgain_Cancels()
    {
        ConvertSelection.AssignCommand.Execute(null);
        ConvertSelection.AssignCommand.Execute(null);

        Assert.False(ConvertSelection.IsListening);
        Assert.False(Assert.Single(_host.Captures).IsOpen);
    }

    [Fact]
    public void AnotherRow_TakesTheListening()
    {
        ConvertSelection.AssignCommand.Execute(null);
        PauseRow.AssignCommand.Execute(null);
        RunPosted();

        Assert.False(ConvertSelection.IsListening);
        Assert.True(PauseRow.IsListening);
        Assert.Equal([false, true], _host.Captures.Select(capture => capture.IsOpen));
    }

    [Fact]
    public void ACaptureThatEndsByItself_EndsListening()
    {
        ConvertSelection.AssignCommand.Execute(null);

        Capture.End();
        RunPosted();

        Assert.False(ConvertSelection.IsListening);
        Assert.Equal("Not assigned", ConvertSelection.ChordText);
    }

    [Fact]
    public void AnotherPage_TheWindowLeft_OrClosed_GivesTheKeyboardBack()
    {
        ConvertSelection.AssignCommand.Execute(null);
        _viewModel.SelectedPage = _viewModel.Pages[0];
        Assert.False(Capture.IsOpen);

        _viewModel.SelectedPage = _page;
        ConvertSelection.AssignCommand.Execute(null);
        _viewModel.Leave();
        Assert.False(Capture.IsOpen);
        Assert.False(ConvertSelection.IsListening);

        ConvertSelection.AssignCommand.Execute(null);
        _viewModel.Dispose();
        Assert.False(Capture.IsOpen);
        Assert.Equal(3, _host.Captures.Count);
    }

    // Conflicts.

    [Fact]
    public void AChordOfAnotherOfOurHotkeys_IsRefused_WithItsName()
    {
        SetHotkeys(new HotkeySettings { ConvertSelection = "F9", Pause = "Ctrl+K" });

        Press(ConvertSelection, K, ModifierState.Ctrl);

        Assert.Empty(_host.Saved);
        Assert.False(ConvertSelection.IsListening);
        Assert.False(Capture.IsOpen);
        Assert.Equal("F9", ConvertSelection.ChordText);
        Assert.Equal("Ctrl+K is already used here: Pause or resume. Nothing was changed.", ConvertSelection.Message);
    }

    [Fact]
    public void PauseAsAChord_IsRefused_WhereItConvertsManually()
    {
        SetHotkeys(new HotkeySettings { ManualConversion = ManualConversionTrigger.Pause });

        Press(PauseRow, PauseKey, kind: KeyKind.Other);

        Assert.Empty(_host.Saved);
        Assert.Equal("Pause is already used here: Convert the last word or the selection. Nothing was changed.", PauseRow.Message);
    }

    [Fact]
    public void AHotkeysOwnChord_PressedAgain_IsNoConflict()
    {
        SetHotkeys(new HotkeySettings { ConvertSelection = "Ctrl+K" });

        Press(ConvertSelection, K, ModifierState.Ctrl);

        Assert.Equal("Ctrl+K", Hotkeys.ConvertSelection);
        Assert.Empty(ConvertSelection.Message);
    }

    [Fact]
    public void AChordAnotherApplicationRegistered_IsRefused()
    {
        // Decision of the user, 2026-12-27: refused, as the hook would take the chord from that application.
        _host.Availability = chord => chord == new KeyChord(ModifierState.Ctrl, new ScanCode(K, false)) ? HotkeyAvailability.Taken : HotkeyAvailability.Free;

        Press(ConvertSelection, K, ModifierState.Ctrl);

        Assert.Empty(_host.Saved);
        Assert.Equal("Not assigned", ConvertSelection.ChordText);
        Assert.Equal("Ctrl+K is already used by another application or by Windows. Nothing was changed.", ConvertSelection.Message);
    }

    [Fact]
    public void AChordWindowsCannotCheck_IsAssigned_AndTheRowSaysSo()
    {
        _host.Availability = _ => HotkeyAvailability.Unavailable;

        Press(ConvertSelection, F9, kind: KeyKind.Function);

        Assert.Equal("F9", Hotkeys.ConvertSelection);
        Assert.Equal("F9 is assigned. Windows could not tell whether another application uses it.", ConvertSelection.Message);
    }

    [Fact]
    public void AMessage_GoesOnceTheRowListensAgain()
    {
        SetHotkeys(new HotkeySettings { Pause = "F9" });
        Press(ConvertSelection, F9, kind: KeyKind.Function);
        Assert.NotEmpty(ConvertSelection.Message);

        ConvertSelection.AssignCommand.Execute(null);

        Assert.Empty(ConvertSelection.Message);
    }

    // Clear and reset.

    [Fact]
    public void Clear_TakesTheChord()
    {
        SetHotkeys(new HotkeySettings { ConvertSelection = "F9", Pause = "F8" });
        Assert.True(ConvertSelection.ClearCommand.CanExecute(null));

        ConvertSelection.ClearCommand.Execute(null);

        Assert.Equal(new HotkeySettings { Pause = "F8" }, Hotkeys);
        Assert.Equal("Not assigned", ConvertSelection.ChordText);
        Assert.False(ConvertSelection.ClearCommand.CanExecute(null));
    }

    [Fact]
    public void Reset_GivesEveryDefault_AndEndsListening()
    {
        SetHotkeys(new HotkeySettings
        {
            ManualConversion = ManualConversionTrigger.Pause,
            DoubleTapInterval = TimeSpan.FromMilliseconds(500),
            ConvertSelection = "F9",
            AddSelection = "Ctrl+K",
        });
        ConvertSelection.AssignCommand.Execute(null);

        _page.ResetCommand.Execute(null);

        Assert.Equal(HotkeySettings.Default, Hotkeys);
        Assert.False(Capture.IsOpen);
        Assert.True(_page.Triggers[0].IsSelected);
        Assert.All(_page.Chords, row => Assert.Equal("Not assigned", row.ChordText));
    }

    [Fact]
    public void AChangeElsewhere_IsShown_AndALanguageToo()
    {
        SetHotkeys(new HotkeySettings { ConvertSelection = "F9" });
        Assert.Equal("F9", ConvertSelection.ChordText);

        _host.Set(_host.Settings with { UiLanguage = UiLanguage.Russian, Hotkeys = HotkeySettings.Default });
        RunPosted();

        Assert.Equal("Не назначено", ConvertSelection.ChordText);
        Assert.Equal("Правый Ctrl дважды", _page.Triggers[0].Text);
    }

    private void SetHotkeys(HotkeySettings hotkeys)
    {
        _host.Set(_host.Settings with { Hotkeys = hotkeys });
        RunPosted();
    }

    /// <summary>Has a row listen and presses a key with modifiers held.</summary>
    private void Press(HotkeyRow row, byte makeCode, ModifierState modifiers = ModifierState.None, KeyKind kind = KeyKind.Printable)
    {
        row.AssignCommand.Execute(null);
        Capture.Press(makeCode, modifiers, kind);
        RunPosted();
    }

    private void RunPosted()
    {
        while (_posted.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
