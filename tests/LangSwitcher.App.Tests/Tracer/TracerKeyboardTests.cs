using LangSwitcher.App.Tracer;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>
/// The keyboard source the tracer host gives its engine (ticket 026, tracer-only): it passes everything on and keeps the
/// arming the engine published last.
/// </summary>
public sealed class TracerKeyboardTests
{
    [Fact]
    public void AtFirst_TheGateIsNotArmed() => Assert.False(new TracerKeyboard(new RecordingSource()).IsArmed);

    [Fact]
    public void TheArming_IsPassedOn_AndTheLastOneKept()
    {
        var inner = new RecordingSource();
        var keyboard = new TracerKeyboard(inner);
        var armed = new GateArming(IsArmed: true, IsUndoPending: false);

        keyboard.SetArming(armed);
        Assert.True(keyboard.IsArmed);
        keyboard.SetArming(default);

        Assert.False(keyboard.IsArmed);
        Assert.Equal([armed, default], inner.Armings);
    }

    [Fact]
    public void OpeningsAndEvents_ArePassedOn()
    {
        var inner = new RecordingSource();
        var keyboard = new TracerKeyboard(inner);
        var release = new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null);

        keyboard.OpenGate(release);

        Assert.Equal([release], inner.Releases);
        Assert.Same(inner.Events, keyboard.Events);
    }

    [Fact]
    public void ANullSource_IsRefused() => Assert.Throws<ArgumentNullException>(() => new TracerKeyboard(null!));

    private sealed class RecordingSource : IKeyboardSource
    {
        private readonly IAsyncEnumerable<InputEvent> _events = AsyncEnumerable.Empty<InputEvent>();

        internal List<GateArming> Armings { get; } = [];

        internal List<GateRelease> Releases { get; } = [];

        public IAsyncEnumerable<InputEvent> Events => _events;

        public void SetArming(GateArming arming) => Armings.Add(arming);

        public void OpenGate(GateRelease release) => Releases.Add(release);

        public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings)
        {
        }
    }
}
