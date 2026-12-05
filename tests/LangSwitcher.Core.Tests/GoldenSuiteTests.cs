using LangSwitcher.Core.Tests.Golden;
using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The golden suite (ticket 032; ARCHITECTURE §11.1, §11.3; ADR-0015, ADR-0023): every golden pair and forbidden case of
/// <c>tests/golden/golden-pairs.tsv</c> through the full engine on the fake platform, with the fixture lexicon of
/// <c>tests/golden/lexicon.tsv</c> and the layout-map snapshots; and what the suite must cover.
/// </summary>
public sealed class GoldenSuiteTests
{
    /// <summary>The ids of the cases the ticket names.</summary>
    private static readonly string[] _required =
    [
        "en-ru/ghbdtn", "ru-en/ruddshch", "en-uk/ghbdsn", "en-uk/lzre.", "en-ru/k.,k.",
        "forbidden/ns", "forbidden/yf", "forbidden/b", "forbidden/hello", "forbidden/her", "forbidden/user_id",
        "forbidden/c-temp-backslash-key", "forbidden/c-temp-iso-key", "forbidden/password-field", "forbidden/unknown-field",
        "forbidden/keepassxc", "forbidden/ghbdsn-session-start",
    ];

    /// <summary>The id of every case, for the theory.</summary>
    public static TheoryData<string> Cases => [.. GoldenCase.All.Select(golden => golden.Id)];

    [Theory]
    [MemberData(nameof(Cases))]
    public void TheCase_EndsAsExpected(string id)
    {
        GoldenCase golden = GoldenCase.All.Single(candidate => candidate.Id == id);

        GoldenOutcome actual = GoldenRunner.Run(golden, GoldenFixture.Data);

        if (actual != golden.Expected)
        {
            Assert.Fail(GoldenRunner.FailureMessage(golden, actual));
        }
    }

    [Fact]
    public void TheSuite_HasAtLeast60Cases()
    {
        Assert.True(GoldenCase.All.Count >= 60, $"The suite has {GoldenCase.All.Count} cases.");
    }

    [Fact]
    public void EveryCase_UsesLayoutsAndAnActionTheRunnerKnows()
    {
        Assert.All(GoldenCase.All, golden => GoldenRunner.Validate(golden));
    }

    [Fact]
    public void EveryNoActionReason_IsTheReasonOfACase()
    {
        HashSet<string> reasons = [.. GoldenCase.All.Select(golden => golden.Expected.Reason)];

        Assert.All(Enum.GetValues<NoActionReason>(), reason => Assert.Contains($"NoAction({reason})", reasons));
    }

    [Fact]
    public void EveryConversionDirection_IsCoveredByACorrection()
    {
        HashSet<string> directions = [.. GoldenCase.All
            .Where(golden => golden.Expected.Reason == "Applied")
            .Select(golden => (From: Layouts.ById[golden.Layout].Language, To: Layouts.ById[golden.Expected.Layout].Language))
            .Where(direction => direction.From != direction.To)
            .Select(direction => $"{direction.From}→{direction.To}")];

        Assert.Subset(directions, new HashSet<string>(["en→ru", "en→uk", "ru→en", "uk→en", "ru→uk", "uk→ru"]));
    }

    [Fact]
    public void TheCasesTheTicketNames_AreIncluded()
    {
        HashSet<string> ids = [.. GoldenCase.All.Select(golden => golden.Id)];

        Assert.All(_required, id => Assert.Contains(id, ids));
    }

    [Fact]
    public void AFailingCase_ReportsItsId_AndTheExpectedAndActualOutcome()
    {
        GoldenCase golden = GoldenCase.All.Single(candidate => candidate.Id == "forbidden/hello");

        string message = GoldenRunner.FailureMessage(golden, new GoldenOutcome("руддщ ", "00000419", "Applied"));

        Assert.Equal(
            $"""
            Golden case forbidden/hello (golden-pairs.tsv, line {golden.Line}):
              expected: text "hello␣", layout 00000409, reason NoAction(Veto)
              actual:   text "руддщ␣", layout 00000419, reason Applied
            """.ReplaceLineEndings("\n"),
            message.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("id\ttyped\tlayout\tsetup\taction\texpected\texpected_layout", "the header")]
    [InlineData(GoldenCase.Header + "\na\tb\tc\t-\tspace\tb\tc", "8 non-empty columns")]
    [InlineData(GoldenCase.Header + "\na\tb\tc\t-\tspace\tb\tc\t-\na\tb\tc\t-\tspace\tb\tc\t-", "not unique")]
    [InlineData(GoldenCase.Header + "\na\tb\tc\tcolour=red\tspace\tb\tc\t-", "unknown setup key")]
    [InlineData(GoldenCase.Header + "\na\tb\tc\tpaused;paused\tspace\tb\tc\t-", "given twice")]
    public void AFileThatIsNotWellFormed_IsRejected_NamingTheLine(string file, string problem)
    {
        FormatException e = Assert.Throws<FormatException>(() => GoldenCase.Parse(file.Split('\n')));

        Assert.StartsWith("Line ", e.Message, StringComparison.Ordinal);
        Assert.Contains(problem, e.Message, StringComparison.Ordinal);
    }
}
