using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;
using LangSwitcher.Core;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The line above a list of the user's records that adds one (ticket 096): a text, its language, for an exception a second
/// language, and why the text was refused. Holds typed content only while the window is open.
/// </summary>
internal sealed class EntryInput : ObservableObject
{
    private readonly SettingsContext _context;
    private readonly TextKey _placeholder;
    private readonly Func<IEnumerable<string>> _languages;
    private readonly Func<EntryInput, Func<UiTexts, string>?> _add;
    private Func<UiTexts, string>? _message;

    /// <summary>Creates the line.</summary>
    /// <param name="context">What the pages share.</param>
    /// <param name="placeholder">What stands in place of the text while it is empty.</param>
    /// <param name="languages">The languages to choose from.</param>
    /// <param name="add">Adds the record; why it was refused, or null once it is there.</param>
    internal EntryInput(SettingsContext context, TextKey placeholder, Func<IEnumerable<string>> languages, Func<EntryInput, Func<UiTexts, string>?> add)
    {
        (_context, _placeholder, _languages, _add) = (context, placeholder, languages, add);
        AddCommand = new RelayCommand(Add, () => Languages.Count > 0);
        ReadLanguages();
    }

    /// <summary>The text, as the user writes it.</summary>
    public string Text
    {
        get;
        set
        {
            if (SetProperty(ref field, value ?? string.Empty))
            {
                Say(null);
            }
        }
    } = string.Empty;

    /// <summary>The languages to choose from.</summary>
    public IReadOnlyList<LanguageChoice> Languages { get; private set; } = [];

    /// <summary>The text's language, an exception's source language. A list taken off the window clears its selection, which changes nothing.</summary>
    public LanguageChoice? Language
    {
        get;
        set
        {
            if (value is not null && SetProperty(ref field, value))
            {
                Say(null);
            }
        }
    }

    /// <summary>An exception's target language.</summary>
    public LanguageChoice? Target
    {
        get;
        set
        {
            if (value is not null && SetProperty(ref field, value))
            {
                Say(null);
            }
        }
    }

    /// <summary>Why the text was refused; empty where it was not.</summary>
    public string Message => _message?.Invoke(_context.Texts) ?? string.Empty;

    /// <summary>In place of <see cref="Text"/> while it is empty.</summary>
    public string PlaceholderText => _context.Texts[_placeholder];

    /// <summary>The caption of <see cref="AddCommand"/>.</summary>
    public string AddText => _context.Texts[TextKey.EntryAdd];

    /// <summary>Adds the record.</summary>
    public IRelayCommand AddCommand { get; }

    /// <summary>Reads the languages and the texts anew.</summary>
    internal void Refresh()
    {
        ReadLanguages();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>The word of the text, by the rules of a word addition (ADR-0073), where it can be of the language.</summary>
    /// <returns>Null with a word, else why it was refused.</returns>
    internal Func<UiTexts, string>? FindWord(out string word)
    {
        if (SelectedWord.Find(Text, out word) is not null)
        {
            return texts => texts[TextKey.EntryNoWord];
        }

        LanguageChoice language = Language!;
        string found = word;
        return _context.Host.LanguageInfoFor(language.Code) is { } facts && !SelectedWord.Fits(word, facts)
            ? texts => texts.Format(TextKey.EntryOtherLetters, found, language.Name)
            : null;
    }

    private void Add()
    {
        if (_add(this) is { } refusal)
        {
            Say(refusal);
            return;
        }

        Text = string.Empty;
    }

    private void ReadLanguages()
    {
        LanguageChoice[] languages = [.. _languages().Select(code => new LanguageChoice(code, GeneralPage.OwnName(code)))];
        if (!languages.SequenceEqual(Languages))
        {
            Languages = languages;
            OnPropertyChanged(nameof(Languages));
            AddCommand.NotifyCanExecuteChanged();
        }

        if (languages.Length == 0)
        {
            return;
        }

        Language = languages.Contains(Language) ? Language : languages[0];
        Target = languages.Contains(Target) ? Target : languages[Math.Min(1, languages.Length - 1)];
    }

    private void Say(Func<UiTexts, string>? message)
    {
        _message = message;
        OnPropertyChanged(nameof(Message));
    }
}

/// <summary>A language as a list shows it.</summary>
/// <param name="Code">Its code (BCP-47).</param>
/// <param name="Name">Its name, in that language.</param>
internal sealed record LanguageChoice(string Code, string Name);
