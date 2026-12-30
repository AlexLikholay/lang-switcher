using LangSwitcher.App.Localization;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's page of the exceptions and the typo exceptions (ADR-0013, ADR-0035; ticket 096), each list with where
/// a record comes from, its removal and a line that adds one. An exception is shown as the text its keys type in the layouts of
/// its two languages; a typo exception's word can be added to the user lexicon. The page reads the store when it is shown.
/// </summary>
internal sealed class ExceptionsPage : SettingsPage
{
    /// <summary>Creates the page.</summary>
    internal ExceptionsPage(SettingsContext context)
        : base(context)
    {
        LayoutEntry = new EntryInput(context, TextKey.ExceptionsTyped, () => DictionaryPage.UsableLanguages(context), AddException);
        Layout = new UserDataList(() => Store.Exceptions().Select(RowOf), () => Texts[TextKey.ExceptionsLayoutEmpty]);
        TypoEntry = new EntryInput(context, TextKey.EntryWord, () => DictionaryPage.WordLanguages(context), AddTypoException);
        Typos = new UserDataList(() => Store.TypoExceptions().Select(RowOf), () => Texts[TextKey.ExceptionsLayoutEmpty]);
    }

    /// <summary>The line that adds an exception.</summary>
    public EntryInput LayoutEntry { get; }

    /// <summary>The exceptions.</summary>
    public UserDataList Layout { get; }

    /// <summary>The line that adds a typo exception.</summary>
    public EntryInput TypoEntry { get; }

    /// <summary>The typo exceptions.</summary>
    public UserDataList Typos { get; }

    /// <summary>The header of <see cref="Layout"/>.</summary>
    public string LayoutText => Texts[TextKey.ExceptionsLayoutHeader];

    /// <summary>What an exception does.</summary>
    public string LayoutNote => Texts[TextKey.ExceptionsLayoutNote];

    /// <summary>The label of an exception's source language.</summary>
    public string FromText => Texts[TextKey.ExceptionsFrom];

    /// <summary>The label of an exception's target language.</summary>
    public string ToText => Texts[TextKey.ExceptionsTo];

    /// <summary>The header of <see cref="Typos"/>.</summary>
    public string TyposText => Texts[TextKey.ExceptionsTypoHeader];

    /// <summary>What a typo exception does.</summary>
    public string TyposNote => Texts[TextKey.ExceptionsTypoNote];

    private protected override TextKey TitleKey => TextKey.SettingsPageExceptions;

    private SqliteUserStore Store => Context.Host.UserStore;

    /// <inheritdoc/>
    internal override void Refresh()
    {
        LayoutEntry.Refresh();
        TypoEntry.Refresh();
        ReadStore();
        base.Refresh();
    }

    /// <inheritdoc/>
    internal override void Enter() => ReadStore();

    /// <summary>What an exception's keys type in the layout of its source language; null without such a layout.</summary>
    internal static string? TypedTextOf(UserException exception, IReadOnlyList<LayoutInfo> layouts) => TextIn(exception, exception.FromLanguage, layouts);

    private static string? TextIn(UserException exception, string language, IReadOnlyList<LayoutInfo> layouts) =>
        LayoutOf(language, layouts) is { } layout ? ExceptionText.Render(exception.Keys, layout.Map) : null;

    private static LayoutInfo? LayoutOf(string language, IReadOnlyList<LayoutInfo> layouts) => layouts.FirstOrDefault(layout => layout.Language == language);

    private Func<UiTexts, string>? AddException(EntryInput entry)
    {
        string text = entry.Text.Trim();
        LanguageChoice from = entry.Language!, to = entry.Target!;
        if (text.Length is 0 or > SelectedWord.MaxLength || text.Any(char.IsWhiteSpace))
        {
            return texts => texts[TextKey.ExceptionsNoKeys];
        }

        if (from == to)
        {
            return texts => texts[TextKey.ExceptionsSameLanguage];
        }

        if (LayoutOf(from.Code, Context.Host.Layouts) is not { } layout || ExceptionText.KeysOf(text, layout.Map) is not { } keys)
        {
            return texts => texts.Format(TextKey.ExceptionsNotTyped, text, from.Name);
        }

        if (Store.HasException(keys, from.Code, to.Code))
        {
            return texts => texts.Format(TextKey.EntryListed, text);
        }

        Store.AddException(keys, from.Code, to.Code, ExceptionSource.Manual);
        ReadStore();
        return null;
    }

    private Func<UiTexts, string>? AddTypoException(EntryInput entry)
    {
        if (entry.FindWord(out string word) is { } refusal)
        {
            return refusal;
        }

        string language = entry.Language!.Code;
        if (Store.HasTypoException(language, word))
        {
            return texts => texts.Format(TextKey.EntryListed, word);
        }

        Store.AddTypoException(language, word, TypoExceptionSource.Manual);
        ReadStore();
        return null;
    }

    private UserDataRow RowOf(UserException exception)
    {
        IReadOnlyList<LayoutInfo> layouts = Context.Host.Layouts;
        string? typed = TypedTextOf(exception, layouts);
        string? converted = TextIn(exception, exception.ToLanguage, layouts);
        string text = typed is null ? Texts.Format(TextKey.ExceptionsNoLayout, exception.Keys.Count) : converted is null || converted == typed ? typed : $"{typed} → {converted}";
        string source = Texts[exception.Source == ExceptionSource.Undo ? TextKey.SourceUndo : TextKey.SourceManual];
        string details = $"{GeneralPage.OwnName(exception.FromLanguage)} → {GeneralPage.OwnName(exception.ToLanguage)} · {source}";
        return new UserDataRow(exception, text, details, Texts[TextKey.EntryRemove], () =>
        {
            _ = Store.RemoveException(exception);
            ReadStore();
        });
    }

    private UserDataRow RowOf(UserTypoException exception)
    {
        string source = Texts[exception.Source switch
        {
            TypoExceptionSource.Undo => TextKey.SourceUndo,
            TypoExceptionSource.Ignored => TextKey.SourceIgnored,
            _ => TextKey.SourceManual,
        }];
        bool isWord = Store.ContainsWord(exception.Language, exception.Word);
        return new UserDataRow(
            exception,
            exception.Word,
            $"{GeneralPage.OwnName(exception.Language)} · {source}",
            Texts[TextKey.EntryRemove],
            () =>
            {
                _ = Store.RemoveTypoException(exception.Language, exception.Word);
                ReadStore();
            },
            isWord ? null : Texts[TextKey.ExceptionsToWords],
            isWord ? null : () =>
            {
                Store.AddWord(exception.Language, exception.Word, UserLexiconSource.Manual);
                ReadStore();
            });
    }

    private void ReadStore()
    {
        Layout.Refresh();
        Typos.Refresh();
    }
}
