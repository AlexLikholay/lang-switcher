using LangSwitcher.Core;

namespace LangSwitcher.E2E.Tests;

/// <summary>Fault injection (ticket 015): a lexicon provider whose every lookup throws, so the first decision ends the engine's run.</summary>
internal sealed class ThrowingLexicons : ILexiconProvider
{
    public ILanguageInfo? LanguageInfoFor(string language) => throw Fault();

    public ILexicon? LexiconFor(string language) => throw Fault();

    public ICharModel? CharModelFor(string language) => throw Fault();

    private static InvalidOperationException Fault() => new("A fault injected by the test (ticket 015).");
}
