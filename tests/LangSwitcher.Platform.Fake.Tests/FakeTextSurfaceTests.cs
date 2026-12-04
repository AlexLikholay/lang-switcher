using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake.Tests.TestSupport;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>The text surface (ticket 020): keys typed under a layout, replacement plans, caret, selection, autocorrect.</summary>
public sealed class FakeTextSurfaceTests
{
    private static readonly ScanCode _q = new(0x10, IsExtended: false);

    [Fact]
    public void Apply_TurnsGhbdtnIntoPrivetAndASpace()
    {
        var surface = new FakeTextSurface("ghbdtn");

        surface.Apply(new ReplacementPlan(6, "привет", BoundaryKind.Space, Snapshots.Russian.Id, "ghbdtn"));

        Assert.Equal("привет ", surface.Text);
        Assert.Equal(7, surface.Caret);
    }

    [Theory]
    [InlineData(BoundaryKind.Enter, "привет\n")]
    [InlineData(BoundaryKind.Tab, "привет\t")]
    [InlineData(BoundaryKind.None, "привет")]
    public void Apply_ReEmitsTheBoundaryKey(BoundaryKind boundary, string expected)
    {
        var surface = new FakeTextSurface("ghbdtn");

        surface.Apply(new ReplacementPlan(6, "привет", boundary, targetLayout: null, "ghbdtn"));

        Assert.Equal(expected, surface.Text);
    }

    [Fact]
    public void Apply_DeletesBeforeTheCaret_AndKeepsTheTextAfterIt()
    {
        var surface = new FakeTextSurface("a ghbdtn b");
        surface.Select(8, 0);

        surface.Apply(new ReplacementPlan(6, "привет", BoundaryKind.None, targetLayout: null, "ghbdtn"));

        Assert.Equal("a привет b", surface.Text);
        Assert.Equal(8, surface.Caret);
    }

    [Fact]
    public void Apply_TypesOverTheSelection()
    {
        var surface = new FakeTextSurface("a ghbdtn vbh b");
        surface.Select(2, 10);

        surface.Apply(new ReplacementPlan(0, "привет мир", BoundaryKind.None, targetLayout: null, string.Empty));

        Assert.Equal("a привет мир b", surface.Text);
        Assert.Equal(12, surface.Caret);
        Assert.Equal(0, surface.SelectionLength);
    }

    [Theory]
    [InlineData("a\r\nb", 2, "a")]
    [InlineData("a\nb", 2, "a")]
    [InlineData("a\rb", 2, "a")]
    [InlineData("a\r\n", 1, "a")]
    [InlineData("\r\nb", 2, "")]
    public void ABackspace_DeletesALineBreak_ACarriageReturnAndLineFeedAsOne(string text, int backspaces, string expected)
    {
        var surface = new FakeTextSurface(text);

        surface.Apply(new ReplacementPlan(backspaces, string.Empty, BoundaryKind.None, targetLayout: null, string.Empty));

        Assert.Equal(expected, surface.Text);
    }

    [Fact]
    public void Apply_RejectsNull() => Assert.Throws<ArgumentNullException>(() => new FakeTextSurface().Apply(null!));

    [Theory]
    [InlineData("00000409", ModifierState.None, "q")]
    [InlineData("00000409", ModifierState.Shift, "Q")]
    [InlineData("00000409", ModifierState.CapsLock, "Q")]
    [InlineData("00000419", ModifierState.None, "й")]
    public void Type_RendersAPrintableKey_ThroughTheLayout(string klid, ModifierState modifiers, string expected)
    {
        var surface = new FakeTextSurface();

        surface.Type(Down(KeyKind.Printable, _q, modifiers), Snapshots.Load(klid).Map);

        Assert.Equal(expected, surface.Text);
    }

    [Theory]
    [InlineData(KeyKind.Space, " ")]
    [InlineData(KeyKind.Enter, "\n")]
    [InlineData(KeyKind.Tab, "\t")]
    public void Type_OfABoundary_TypesItsWhiteSpace(KeyKind key, string expected)
    {
        var surface = new FakeTextSurface();

        surface.Type(Down(key), layout: null);

        Assert.Equal(expected, surface.Text);
    }

    [Theory]
    [InlineData(KeyKind.Printable, ModifierState.Ctrl, KeyDirection.Down)]
    [InlineData(KeyKind.Printable, ModifierState.Alt, KeyDirection.Down)]
    [InlineData(KeyKind.Printable, ModifierState.Win, KeyDirection.Down)]
    [InlineData(KeyKind.Space, ModifierState.Ctrl, KeyDirection.Down)]
    [InlineData(KeyKind.Backspace, ModifierState.Ctrl, KeyDirection.Down)]
    [InlineData(KeyKind.Printable, ModifierState.None, KeyDirection.Up)]
    [InlineData(KeyKind.Backspace, ModifierState.None, KeyDirection.Up)]
    [InlineData(KeyKind.LeftShift, ModifierState.None, KeyDirection.Down)]
    [InlineData(KeyKind.Navigation, ModifierState.None, KeyDirection.Down)]
    [InlineData(KeyKind.Escape, ModifierState.None, KeyDirection.Down)]
    [InlineData(KeyKind.Function, ModifierState.None, KeyDirection.Down)]
    [InlineData(KeyKind.Other, ModifierState.None, KeyDirection.Down)]
    public void Type_OfAShortcutAKeyUpOrAKeyThatTypesNoText_ChangesNothing(KeyKind key, ModifierState modifiers, KeyDirection direction)
    {
        var surface = new FakeTextSurface("ab");
        surface.Select(1, 0);

        surface.Type(new Keystroke(key == KeyKind.Printable ? _q : default, key, modifiers, direction, 0), Snapshots.Us.Map);

        Assert.Equal("ab", surface.Text);
        Assert.Equal(1, surface.Caret);
    }

