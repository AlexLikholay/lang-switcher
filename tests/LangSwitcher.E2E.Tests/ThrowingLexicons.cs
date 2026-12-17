using LangSwitcher.Core;

namespace LangSwitcher.E2E.Tests;

/// <summary>Fault injection (tickets 015, 026, 090): a lexicon provider whose every lookup throws, so every decision that reads it faults.</summary>
internal sealed class ThrowingLexicons : ILexiconProvider
{
    public ILanguageInfo? LanguageInfoFor(string language) => throw Fault();

    public ILexicon? LexiconFor(string language) => throw Fault();

    public ICharModel? CharModelFor(string language) => throw Fault();

    private static InvalidOperationException Fault() => new("A fault injected by the test (tickets 015, 026, 090).");
}
