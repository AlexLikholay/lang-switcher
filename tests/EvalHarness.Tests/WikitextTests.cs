namespace EvalHarness.Tests;

/// <summary>The prose paragraphs of wikitext (ticket 051): markup goes, and a paragraph that keeps any is dropped.</summary>
public sealed class WikitextTests
{
    [Fact]
    public void Paragraphs_AreTheProseLines_WithLinksAsTheirText_AndFormattingGone()
    {
        const string text = """
            {{Infobox city
            | name = Kyiv
            | population = {{formatnum:2952301}}
            }}
            '''Kyiv''' is the [[capital city|capital]] and most populous city of [[Ukraine]], on the ''[[Dnieper]]'' river.<ref name="a">{{cite web|url=x}}</ref>
            It is a centre of education.<ref>Source.</ref>

            == History ==
            [[File:Kyiv.jpg|thumb|The [[city]] in 2020]]
            The city was founded<!-- disputed --> in the 5th century, according to [https://example.org legend] and records.
            * a list item that is no prose at all here
            # a numbered item that is no prose either
            : an indented line that is no prose either
            {| class="wikitable"
            | cell one || cell two of the table here
            |}
            [[Category:Cities in Ukraine]]
            [[uk:Київ]]
            """;

        Assert.Equal(
            [
                "Kyiv is the capital and most populous city of Ukraine, on the Dnieper river. It is a centre of education.",
                "The city was founded in the 5th century, according to legend and records.",
            ],
            Wikitext.Paragraphs(text));
    }

    [Fact]
    public void Paragraphs_DropTemplatesInsideTheText_AndTheEmptyBracketsTheyLeave()
    {
        const string text = "Москва ({{lang-en|Moscow}}) — столица России, город {{nobr|федерального значения}} и центр области.";

        Assert.Equal(["Москва — столица России, город и центр области."], Wikitext.Paragraphs(text));
    }

    [Theory]
    [InlineData("A paragraph with a leftover <ref name=\"x\"> tag that is never closed in it.")]
    [InlineData("A paragraph whose {{template is never closed in the text of the article.")]
    [InlineData("A paragraph with a bare https://example.org link in the middle of it.")]
    [InlineData("A paragraph with __NOTOC__ and enough words to count as one here.")]
    [InlineData("Too short to be prose.")] // fewer than six tokens: a caption or a fragment
    public void Paragraphs_DropAParagraphThatKeepsMarkup_OrIsTooShort(string text) =>
        Assert.Empty(Wikitext.Paragraphs(text));

    [Fact]
    public void Paragraphs_DecodeEntities_AndTurnLineBreakTagsIntoSpaces() =>
        Assert.Equal(
            ["Fish & chips are sold here on every day of the week."],
            Wikitext.Paragraphs("Fish &amp; chips are sold<br/>here on every day&nbsp;of the week."));

    [Fact]
    public void Paragraphs_KeepNestedLinksInACaption_OutOfTheText() =>
        Assert.Equal(
            ["Lviv lies in the west of the country, near the border with Poland."],
            Wikitext.Paragraphs("[[Файл:Lviv.jpg|міні|[[Ратуша]] у [[Львів|Львові]]]]Lviv lies in the west of the country, near the border with [[Poland]]."));
}
