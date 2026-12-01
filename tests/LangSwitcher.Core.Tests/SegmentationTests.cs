using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Segmentation (ARCHITECTURE §5.4 step 1, ADR-0003, ADR-0022, ticket 021): how a token reads in each layout, its
/// interpretation there. The keys at its start and at its end that type punctuation or symbols in the layout are
/// punctuation around the word; the keys between them are its core, inner apostrophes and hyphens included. An
/// ambiguous edge key reads as punctuation in one layout and as a letter of the word in another. Golden pairs at the
/// segmentation level: <c>ghbdtn? → привет,</c> and <c>lzre. → дякую</c>. Keys are typed on US unless a test says
/// otherwise; each reading is (punctuation before, core, punctuation after) rendered in the layout.
/// </summary>
public sealed class SegmentationTests
{
    [Fact]
    public void GhbdtnAndAQuestionMark_OnUs_AreTheCoreGhbdtn_AndATrailingQuestionMark() =>
        Assert.Equal((string.Empty, "ghbdtn", "?"), Read("ghbdtn?", Layouts.Us));

    [Fact]
    public void GhbdtnAndAQuestionMark_InRussian_AreTheCorePrivet_AndATrailingComma() =>
        Assert.Equal((string.Empty, "привет", ","), Read("ghbdtn?", Layouts.Russian));

    [Fact]
    public void LzreAndADot_InUkrainian_AreTheWordДякую_TheDotTypingЮ() =>
        Assert.Equal((string.Empty, "дякую", string.Empty), Read("lzre.", Layouts.Ukrainian));

    [Fact]
    public void LzreAndADot_OnUs_AreTheCoreLzre_AndATrailingDot() =>
        Assert.Equal((string.Empty, "lzre", "."), Read("lzre.", Layouts.Us));

    [Fact]
    public void AnInnerApostrophe_StaysInsideTheUkrainianWord()
    {
        // м'ята typed on US through the apostrophe key of Ukrainian (Enhanced), the key of US's backtick (snapshot 00020422).
        Keystroke[] keys = Typing.Keys(Layouts.UkrainianEnhanced, "м'ята");

        Assert.Equal("v`znf", Rendering.Render(keys, Layouts.Us.Map));
        Assert.Equal((string.Empty, "м'ята", string.Empty), Read(keys, Layouts.UkrainianEnhanced));
    }

    [Fact]
    public void AnApostropheAtTheEdge_IsPunctuation() =>
        Assert.Equal((string.Empty, "м", "'"), Read(Typing.Keys(Layouts.UkrainianEnhanced, "м'"), Layouts.UkrainianEnhanced));

    [Fact]
    public void AnInnerHyphen_StaysInsideTheWord() =>
        Assert.Equal((string.Empty, "кто-то", string.Empty), Read("rnj-nj", Layouts.Russian));

    [Fact]
    public void AnAmbiguousEdgeKey_IsALetterOfTheWordWhereItTypesOne_AndPunctuationElsewhere()
    {
        // ,ele is буду in Russian: the comma key types б there.
        Assert.Equal((",", "ele", string.Empty), Read(",ele", Layouts.Us));
        Assert.Equal((string.Empty, "буду", string.Empty), Read(",ele", Layouts.Russian));
    }

    [Fact]
    public void PunctuationAtBothEdges_IsSplitOff() =>
        Assert.Equal(("(", "привет", ")!"), Read("(ghbdtn)!", Layouts.Russian));

    [Fact]
    public void SymbolsArePunctuation()
    {
        // Shift+4 types $ on US, ; in Russian.
        Assert.Equal((string.Empty, "ghbdtn", "$"), Read("ghbdtn$", Layouts.Us));
        Assert.Equal((string.Empty, "привет", ";"), Read("ghbdtn$", Layouts.Russian));
    }

    [Fact]
    public void ADigitAtTheEdge_StaysInTheWord()
    {
        // The token filter then blocks the token for its digit (ADR-0022; decision of 2026-12-01).
        Assert.Equal((string.Empty, "ghbdtn1", string.Empty), Read("ghbdtn1", Layouts.Us));
        Assert.Equal((string.Empty, "привет1", string.Empty), Read("ghbdtn1", Layouts.Russian));
    }

    [Fact]
    public void ALetterOfAnyScript_StaysInTheWord()
    {
        // The backtick key types ё in Ukrainian, which the Ukrainian alphabet lacks: a letter all the same.
        Assert.Equal((string.Empty, "всё", string.Empty), Read("dc`", Layouts.Ukrainian));
    }

    [Fact]
    public void ATokenOfPunctuationOnly_HasAnEmptyCore() =>
        Assert.Equal(("?!", string.Empty, string.Empty), Read("?!", Layouts.Us));

    [Fact]
    public void AnEmptyToken_HasAnEmptyCore() =>
        Assert.Equal((string.Empty, string.Empty, string.Empty), Read(string.Empty, Layouts.Us));

    [Fact]
    public void AKeyTheLayoutDoesNotRender_LeavesNoInterpretation()
    {
        // US has no AltGr: with AltGr held, no key of the layout types anything.
        Keystroke[] keys = Typing.Keys(Layouts.Us, "ghbdtn");
        keys[^1] = keys[^1] with { Modifiers = ModifierState.AltGr };

        Assert.Null(Segmentation.Interpret(keys, Layouts.Us.Map));
    }

    [Fact]
    public void ADeadKey_LeavesNoInterpretation()
    {
        // What the token types is unknown: a dead key changes the next key (ADR-0003).
        var apostrophe = new ScanCode(0x28, IsExtended: false);
        var e = new ScanCode(0x12, IsExtended: false);
        var map = new LayoutMap(
        [
            new LayoutMapEntry(apostrophe, ModifierState.None, "'", IsDeadKey: true),
            new LayoutMapEntry(e, ModifierState.None, "e", IsDeadKey: false),
        ]);
        Keystroke[] keys =
        [
            new(e, KeyKind.Printable, ModifierState.None, KeyDirection.Down, 1),
            new(apostrophe, KeyKind.Printable, ModifierState.None, KeyDirection.Down, 2),
        ];

        Assert.Null(Segmentation.Interpret(keys, map));
    }

    /// <summary>How a text typed on US reads in a layout.</summary>
    private static (string Before, string Core, string After) Read(string typedOnUs, LayoutInfo layout) =>
        Read(Typing.Keys(Layouts.Us, typedOnUs), layout);

    /// <summary>How keys read in a layout: the punctuation before the word, its core and the punctuation after it, rendered there.</summary>
    private static (string Before, string Core, string After) Read(Keystroke[] keys, LayoutInfo layout)
    {
        Interpretation reading = Segmentation.Interpret(keys, layout.Map)
            ?? throw new InvalidOperationException($"The keys have no interpretation in {layout.Id}.");
        return (Render(keys[reading.Before]), Render(keys[reading.Core]), Render(keys[reading.After]));

        string Render(Keystroke[] part) =>
            Rendering.Render(part, layout.Map) ?? throw new InvalidOperationException($"The keys do not render in {layout.Id}.");
    }
}
