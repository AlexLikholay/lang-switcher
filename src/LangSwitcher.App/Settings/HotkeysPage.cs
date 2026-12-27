using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's hotkeys page (ADR-0014, ticket 094): the manual conversion hotkey with its double-tap interval, a
/// row for each hotkey chord, and the reset to the defaults. A chord is taken from a key capture; one that another of our
/// hotkeys has, or that another application or Windows registered, is refused with a message, and nothing changes: the hook
/// would take it from that application (decision of the user, 2026-12-27).
/// </summary>
internal sealed class HotkeysPage : SettingsPage
{
    /// <summary>The steps of the intervals offered, in milliseconds.</summary>
    private const int IntervalStep = 50;

    private static readonly int _minInterval = (int)HotkeySettings.MinDoubleTapInterval.TotalMilliseconds;
    private static readonly int _maxInterval = (int)HotkeySettings.MaxDoubleTapInterval.TotalMilliseconds;
    private static readonly int[] _intervals = [.. Enumerable.Range(0, ((_maxInterval - _minInterval) / IntervalStep) + 1).Select(step => _minInterval + (step * IntervalStep))];

    private Func<UiTexts, string>? _triggerMessage;

    /// <summary>Creates the page.</summary>
    internal HotkeysPage(SettingsContext context)
        : base(context)
    {
        Triggers =
        [
            new TriggerChoice(ManualConversionTrigger.DoubleRightCtrl, TextKey.TriggerDoubleRightCtrl, this),
            new TriggerChoice(ManualConversionTrigger.DoubleRightShift, TextKey.TriggerDoubleRightShift, this),
            new TriggerChoice(ManualConversionTrigger.Pause, TextKey.TriggerPause, this),
        ];
        Chords =
        [
            new HotkeyRow(TextKey.HotkeyConvertSelection, hotkeys => hotkeys.ConvertSelection, (hotkeys, chord) => hotkeys with { ConvertSelection = chord }, this),
            new HotkeyRow(TextKey.HotkeyPause, hotkeys => hotkeys.Pause, (hotkeys, chord) => hotkeys with { Pause = chord }, this),
            new HotkeyRow(TextKey.HotkeyAddLastWord, hotkeys => hotkeys.AddLastWord, (hotkeys, chord) => hotkeys with { AddLastWord = chord }, this),
            new HotkeyRow(TextKey.HotkeyAddSelection, hotkeys => hotkeys.AddSelection, (hotkeys, chord) => hotkeys with { AddSelection = chord }, this),
            new HotkeyRow(TextKey.HotkeyAcceptTypoFix, hotkeys => hotkeys.AcceptTypoFix, (hotkeys, chord) => hotkeys with { AcceptTypoFix = chord }, this),
        ];
        ResetCommand = new RelayCommand(Reset);
    }

    /// <summary>The manual conversion hotkeys to choose from.</summary>
    public IReadOnlyList<TriggerChoice> Triggers { get; }

    /// <summary>The hotkeys assigned to chords.</summary>
    public IReadOnlyList<HotkeyRow> Chords { get; }

    /// <summary>Why the trigger chosen last was refused; empty where it was not.</summary>
    public string TriggerMessage => TextOf(_triggerMessage);

    /// <summary>The double-tap interval in milliseconds; one out of range is taken to the nearest.</summary>
    public int DoubleTapInterval
    {
        get => (int)Hotkeys.DoubleTapInterval.TotalMilliseconds;
        set
        {
            var interval = TimeSpan.FromMilliseconds(Math.Clamp(value, _minInterval, _maxInterval));
            SaveHotkeys(hotkeys => hotkeys with { DoubleTapInterval = interval });
            OnPropertyChanged();
        }
    }

    /// <summary>The intervals the list offers, one the settings file has besides them included.</summary>
    public IReadOnlyList<int> DoubleTapIntervals => _intervals.Contains(DoubleTapInterval) ? _intervals : [.. _intervals.Append(DoubleTapInterval).Order()];

    /// <summary>Whether the manual conversion hotkey is a double tap: Pause has no interval.</summary>
    public bool IsDoubleTap => Hotkeys.ManualConversion != ManualConversionTrigger.Pause;

    /// <summary>Sets every hotkey to its default.</summary>
    public IRelayCommand ResetCommand { get; }

    /// <summary>The header of <see cref="Triggers"/>.</summary>
    public string ManualConversionText => Texts[TextKey.SettingsManualConversion];

    /// <summary>What the manual conversion hotkey does.</summary>
    public string ManualConversionNote => Texts[TextKey.SettingsManualConversionNote];

    /// <summary>The label of <see cref="DoubleTapInterval"/>.</summary>
    public string DoubleTapIntervalText => Texts[TextKey.SettingsDoubleTapInterval];

    /// <summary>The header of <see cref="Chords"/>.</summary>
    public string ChordsText => Texts[TextKey.SettingsChords];

