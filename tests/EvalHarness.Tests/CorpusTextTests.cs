namespace EvalHarness.Tests;

/// <summary>The normalisation of corpus text (ticket 051).</summary>
public sealed class CorpusTextTests
{
    [Theory]
    [InlineData("  a \t b c d e  ", "a b c d e")] // white space of any kind: one space, trimmed
    [InlineData("«Ёлка» „ялинка“ “tree” ″x″", "\"Ёлка\" \"ялинка\" \"tree\" \"x\"")] // quotation marks the layouts lack: "
    [InlineData("don’t ‘a’ мʼята ‚b‛ 5′", "don't 'a' м'ята 'b' 5'")] // apostrophes and single quotes: '
    [InlineData("a — b – c ‒ d ― e − f ‐g‑h", "a - b - c - d - e - f -g-h")] // dashes, the minus and hyphens: -
    [InlineData("и т. д…", "и т. д...")] // the ellipsis: three full stops
    [InlineData("сло́во вода̀ мо́ре", "слово вода море")] // stress marks of Russian and Ukrainian dictionaries go
    [InlineData("пе­ре​нос‌‍⁠﻿", "перенос")] // soft hyphens and zero-width characters go
    [InlineData("й ё ї", "й ё ї")] // composed (NFC): the layouts type й, ё, ї as one character
    [InlineData("naïve café № 5 ₽", "naïve café № 5 ₽")] // what keeps its meaning only as it is stays; the harness skips it
    [InlineData(" \t ", "")]
    public void Normalize_ReplacesWhatTheLayoutsCannotType_WhereTheTextKeepsItsMeaning(string text, string normalized) =>
        Assert.Equal(normalized, CorpusText.Normalize(text));
}
