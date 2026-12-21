using CommunityToolkit.Mvvm.ComponentModel;
using LangSwitcher.App.Localization;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's correction page (ticket 093): the typo-correction mode with one line explaining each (ADR-0035),
/// hide hint text, the retroactive pair rule (ADR-0006) and the two rules that record exceptions by themselves (ADR-0043),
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

    /// <summary>Whether the tray hides a typo hint's words.</summary>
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

    /// <summary>The numbers of undos the rule may ask for, 1 to <see cref="MaxUndos"/>: the list offers no other.</summary>
    public IReadOnlyList<int> UndoChoices { get; } = [.. Enumerable.Range(MinUndos, MaxUndos)];

    /// <summary>The fewest undos the rule asks for.</summary>
    private const int MinUndos = 1;

    /// <summary>The most undos the rule asks for.</summary>
    private const int MaxUndos = ExceptionRuleSettings.MaxUndos;

    /// <summary>The header of <see cref="TypoModes"/>.</summary>
    public string TypoModeText => Texts[TextKey.SettingsTypoMode];

    /// <summary>The label of <see cref="HideHintText"/>.</summary>
    public string HideHintTextText => Texts[TextKey.SettingsHideHintText];

    /// <summary>What <see cref="HideHintText"/> does.</summary>
    public string HideHintTextNote => Texts[TextKey.SettingsHideHintTextNote];

    /// <summary>The label of <see cref="RetroactivePair"/>.</summary>
    public string RetroactivePairText => Texts[TextKey.SettingsRetroactivePair];

    /// <summary>What <see cref="RetroactivePair"/> does.</summary>
    public string RetroactivePairNote => Texts[TextKey.SettingsRetroactivePairNote];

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