    /// <summary>How a chord is assigned.</summary>
    public string ChordsNote => Texts[TextKey.SettingsChordsNote];

    /// <summary>The caption of <see cref="ResetCommand"/>.</summary>
    public string ResetText => Texts[TextKey.SettingsHotkeysReset];

    private protected override TextKey TitleKey => TextKey.SettingsPageHotkeys;

    /// <summary>The hotkeys as the settings hold them now.</summary>
    internal HotkeySettings Hotkeys => Settings.Hotkeys;

    /// <inheritdoc/>
    internal override void Refresh()
    {
        foreach (TriggerChoice trigger in Triggers)
        {
            trigger.Refresh();
        }

        foreach (HotkeyRow row in Chords)
        {
            row.Refresh();
        }

        base.Refresh();
    }

    /// <summary>No row listens any more: the keys go to the windows again.</summary>
    internal override void Leave()
    {
        foreach (HotkeyRow row in Chords)
        {
            row.StopListening();
        }
    }

    /// <summary>Chooses the manual conversion hotkey; Pause only where no other hotkey and no other application has it.</summary>
    internal void Choose(ManualConversionTrigger trigger)
    {
        _triggerMessage = null;
        if (trigger != Hotkeys.ManualConversion)
        {
            HotkeyAvailability availability = HotkeyAvailability.Free;
            if (trigger == ManualConversionTrigger.Pause)
            {
                _triggerMessage = ConflictOf(HotkeyBindings.PauseText, null, out availability);
            }

            if (_triggerMessage is null)
            {
                SaveHotkeys(hotkeys => hotkeys with { ManualConversion = trigger });
                _triggerMessage = NoteOf(HotkeyBindings.PauseText, availability);
            }
        }

        Refresh();
    }

    /// <summary>Why a chord cannot be a hotkey's: another of our hotkeys has it, or another application or Windows registered it.</summary>
    /// <param name="chord">The chord's text.</param>
    /// <param name="own">The row that asks, whose own chord is no conflict; null for the manual conversion hotkey.</param>
    /// <param name="availability">What Windows says of the chord; free where our own hotkeys already refuse it.</param>
    /// <returns>The message in a UI language; null where there is no conflict.</returns>
    internal Func<UiTexts, string>? ConflictOf(string chord, HotkeyRow? own, out HotkeyAvailability availability)
    {
        availability = HotkeyAvailability.Free;
        TextKey? used = own is not null && chord == HotkeyBindings.PauseText && Hotkeys.ManualConversion == ManualConversionTrigger.Pause
            ? TextKey.SettingsManualConversion
            : Chords.FirstOrDefault(row => row != own && row.Chord == chord)?.NameKey;
        if (used is { } name)
        {
            return texts => texts.Format(TextKey.HotkeyUsedByOurs, chord, texts[name]);
        }

        availability = Context.Host.CheckHotkey(HotkeyBindings.Chord(chord));
        return availability == HotkeyAvailability.Taken ? texts => texts.Format(TextKey.HotkeyTaken, chord) : null;
    }

    /// <summary>What to say of an assigned chord: that Windows could not check it; null where it could.</summary>
    internal static Func<UiTexts, string>? NoteOf(string chord, HotkeyAvailability availability) =>
        availability == HotkeyAvailability.Unavailable ? texts => texts.Format(TextKey.HotkeyUnchecked, chord) : null;

    /// <summary>Opens a key capture whose keys and end come on the UI thread.</summary>
    internal IDisposable CaptureKeys(Action<Keystroke> onKey, Action onEnded) =>
        Context.Host.CaptureKeys(keystroke => Context.Post(() => onKey(keystroke)), () => Context.Post(onEnded));

    /// <summary>Saves a change of the hotkeys.</summary>
    internal void SaveHotkeys(Func<HotkeySettings, HotkeySettings> change) => Context.Save(settings => settings with { Hotkeys = change(settings.Hotkeys) });

    /// <summary>A text in the UI language.</summary>
    internal string TextOf(TextKey key) => Texts[key];

    /// <summary>A message in the UI language; empty for none.</summary>
    internal string TextOf(Func<UiTexts, string>? message) => message?.Invoke(Texts) ?? string.Empty;

    private void Reset()
    {
        Leave();
        _triggerMessage = null;
        foreach (HotkeyRow row in Chords)
        {
            row.ForgetMessage();
        }

        SaveHotkeys(_ => HotkeySettings.Default);
        Refresh();
    }
}

/// <summary>A manual conversion hotkey as a radio button (ticket 094).</summary>
internal sealed class TriggerChoice(ManualConversionTrigger value, TextKey text, HotkeysPage page) : ObservableObject
{
    /// <summary>Its name.</summary>
    public string Text => page.TextOf(text);

    /// <summary>Whether it is the one chosen; it is never unchosen but by choosing another.</summary>
    public bool IsSelected
    {
        get => page.Hotkeys.ManualConversion == value;
        set
        {
            if (value)
            {
                page.Choose(Value);
            }
            else
            {
                OnPropertyChanged();
            }
        }
    }

