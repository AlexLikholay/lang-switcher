using CommunityToolkit.Mvvm.ComponentModel;
using LangSwitcher.App.Localization;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's correction page (ticket 093): the typo-correction mode with one line explaining each (ADR-0035),
/// the hint popup (ADR-0077), hide hint text, the retroactive pair rule (ADR-0006), undo with Backspace (ticket 106:
/// ADR-0050, ADR-0051, ADR-0053) and the two rules that record exceptions by themselves (ADR-0043),
/// all off by default but the mode, <c>hint</c>. The engine applies each change from its next input on.
/// </summary>
internal sealed class CorrectionPage : SettingsPage
{
    /// <summary>Creates the page.</summary>
    internal CorrectionPage(SettingsContext context)
        : base(context) => TypoModes =
        [
            new TypoModeChoice(TypoCorrectionMode.Off, TextKey.TypoModeOff, TextKey.TypoModeOffNote, this),
            new TypoModeChoice(TypoCorrectionMode.Hotkey, TextKey.TypoModeHotkey, TextKey.TypoModeHotkeyNote, this),
            new TypoModeChoice(TypoCorrectionMode.Hint, TextKey.TypoModeHint, TextKey.TypoModeHintNote, this),
            new TypoModeChoice(TypoCorrectionMode.Auto, TextKey.TypoModeAuto, TextKey.TypoModeAutoNote, this),
        ];

    /// <summary>The typo-correction modes, in the order of the cap (`off` &lt; `hotkey` &lt; `hint` &lt; `auto`).</summary>
    public IReadOnlyList<TypoModeChoice> TypoModes { get; }

    /// <summary>Whether a typo hint also shows in a window by the tray (ADR-0077).</summary>
    public bool HintPopup
    {
        get => Settings.HintPopup;
        set => Save(settings => settings with { HintPopup = value }, nameof(HintPopup));
    }

    /// <summary>Whether the tray and the hint popup hide a typo hint's words.</summary>
    public bool HideHintText
    {
        get => Settings.HideHintText;
        set => Save(settings => settings with { HideHintText = value }, nameof(HideHintText));
    }

    /// <summary>Whether the retroactive pair correction is on.</summary>
    public bool RetroactivePair
    {
        get => Settings.RetroactivePairCorrection;
        set => Save(settings => settings with { RetroactivePairCorrection = value }, nameof(RetroactivePair));
    }

    /// <summary>Whether the rule of undos is on.</summary>
    public bool AfterUndos
    {
        get => Settings.ExceptionRules.AfterUndos;
        set => Save(settings => settings with { ExceptionRules = settings.ExceptionRules with { AfterUndos = value } }, nameof(AfterUndos));
    }

    /// <summary>How many undos the rule of undos asks for: from 1 to <see cref="MaxUndos"/>, a number outside taken to the nearest.</summary>
    public int Undos
    {
        get => Settings.ExceptionRules.Undos;
        set
        {
            int undos = Math.Clamp(value, MinUndos, MaxUndos);
            Save(settings => settings with { ExceptionRules = settings.ExceptionRules with { Undos = undos } }, nameof(Undos));
        }
    }

    /// <summary>Whether the deletion rule is on.</summary>
    public bool AfterDeletion
    {
        get => Settings.ExceptionRules.AfterDeletion;
        set => Save(settings => settings with { ExceptionRules = settings.ExceptionRules with { AfterDeletion = value } }, nameof(AfterDeletion));
    }

    /// <summary>How long after a correction two Backspaces undo it, in seconds; a number out of range is taken to the nearest.</summary>
    public int UndoWindow
    {
        get => Settings.Undo.WindowSeconds;
        set
        {
            int seconds = Math.Clamp(value, UndoSettings.MinSeconds, UndoSettings.MaxSeconds);
            Save(settings => settings with { Undo = settings.Undo with { WindowSeconds = seconds } }, nameof(UndoWindow));
        }
    }

    /// <summary>Whether an undone word may be corrected again.</summary>
    public bool CorrectsUndone
    {
        get => Settings.Undo.CorrectsUndone;
        set => Save(settings => settings with { Undo = settings.Undo with { CorrectsUndone = value } }, nameof(CorrectsUndone));
    }

    /// <summary>Whether a third Backspace deletes the undone word.</summary>
    public bool DeletesUndone
    {
        get => Settings.Undo.DeletesUndone;
        set => Save(settings => settings with { Undo = settings.Undo with { DeletesUndone = value } }, nameof(DeletesUndone));
    }

    /// <summary>How long after an undo a third Backspace deletes the word, in seconds; a number out of range is taken to the nearest.</summary>
    public int DeletionWindow
    {
        get => Settings.Undo.DeletionWindowSeconds;
        set
        {
            int seconds = Math.Clamp(value, UndoSettings.MinSeconds, UndoSettings.MaxSeconds);
            Save(settings => settings with { Undo = settings.Undo with { DeletionWindowSeconds = seconds } }, nameof(DeletionWindow));
        }
    }

    /// <summary>The lengths of both windows, in seconds: the lists offer no other.</summary>
    public IReadOnlyList<int> WindowChoices { get; } =
        [.. Enumerable.Range(UndoSettings.MinSeconds, UndoSettings.MaxSeconds - UndoSettings.MinSeconds + 1)];

