using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// A selection's conversion on the real platform (tickets 029, 072): the selection reader reads the selection, the
/// injector types its conversion over it (no Backspace), and the next press deletes that text with Backspaces and types
/// the original back. In an Edit control (UIA's Win32 proxy) and a RichEdit control (its own provider). A line break typed
/// as Unicode is not a line break there (an Edit types <c>\r\n</c> as two, a RichEdit drops <c>\r</c>; measured in
/// ticket 072), and Enter would send a chat's message: a plan with a line break is refused, nothing typed (decision of
/// 2026-12-10). The windows take the foreground and the injector types: run in an unlocked session, hands off the
/// keyboard and mouse (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class SelectionTypingTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _deadline = TimeSpan.FromMilliseconds(30);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASelection_IsTypedOver_AndTheNextPressTypesTheOriginalBack(bool richEdit)
    {
        using TestWindow window = TestWindow.Open(richEdit ? TestEdit.RichEdit : TestEdit.SingleLine);
        window.SetEditText("x ghbdtn vbh! y");
        window.SelectEditText(2, 11);
        using var platform = new Platform(window);

        string? selection = await platform.Reader.GetSelectionAsync(_deadline);
        Assert.Equal("ghbdtn vbh!", selection);
        Assert.NotNull(selection);
        InjectionResult first = await platform.Injector.ApplyAsync(Plan(0, "привет мир!", string.Empty), heldGate: null);
        string afterFirst = window.WaitForEditText("x привет мир! y", _timeout);
        InjectionResult second = await platform.Injector.ApplyAsync(Plan("привет мир!".Length, selection, "привет мир!"), heldGate: null);
        string afterSecond = window.WaitForEditText("x ghbdtn vbh! y", _timeout);

        Assert.Equal(InjectionStatus.Applied, first.Status);
        Assert.Equal("x привет мир! y", afterFirst);
        Assert.Equal(InjectionStatus.Applied, second.Status);
        Assert.Equal("x ghbdtn vbh! y", afterSecond);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASelectionOverTwoLines_IsNotTyped(bool richEdit)
    {
        using TestWindow window = TestWindow.Open(richEdit ? TestEdit.MultiLineRichEdit : TestEdit.MultiLine);
        window.SetEditText("ghbdtn\r\nvbh");
        string original = window.EditText;
        window.SelectEditText(0, original.Length);
        using var platform = new Platform(window);

        string? selection = await platform.Reader.GetSelectionAsync(_deadline);
        Assert.NotNull(selection);
        string converted = selection.Replace("ghbdtn", "привет", StringComparison.Ordinal).Replace("vbh", "мир", StringComparison.Ordinal);
        InjectionResult result = await platform.Injector.ApplyAsync(Plan(0, converted, string.Empty), heldGate: null);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        output.WriteLine($"Read {selection.Length} units, line breaks {string.Concat(selection.Where(c => c is '\r' or '\n').Select(c => c == '\r' ? "\\r" : "\\n"))}.");
        Assert.Equal((InjectionStatus.NotInserted, 0), (result.Status, result.InsertedEvents));
        Assert.Equal(1, platform.KeyboardDiagnostics.CountOf(KeyboardHookDiagnostic.InjectionRefusedLineBreak));
        Assert.Equal(original, window.EditText);
    }

    private static ReplacementPlan Plan(int backspaces, string text, string expected) =>
        new(backspaces, text, BoundaryKind.None, targetLayout: null, expected);

    /// <summary>The product's focus provider, selection reader, keyboard source and injector, once the control is classified with a readable selection.</summary>
    private sealed class Platform : IDisposable
    {
        private readonly WindowsFocusContextProvider _provider;
        private readonly WindowsKeyboardSource _source;

        internal Platform(TestWindow window)
        {
            _provider = new WindowsFocusContextProvider(new RecordingDiagnosticsSink());
            string editId = FocusClassification.FromWindow(new Win32Focus(window.EditHandle, window.EditHandle, FocusWindowKind.Other, false, "x.exe", false)).Id.Value + "/";
            if (!SpinWait.SpinUntil(() => _provider.Current is { CanReadSelection: true } current && current.Id.Value.StartsWith(editId, StringComparison.Ordinal), _timeout))
            {
                string current = _provider.Current.ToString();
                _provider.Dispose();
                throw new TimeoutException($"The control was not classified with a readable selection; the current snapshot is {current}.");
            }

            _source = new WindowsKeyboardSource(KeyboardDiagnostics, new KeyEventClassifier(acceptsTestInput: true), null);
            Reader = new WindowsSelectionReader(_provider);
            Injector = new WindowsTextInjector(_source);
        }

        internal RecordingDiagnosticsSink KeyboardDiagnostics { get; } = new();

        internal WindowsSelectionReader Reader { get; }

        internal WindowsTextInjector Injector { get; }

        public void Dispose()
        {
            _source.Dispose();
            _provider.Dispose();
        }
    }
}