    [Fact]
    public void Type_OfAPrintableKey_TypesNothingWithoutALayout()
    {
        var surface = new FakeTextSurface();

        surface.Type(Down(KeyKind.Printable, _q), layout: null);

        Assert.Equal(string.Empty, surface.Text);
    }

    [Fact]
    public void Backspace_DeletesTheUnitBeforeTheCaret_AndNothingAtTheStart()
    {
        var surface = new FakeTextSurface("abc");
        surface.Select(2, 0);

        surface.Type(Down(KeyKind.Backspace), layout: null);
        Assert.Equal(("ac", 1), (surface.Text, surface.Caret));

        surface.Type(Down(KeyKind.Backspace), layout: null);
        surface.Type(Down(KeyKind.Backspace), layout: null);
        Assert.Equal(("c", 0), (surface.Text, surface.Caret));
    }

    [Fact]
    public void Delete_DeletesTheUnitAfterTheCaret_AndNothingAtTheEnd()
    {
        var surface = new FakeTextSurface("abc");
        surface.Select(1, 0);

        surface.Type(Down(KeyKind.Delete), layout: null);
        Assert.Equal(("ac", 1), (surface.Text, surface.Caret));

        surface.Type(Down(KeyKind.Delete), layout: null);
        surface.Type(Down(KeyKind.Delete), layout: null);
        Assert.Equal(("a", 1), (surface.Text, surface.Caret));
    }

    [Theory]
    [InlineData(KeyKind.Backspace)]
    [InlineData(KeyKind.Delete)]
    public void BackspaceAndDelete_DeleteTheSelection(KeyKind key)
    {
        var surface = new FakeTextSurface("abcd");
        surface.Select(1, 2);

        surface.Type(Down(key), layout: null);

        Assert.Equal(("ad", 1, 0), (surface.Text, surface.Caret, surface.SelectionLength));
    }

    [Fact]
    public void TypedText_ReplacesTheSelection()
    {
        var surface = new FakeTextSurface("abcd");
        surface.Select(1, 2);

        surface.Type(Down(KeyKind.Printable, _q), Snapshots.Us.Map);

        Assert.Equal(("aqd", 2, 0), (surface.Text, surface.Caret, surface.SelectionLength));
    }

    [Fact]
    public void Select_SelectsARange_WithTheCaretAtItsEnd()
    {
        var surface = new FakeTextSurface("hello world");

        surface.Select(6, 5);

        Assert.Equal((6, 5, 11), (surface.SelectionStart, surface.SelectionLength, surface.Caret));
        Assert.Equal("world", surface.SelectedText);
        Assert.Equal("hello world", surface.TextBeforeCaret);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(4, 0)]
    [InlineData(2, 2)]
    public void Select_OutsideTheText_Throws(int start, int length) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FakeTextSurface("abc").Select(start, length));

    [Fact]
    public void ANewSurface_HasTheCaretAtTheEnd_AndNothingSelected()
    {
        var surface = new FakeTextSurface("abc");

        Assert.Equal(("abc", 3, 3, 0, string.Empty, "abc"), (surface.Text, surface.Caret, surface.SelectionStart, surface.SelectionLength, surface.SelectedText, surface.TextBeforeCaret));
        Assert.Equal(string.Empty, new FakeTextSurface().Text);
        Assert.Throws<ArgumentNullException>(() => new FakeTextSurface(null!));
    }

    [Fact]
    public void AutoCorrect_RewritesTheTextBeforeTheCaret_AfterEveryKey_AndKeepsTheTextAfterIt()
    {
        var surface = new FakeTextSurface("!");
        surface.Select(0, 0);
        var seen = new List<string>();
        surface.AutoCorrect = before =>
        {
            seen.Add(before);
            return before.EndsWith("teh", StringComparison.Ordinal) ? before[..^3] + "the" : before;
        };

        surface.Apply(new ReplacementPlan(0, "teh", BoundaryKind.Space, targetLayout: null, string.Empty));

        Assert.Equal("the !", surface.Text);
        Assert.Equal(4, surface.Caret);
        Assert.Equal(["teh", "the "], seen);
    }

    private static Keystroke Down(KeyKind key, ScanCode code = default, ModifierState modifiers = ModifierState.None) =>
        new(code, key, modifiers, KeyDirection.Down, 0);
}
