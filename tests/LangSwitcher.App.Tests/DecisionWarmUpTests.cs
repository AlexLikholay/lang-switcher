using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App.Tests;

/// <summary>
/// The warm-up of the decision path (ticket 075's note, decision of the user, 2026-12-17): a throwaway engine decides words
/// typed in another layout on the real lexicons, touching nothing outside, and a fault is counted, never thrown.
/// </summary>
public sealed class DecisionWarmUpTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly RecordingSink _diagnostics = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void ItDecides_WithTheLexicons_AndReportsNothing()
    {
        IReadOnlyList<LayoutInfo> installed = UsAndRussian();
        FixturePacks.WriteEnglishAndRussian(_directory.Path);
        using LanguagePacks.PackLexiconProvider packs = AppData.LoadPacks(_directory.Path, ["en", "ru"], _diagnostics);
        var lexicons = new CountingLexicons(packs);

        bool ran = DecisionWarmUp.Run(
            lexicons, AppData.LoadThresholds(AppOptions.Default.ThresholdsFile, _diagnostics), new HashSet<string>(["en", "ru"]), installed, EngineSettings.Default, _diagnostics);

        Assert.True(ran);
        Assert.True(lexicons.Lookups > 0, "The warm-up looked nothing up.");
        Assert.Equal(0, _diagnostics.CountOf(AppDiagnostic.WarmUpFailed));
    }

    [Fact]
    public void TheTokens_AreTheWordsOfTheEnabledLanguages_TypedInAnotherLayout()
    {
        IReadOnlyList<LayoutInfo> installed = UsAndRussian();
        LayoutInfo us = installed.First(layout => layout.Language == "en");
        LayoutInfo russian = installed.First(layout => layout.Language == "ru");

        List<(LayoutId Current, ScanCode[] Keys)> tokens = DecisionWarmUp.Tokens(installed, new HashSet<string>(["en", "ru"]));

        Assert.Equal([russian.Id, us.Id], tokens.Select(token => token.Current));
        Assert.Equal("hello", string.Concat(tokens[0].Keys.Select(key => us.Map.Lookup(key, ModifierState.None)!.Value.Text)));
        Assert.Equal("привет", string.Concat(tokens[1].Keys.Select(key => russian.Map.Lookup(key, ModifierState.None)!.Value.Text)));
    }

    [Fact]
    public void AFault_IsCounted_NotThrown()
    {
        bool ran = DecisionWarmUp.Run(
            new ThrowingLexicons(), Thresholds.Unavailable, new HashSet<string>(["en", "ru"]), UsAndRussian(), EngineSettings.Default, _diagnostics);

        Assert.True(ran);
        Assert.Equal(0, _diagnostics.CountOf(AppDiagnostic.WarmUpFailed));
    }

    [Fact]
    public void SettingsTheEngineRefuses_AreAFault_CountedNotThrown()
    {
        bool ran = DecisionWarmUp.Run(
            new ThrowingLexicons(),
            Thresholds.Unavailable,
            new HashSet<string>(["en"]),
            UsAndRussian(),
            EngineSettings.Default with { DoubleTapInterval = TimeSpan.Zero },
            _diagnostics);

        Assert.False(ran);
        Assert.Equal(1, _diagnostics.CountOf(AppDiagnostic.WarmUpFailed));
    }

    /// <summary>US and the session's Russian layout, as the layout service builds their maps.</summary>
    private static IReadOnlyList<LayoutInfo> UsAndRussian()
    {
        using var layouts = new WindowsLayoutService();
        LayoutInfo? us = layouts.Installed.FirstOrDefault(layout => layout.Id == new LayoutId("00000409"));
        LayoutInfo? russian = layouts.Installed.FirstOrDefault(layout => layout.Language == "ru");
        Assert.SkipWhen(us is null || russian is null, "The session has no US or no Russian layout.");
        return [us!, russian!];
    }

    private sealed class CountingLexicons(ILexiconProvider inner) : ILexiconProvider
    {
        private int _lookups;

        internal int Lookups => Volatile.Read(ref _lookups);

        public ILanguageInfo? LanguageInfoFor(string language) => inner.LanguageInfoFor(language);

        public ILexicon? LexiconFor(string language)
        {
            _ = Interlocked.Increment(ref _lookups);
            return inner.LexiconFor(language);
        }

        public ICharModel? CharModelFor(string language) => inner.CharModelFor(language);
    }

    /// <summary>Every lookup throws: the engine counts each fault and goes on (fail-open per input, ticket 026).</summary>
    private sealed class ThrowingLexicons : ILexiconProvider
    {
        public ILanguageInfo? LanguageInfoFor(string language) => throw new InvalidOperationException("Test fault.");

        public ILexicon? LexiconFor(string language) => throw new InvalidOperationException("Test fault.");

        public ICharModel? CharModelFor(string language) => throw new InvalidOperationException("Test fault.");
    }
}
