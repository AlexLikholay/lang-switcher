using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The injector on the real hook and gate (ticket 013): <c>ghbdtn</c> is typed as test input into an Edit control on the
/// US layout, the armed gate holds the boundary, and the plan is applied under its closing; the Edit's text is read back
/// with <c>WM_GETTEXT</c>. The tests install global hooks and type into the session: run them in an unlocked session and
/// keep hands off the keyboard and mouse (ADR-0020).
/// </summary>
/// <remarks>
/// A test that opens the closing itself runs the watchdog on a stopped clock (<see cref="ManualTimeProvider"/>): the steps
/// between the hold and its opening take longer than 150 ms on a loaded runner, and the watchdog must not open the closing
/// first. The tests of the watchdog itself move that clock, or use the real one.
/// </remarks>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WindowsTextInjectorTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly GateArming _armed = new(IsArmed: true, IsUndoPending: false);

    private static readonly ScanCode _space = new(0x39, IsExtended: false);
    private static readonly ScanCode _enter = new(0x1C, IsExtended: false);
    private static readonly ScanCode _x = new(0x2D, IsExtended: false);

    /// <summary>F24: no application reacts to it; it ends a batch, so its release is the last event to wait for.</summary>
    private static readonly ScanCode _f24 = new(0x76, IsExtended: false);

    /// <summary>g h b d t n on a US keyboard: <c>привет</c> typed with the US layout active.</summary>
    private static readonly TestKey[] _ghbdtn =
    [
        .. TestKey.Tap(new ScanCode(0x22, IsExtended: false)), .. TestKey.Tap(new ScanCode(0x23, IsExtended: false)),
        .. TestKey.Tap(new ScanCode(0x30, IsExtended: false)), .. TestKey.Tap(new ScanCode(0x20, IsExtended: false)),
        .. TestKey.Tap(new ScanCode(0x14, IsExtended: false)), .. TestKey.Tap(new ScanCode(0x31, IsExtended: false)),
    ];

    [Fact]
    public async Task ApplyAsync_TurnsGhbdtnIntoPrivetAndASpace_InAnEdit()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        nint previous = window.ActivateLayout(us.Hkl.Handle);
        try
        {
            using WindowsKeyboardSource source = TestSource(new ManualTimeProvider());
            await using var reader = new InputEventReader(source);
            var injector = new WindowsTextInjector(source);
            GateEpoch epoch = await TypeGhbdtnAndHoldAsync(window, source, reader, _space);

            long start = Stopwatch.GetTimestamp();
            InjectionResult result = await injector.ApplyAsync(Privet(BoundaryKind.Space), epoch);
            TimeSpan took = Stopwatch.GetElapsedTime(start);
            source.OpenGate(new GateRelease(epoch, ReplayClosingKey: false, Layout: null));
            TestInput.Send(window, TestKey.Up(_space));
            output.WriteLine($"ApplyAsync returned after {took.TotalMilliseconds:F2} ms (26 events, on the hook thread).");

            Assert.Equal((InjectionStatus.Applied, 26, 26), (result.Status, result.RequestedEvents, result.InsertedEvents));
            Assert.Equal("привет ", window.WaitForEditText("привет ", _timeout));
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    [Fact]
    public async Task ApplyAsync_TypesTheApostropheYiGheAndACharacterOutsideTheBmp_Exactly()
    {
        // U+02BC (modifier letter apostrophe), ґ, ї and U+1F994 (hedgehog, a surrogate pair in UTF-16).
        const string text = "пʼять ґудзиків їжака \U0001F994";
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        using WindowsKeyboardSource source = TestSource();
        var injector = new WindowsTextInjector(source);

        InjectionResult result = await injector.ApplyAsync(new ReplacementPlan(0, text, BoundaryKind.None, targetLayout: null, string.Empty), heldGate: null);

        Assert.Equal((InjectionStatus.Applied, 2 * text.Length), (result.Status, result.InsertedEvents));
        Assert.Equal(text, window.WaitForEditText(text, _timeout));
    }

    [Fact]
    public async Task ApplyAsync_WithAnEnterBoundary_StartsANewLineInAMultilineEdit()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TestWindow window = TestWindow.Open(TestEdit.MultiLine);
        nint previous = window.ActivateLayout(us.Hkl.Handle);
        try
        {
            using WindowsKeyboardSource source = TestSource(new ManualTimeProvider());
            await using var reader = new InputEventReader(source);
            var injector = new WindowsTextInjector(source);
            GateEpoch epoch = await TypeGhbdtnAndHoldAsync(window, source, reader, _enter);

            InjectionResult result = await injector.ApplyAsync(Privet(BoundaryKind.Enter), epoch);
            source.OpenGate(new GateRelease(epoch, ReplayClosingKey: false, Layout: null));
            TestInput.Send(window, [TestKey.Up(_enter), .. TestKey.Tap(_x)]);

            Assert.Equal(InjectionStatus.Applied, result.Status);
            Assert.Equal("привет\r\nx", window.WaitForEditText("привет\r\nx", _timeout));
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    [Fact]
    public async Task ApplyAsync_EveryEventCarriesTheCorrectionMarker_AndTheSourceDoesNotReportThem()
    {
        using KeyEventObserver observer = KeyEventObserver.Install();
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        nint previous = window.ActivateLayout(us.Hkl.Handle);
        try
        {
            using WindowsKeyboardSource source = TestSource(new ManualTimeProvider());
            await using var reader = new InputEventReader(source);
            var injector = new WindowsTextInjector(source);
            GateEpoch epoch = await TypeGhbdtnAndHoldAsync(window, source, reader, _space);

            _ = await injector.ApplyAsync(Privet(BoundaryKind.Space), epoch);
            source.OpenGate(new GateRelease(epoch, ReplayClosingKey: false, Layout: null));
            TestInput.Send(window, [TestKey.Up(_space), .. TestKey.Tap(_f24)]);
            List<InputEvent> afterwards = await reader.ReadUntilAsync(IsF24Release, _timeout);

            string[] backspaces = [.. Enumerable.Repeat<string[]>(["vk 08 sc 0E down", "vk 08 sc 0E up"], 6).SelectMany(pair => pair)];
            string[] text = [.. "привет".SelectMany(c => new[] { $"U+{(int)c:X4} down", $"U+{(int)c:X4} up" })];
            Assert.Equal(
                [.. backspaces, .. text, "vk 20 sc 39 down", "vk 20 sc 39 up"],
                observer.Seen.Where(e => e.ExtraInfo == InputMarkers.Correction).Select(Summary));
            Assert.All(observer.Seen.Where(e => e.ExtraInfo == InputMarkers.Correction), e => Assert.True((e.Flags & LowLevelKeyFlags.Injected) != 0));
            Assert.Equal(["0x0039 Space Up", "0x0076 Function Down", "0x0076 Function Up"], afterwards.Select(Summary));
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    [Fact]
    public async Task ApplyAsync_AfterTheWatchdogOpenedTheClosing_SendsNothing()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        nint previous = window.ActivateLayout(us.Hkl.Handle);
        try
        {
            using WindowsKeyboardSource source = TestSource();
            await using var reader = new InputEventReader(source);
            var injector = new WindowsTextInjector(source);
            GateEpoch epoch = await TypeGhbdtnAndHoldAsync(window, source, reader, _space);
            _ = await reader.ReadUntilAsync(e => e is GateForceOpened, _timeout);

            InjectionResult result = await injector.ApplyAsync(Privet(BoundaryKind.Space), epoch);
            TestInput.Send(window, [TestKey.Up(_space), .. TestKey.Tap(_x)]);

            Assert.Equal((InjectionStatus.GateTimeout, 26, 0), (result.Status, result.RequestedEvents, result.InsertedEvents));
            Assert.Equal("ghbdtn x", window.WaitForEditText("ghbdtn x", _timeout));
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    [Fact]
    public async Task ApplyAsync_ThenTheWatchdog_DoesNotTypeTheBoundaryTwice()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        nint previous = window.ActivateLayout(us.Hkl.Handle);
        try
        {
            var clock = new ManualTimeProvider();
            using WindowsKeyboardSource source = TestSource(clock);
            await using var reader = new InputEventReader(source);
            var injector = new WindowsTextInjector(source);
            GateEpoch epoch = await TypeGhbdtnAndHoldAsync(window, source, reader, _space);

            InjectionResult result = await injector.ApplyAsync(Privet(BoundaryKind.Space), epoch);
            clock.Advance(TimeSpan.FromMilliseconds(150));
            _ = await reader.ReadUntilAsync(e => e is GateForceOpened, _timeout);

            // Work posted now runs after the forced opening: once it is done, whatever the opening replayed is sent.
            InjectionResult afterOpening = await injector.ApplyAsync(Privet(BoundaryKind.Space), epoch);
            TestInput.Send(window, [TestKey.Up(_space), .. TestKey.Tap(_x)]);

            Assert.Equal((InjectionStatus.Applied, InjectionStatus.GateTimeout), (result.Status, afterOpening.Status));
            Assert.Equal("привет x", window.WaitForEditText("привет x", _timeout));
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    [Fact]
    public async Task ApplyAsync_AfterForeignInputDuringTheHold_SendsNothing_AndTheBoundaryFollowsTheForeignInput()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        nint previous = window.ActivateLayout(us.Hkl.Handle);
        try
        {
            using WindowsKeyboardSource source = TestSource(new ManualTimeProvider());
            await using var reader = new InputEventReader(source);
            var injector = new WindowsTextInjector(source);
            GateEpoch epoch = await TypeGhbdtnAndHoldAsync(window, source, reader, _space);

            // Another program's keys pass at once, ahead of the held Space.
            TestInput.Send(window, marker: 0x1234, TestKey.Tap(_x));
            _ = await reader.ReadAsync(2, _timeout);
            string meanwhile = window.WaitForEditText("ghbdtnx", _timeout);
            InjectionResult result = await injector.ApplyAsync(Privet(BoundaryKind.Space), epoch);
            source.OpenGate(new GateRelease(epoch, ReplayClosingKey: true, Layout: null));
            TestInput.Send(window, TestKey.Up(_space));

            Assert.Equal("ghbdtnx", meanwhile);
            Assert.Equal((InjectionStatus.NotInserted, 0), (result.Status, result.InsertedEvents));
            Assert.Equal("ghbdtnx ", window.WaitForEditText("ghbdtnx ", _timeout));
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    // TEMPORARY reproduction of the CI flake (removed in the next commit): a runner that stalls 300 ms between the hold
    // and ApplyAsync, on the real clock and on a stopped one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Repro_AStallAfterTheHold(bool stoppedClock)
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        nint previous = window.ActivateLayout(us.Hkl.Handle);
        try
        {
            var diagnostics = new RecordingDiagnosticsSink();
            using WindowsKeyboardSource source = TestSource(stoppedClock ? new ManualTimeProvider() : null, diagnostics);
            await using var reader = new InputEventReader(source);
            var injector = new WindowsTextInjector(source);
            GateEpoch epoch = await TypeGhbdtnAndHoldAsync(window, source, reader, _space);
            await Task.Delay(300, TestContext.Current.CancellationToken);

            InjectionResult result = await injector.ApplyAsync(Privet(BoundaryKind.Space), epoch);
            source.OpenGate(new GateRelease(epoch, ReplayClosingKey: false, Layout: null));
            TestInput.Send(window, TestKey.Up(_space));
            string text = window.WaitForEditText("привет ", TimeSpan.FromSeconds(2));
            int forced = diagnostics.CountOf(KeyboardHookDiagnostic.GateForceOpened);
            output.WriteLine($"stoppedClock={stoppedClock}: {result.Status}, GateForceOpened={forced}, text='{text}'.");

            Assert.Equal(
                stoppedClock ? (InjectionStatus.Applied, 0, "привет ") : (InjectionStatus.GateTimeout, 1, "ghbdtn "),
                (result.Status, forced, text));
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    [Fact]
    public async Task ApplyAsync_AfterTheSourceIsDisposed_SendsNothing()
    {
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        WindowsKeyboardSource source = TestSource();
        var injector = new WindowsTextInjector(source);
        source.Dispose();

        InjectionResult withoutAHeldGate = await injector.ApplyAsync(Privet(BoundaryKind.Space), heldGate: null);
        InjectionResult underAClosing = await injector.ApplyAsync(Privet(BoundaryKind.Space), new GateEpoch(1));

        Assert.Equal((InjectionStatus.NotInserted, InjectionStatus.GateTimeout), (withoutAHeldGate.Status, underAClosing.Status));
        Assert.Equal(string.Empty, window.EditText);
    }

    /// <summary>A source that takes test input; its watchdog runs on <paramref name="time"/>, the real clock by default.</summary>
    private static WindowsKeyboardSource TestSource(TimeProvider? time = null, IDiagnosticsSink? diagnostics = null) =>
        new(diagnostics ?? new RecordingDiagnosticsSink(), new KeyEventClassifier(acceptsTestInput: true), time);

    /// <summary>The plan that corrects <c>ghbdtn</c>: 6 Backspaces, <c>привет</c>, then the boundary.</summary>
    private static ReplacementPlan Privet(BoundaryKind boundary) => new(6, "привет", boundary, targetLayout: null, "ghbdtn");

    /// <summary>Arms the gate, types ghbdtn and presses the boundary, which the gate holds: its closing's epoch.</summary>
    private static async Task<GateEpoch> TypeGhbdtnAndHoldAsync(TestWindow window, WindowsKeyboardSource source, InputEventReader reader, ScanCode boundary)
    {
        source.SetArming(_armed);
        TestInput.Send(window, [.. _ghbdtn, TestKey.Down(boundary)]);
        GateEpoch epoch = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
        Assert.Equal("ghbdtn", window.WaitForEditText("ghbdtn", _timeout));
        return epoch;
    }

    private static bool IsF24Release(InputEvent inputEvent) =>
        inputEvent is KeystrokeEvent { Keystroke: { Kind: KeyKind.Function, Direction: KeyDirection.Up } keystroke } && keystroke.Code == _f24;

    /// <summary>A keystroke as "ScanCode Kind Direction"; any other event by its type.</summary>
    private static string Summary(InputEvent inputEvent) =>
        inputEvent is KeystrokeEvent { Keystroke: var k } ? $"{k.Code} {k.Kind} {k.Direction}" : inputEvent.GetType().Name;

    /// <summary>
    /// An event a hook saw: "vk XX sc YY down|up" for a key, "U+XXXX down|up" for a UTF-16 unit typed as Unicode (Windows
    /// reports it as <c>VK_PACKET</c> with the unit as its scan code).
    /// </summary>
    private static string Summary(LowLevelKeyEvent e)
    {
        string direction = (e.Flags & LowLevelKeyFlags.Up) != 0 ? "up" : "down";
        return e.VirtualKey == 0xE7 ? $"U+{e.ScanCode:X4} {direction}" : $"vk {e.VirtualKey:X2} sc {e.ScanCode:X2} {direction}";
    }
}