    /// <summary>The numbers of undos the rule may ask for, 1 to <see cref="MaxUndos"/>: the list offers no other.</summary>
    public IReadOnlyList<int> UndoChoices { get; } = [.. Enumerable.Range(MinUndos, MaxUndos)];

    /// <summary>The fewest undos the rule asks for.</summary>
    private const int MinUndos = 1;

    /// <summary>The most undos the rule asks for.</summary>
    private const int MaxUndos = ExceptionRuleSettings.MaxUndos;

    /// <summary>The header of <see cref="TypoModes"/>.</summary>
    public string TypoModeText => Texts[TextKey.SettingsTypoMode];

    /// <summary>The label of <see cref="HintPopup"/>.</summary>
    public string HintPopupText => Texts[TextKey.SettingsHintPopup];

    /// <summary>What <see cref="HintPopup"/> does.</summary>
    public string HintPopupNote => Texts[TextKey.SettingsHintPopupNote];

    /// <summary>The label of <see cref="HideHintText"/>.</summary>
    public string HideHintTextText => Texts[TextKey.SettingsHideHintText];

    /// <summary>What <see cref="HideHintText"/> does.</summary>
    public string HideHintTextNote => Texts[TextKey.SettingsHideHintTextNote];

    /// <summary>The label of <see cref="RetroactivePair"/>.</summary>
    public string RetroactivePairText => Texts[TextKey.SettingsRetroactivePair];

    /// <summary>What <see cref="RetroactivePair"/> does.</summary>
    public string RetroactivePairNote => Texts[TextKey.SettingsRetroactivePairNote];

    /// <summary>The header of undo with Backspace.</summary>
    public string UndoText => Texts[TextKey.SettingsUndo];

    /// <summary>The label of <see cref="UndoWindow"/>.</summary>
    public string UndoWindowText => Texts[TextKey.SettingsUndoWindow];

    /// <summary>What <see cref="UndoWindow"/> is.</summary>
    public string UndoWindowNote => Texts[TextKey.SettingsUndoWindowNote];

    /// <summary>The label of <see cref="CorrectsUndone"/>.</summary>
    public string CorrectsUndoneText => Texts[TextKey.SettingsCorrectsUndone];

    /// <summary>What <see cref="CorrectsUndone"/> does.</summary>
    public string CorrectsUndoneNote => Texts[TextKey.SettingsCorrectsUndoneNote];

    /// <summary>The label of <see cref="DeletesUndone"/>.</summary>
    public string DeletesUndoneText => Texts[TextKey.SettingsDeletesUndone];

    /// <summary>The label of <see cref="DeletionWindow"/>.</summary>
    public string DeletionWindowText => Texts[TextKey.SettingsDeletionWindow];

    /// <summary>What <see cref="DeletesUndone"/> does.</summary>
    public string DeletesUndoneNote => Texts[TextKey.SettingsDeletesUndoneNote];

    /// <summary>The header of the exception rules.</summary>
    public string ExceptionRulesText => Texts[TextKey.SettingsExceptionRules];

    /// <summary>The label of <see cref="AfterUndos"/>.</summary>
    public string AfterUndosText => Texts[TextKey.SettingsAfterUndos];

    /// <summary>The label of <see cref="Undos"/>.</summary>
    public string UndosText => Texts[TextKey.SettingsUndos];

    /// <summary>What <see cref="AfterUndos"/> does.</summary>
    public string AfterUndosNote => Texts[TextKey.SettingsAfterUndosNote];

    /// <summary>The label of <see cref="AfterDeletion"/>.</summary>
    public string AfterDeletionText => Texts[TextKey.SettingsAfterDeletion];

    /// <summary>What <see cref="AfterDeletion"/> does: the word must be selected whole (ADR-0043).</summary>
    public string AfterDeletionNote => Texts[TextKey.SettingsAfterDeletionNote];

    private protected override TextKey TitleKey => TextKey.SettingsPageCorrection;

    /// <inheritdoc/>
    internal override void Refresh()
    {
        foreach (TypoModeChoice mode in TypoModes)
        {
            mode.Refresh();
        }

        base.Refresh();
    }

    /// <summary>Chooses a typo-correction mode.</summary>
    internal void Choose(TypoCorrectionMode mode)
    {
        if (mode != Settings.TypoCorrection)
        {
            Context.Save(settings => settings with { TypoCorrection = mode });
        }

        foreach (TypoModeChoice choice in TypoModes)
        {
            choice.Refresh();
        }
    }

    /// <summary>The mode chosen now.</summary>
    internal TypoCorrectionMode Mode => Settings.TypoCorrection;

    /// <summary>A text in the UI language.</summary>
    internal string TextOf(TextKey key) => Texts[key];
}

/// <summary>A typo-correction mode as a radio button with its line (ticket 093).</summary>
internal sealed class TypoModeChoice(TypoCorrectionMode value, TextKey text, TextKey note, CorrectionPage page) : ObservableObject
{
    /// <summary>The mode.</summary>
    public TypoCorrectionMode Value => value;

    /// <summary>The mode's name.</summary>
    public string Text => page.TextOf(text);

    /// <summary>One line explaining it.</summary>
    public string Note => page.TextOf(note);

    /// <summary>Whether it is the mode; choosing it saves it, and a mode is never unchosen but by choosing another.</summary>
    public bool IsSelected
    {
        get => page.Mode == value;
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

    /// <summary>Reads the choice anew.</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}
