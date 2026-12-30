using LangSwitcher.App.Localization;
using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's page of the user lexicon (ADR-0013, ticket 096): the entries the user added and, on their own, the
/// ones implicit learning did, each with its removal, and a line that adds a word. The engine reads the store, so a change
/// holds at once. The page reads the store when it is shown, as entries also come from the tray, a hotkey and the engine.
/// </summary>
internal sealed class DictionaryPage : SettingsPage
{
    /// <summary>Creates the page.</summary>
    internal DictionaryPage(SettingsContext context)
        : base(context)
    {
        Entry = new EntryInput(context, TextKey.EntryWord, () => WordLanguages(context), Add);
        Manual = new UserDataList(() => RowsOf(UserLexiconSource.Manual), () => Texts[TextKey.DictionaryManualEmpty]);
        Learned = new UserDataList(() => RowsOf(UserLexiconSource.Learned), () => Texts[TextKey.DictionaryLearnedEmpty]);
    }

    /// <summary>The line that adds a word.</summary>
    public EntryInput Entry { get; }

    /// <summary>The entries the user added.</summary>
    public UserDataList Manual { get; }

    /// <summary>The entries implicit learning added.</summary>
    public UserDataList Learned { get; }

    /// <summary>What the words do.</summary>
    public string NoteText => Texts[TextKey.DictionaryNote];

    /// <summary>The header of <see cref="Entry"/>.</summary>
    public string AddHeaderText => Texts[TextKey.DictionaryAddHeader];

    /// <summary>The header of <see cref="Manual"/>.</summary>
    public string ManualText => Texts[TextKey.DictionaryManual];

    /// <summary>The header of <see cref="Learned"/>.</summary>
    public string LearnedText => Texts[TextKey.DictionaryLearned];

    /// <summary>How the entries of <see cref="Learned"/> come to be.</summary>
    public string LearnedNote => Texts[TextKey.DictionaryLearnedNote];

    private protected override TextKey TitleKey => TextKey.SettingsPageDictionary;

    /// <summary>The languages the app can work with, whose words and keys the lists take: those with an installed layout and a pack, in Windows' order.</summary>
    internal static IEnumerable<string> UsableLanguages(SettingsContext context) =>
        context.Host.InstalledLanguages.Intersect(context.Host.PackLanguages, StringComparer.Ordinal);

    /// <summary>The languages a word may be of: the usable ones, the enabled first, in the user's order.</summary>
    internal static IEnumerable<string> WordLanguages(SettingsContext context) =>
        context.Settings.EnabledLanguages.Intersect(UsableLanguages(context), StringComparer.Ordinal).Union(UsableLanguages(context), StringComparer.Ordinal);

    /// <inheritdoc/>
    internal override void Refresh()
    {
        Entry.Refresh();
        ReadStore();
        base.Refresh();
    }

    /// <inheritdoc/>
    internal override void Enter() => ReadStore();

    private Func<UiTexts, string>? Add(EntryInput entry)
    {
        if (entry.FindWord(out string word) is { } refusal)
        {
            return refusal;
        }

        string language = entry.Language!.Code;
        if (Context.Host.UserStore.ContainsWord(language, word))
        {
            return texts => texts.Format(TextKey.EntryListed, word);
        }

        Context.Host.UserStore.AddWord(language, word, UserLexiconSource.Manual);
        ReadStore();
        return null;
    }

    private IEnumerable<UserDataRow> RowsOf(UserLexiconSource source) =>
        Context.Host.UserStore.Words(source).Select(entry => new UserDataRow(entry, entry.Word, GeneralPage.OwnName(entry.Language), Texts[TextKey.EntryRemove], () =>
        {
            _ = Context.Host.UserStore.RemoveWord(entry.Language, entry.Word);
            ReadStore();
        }));

    private void ReadStore()
    {
        Manual.Refresh();
        Learned.Refresh();
    }
}