    private ManualConversionTrigger Value => value;

    /// <summary>Reads the choice anew.</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// A hotkey assigned to a chord, as a row of the page (ticket 094). While it listens, a key capture takes every key: the
/// chord is the first key that is no modifier with the modifiers held. Esc alone ends listening; keys that make no chord
/// leave it listening, as the first may be the auto-repeat of the Enter that pressed the button.
/// </summary>
internal sealed class HotkeyRow : ObservableObject
{
    private readonly Func<HotkeySettings, string?> _read;
    private readonly Func<HotkeySettings, string?, HotkeySettings> _write;
    private readonly HotkeysPage _page;
    private Listening? _listening;
    private Func<UiTexts, string>? _message;

    /// <summary>Creates the row.</summary>
    /// <param name="name">The hotkey's name.</param>
    /// <param name="read">Its chord in the settings.</param>
    /// <param name="write">The settings with its chord changed.</param>
    /// <param name="page">The page.</param>
    internal HotkeyRow(TextKey name, Func<HotkeySettings, string?> read, Func<HotkeySettings, string?, HotkeySettings> write, HotkeysPage page)
    {
        (NameKey, _read, _write, _page) = (name, read, write, page);
        AssignCommand = new RelayCommand(ToggleListening);
        ClearCommand = new RelayCommand(Clear, () => Chord is not null);
    }

    /// <summary>The hotkey's name.</summary>
    public string Name => _page.TextOf(NameKey);

    /// <summary>The chord, that there is none, or that the row listens.</summary>
    public string ChordText => IsListening ? _page.TextOf(TextKey.HotkeyListening) : Chord ?? _page.TextOf(TextKey.HotkeyUnassigned);

    /// <summary>Why the keys pressed were refused, or what the user should know of the chord assigned; empty for nothing.</summary>
    public string Message => _page.TextOf(_message);

    /// <summary>The caption of <see cref="AssignCommand"/>.</summary>
    public string AssignText => _page.TextOf(IsListening ? TextKey.HotkeyCancel : TextKey.HotkeyAssign);

    /// <summary>The caption of <see cref="ClearCommand"/>.</summary>
    public string ClearText => _page.TextOf(TextKey.HotkeyClear);

    /// <summary>Whether the row listens for keys.</summary>
    public bool IsListening => _listening is not null;

    /// <summary>Listens for the chord, or stops listening.</summary>
    public IRelayCommand AssignCommand { get; }

    /// <summary>Takes the chord from the hotkey.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>The key of <see cref="Name"/>.</summary>
    internal TextKey NameKey { get; }

    /// <summary>The chord's text in the settings; null while unassigned.</summary>
    internal string? Chord => _read(_page.Hotkeys);

    /// <summary>Reads the row anew.</summary>
    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        ClearCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The message goes.</summary>
    internal void ForgetMessage() => _message = null;

    /// <summary>Ends the key capture, if the row listens.</summary>
    internal void StopListening()
    {
        if (_listening is { } listening)
        {
            _listening = null;
            listening.Capture?.Dispose();
            Refresh();
        }
    }

    private void ToggleListening()
    {
        if (IsListening)
        {
            StopListening();
            return;
        }

        _page.Leave();
        _message = null;
        var listening = new Listening();
        _listening = listening;
        listening.Capture = _page.CaptureKeys(
            keystroke =>
            {
                // Keys posted before the capture ended still come after it.
                if (_listening == listening)
                {
                    OnKey(keystroke);
                }
            },
            () =>
            {
                if (_listening == listening)
                {
                    StopListening();
                }
            });
        Refresh();
    }

    private void OnKey(in Keystroke keystroke)
    {
        if (keystroke.Direction != KeyDirection.Down || keystroke.Kind.IsModifier())
        {
            return;
        }

        if (keystroke.Kind == KeyKind.Escape && (keystroke.Modifiers & ~ModifierState.CapsLock) == ModifierState.None)
        {
            _message = null;
            StopListening();
            return;
        }

        if (HotkeyBindings.TextOf(keystroke) is not { } chord)
        {
            _message = texts => texts[TextKey.HotkeyNotAllowed];
            Refresh();
            return;
        }

        _message = _page.ConflictOf(chord, this, out HotkeyAvailability availability);
        StopListening();
        if (_message is null)
        {
            _page.SaveHotkeys(hotkeys => _write(hotkeys, chord));
            _message = HotkeysPage.NoteOf(chord, availability);
        }

        Refresh();
    }

    private void Clear()
    {
        StopListening();
        _message = null;
        _page.SaveHotkeys(hotkeys => _write(hotkeys, null));
        Refresh();
    }

    /// <summary>One time the row listens, with its key capture.</summary>
    private sealed class Listening
    {
        internal IDisposable? Capture { get; set; }
    }
}
