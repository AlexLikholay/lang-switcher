using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

public sealed class InputEventTests
{
    private static readonly GateEpoch _epoch = new(7);

    private static Keystroke Key(KeyKind kind, KeyDirection direction = KeyDirection.Down) =>
        new(new ScanCode(0x39, IsExtended: false), kind, ModifierState.None, direction, TimestampMs: 1_000);

    [Fact]
    public void GateArming_DefaultHoldsNothing()
    {
        GateArming arming = default;

        Assert.False(arming.IsArmed);
        Assert.False(arming.IsUndoPending);
    }

    [Fact]
    public void GateRelease_HasValueEquality()
    {
        var russian = new LayoutId("00000419");

        Assert.Equal(new GateRelease(_epoch, ReplayClosingKey: false, russian), new GateRelease(_epoch, ReplayClosingKey: false, russian));
        Assert.NotEqual(new GateRelease(_epoch, ReplayClosingKey: true, Layout: null), new GateRelease(_epoch, ReplayClosingKey: false, Layout: null));
    }

    [Theory]
    [InlineData(KeyKind.Space)]
    [InlineData(KeyKind.Enter)]
    [InlineData(KeyKind.Tab)]
    public void BoundaryHeld_CarriesTheBoundaryKeyDownAndTheEpoch(KeyKind kind)
    {
        var held = new BoundaryHeld(Key(kind), _epoch);

        Assert.Equal(kind, held.Keystroke.Kind);
        Assert.Equal(_epoch, held.Epoch);
    }

    [Theory]
    [InlineData(KeyKind.Printable, KeyDirection.Down)]
    [InlineData(KeyKind.Backspace, KeyDirection.Down)]
    [InlineData(KeyKind.Space, KeyDirection.Up)]
    public void BoundaryHeld_RejectsAnythingButABoundaryKeyDown(KeyKind kind, KeyDirection direction) =>
        Assert.Throws<ArgumentException>(() => new BoundaryHeld(Key(kind, direction), _epoch));

    [Fact]
    public void UndoRequested_CarriesTheBackspaceKeyDownAndTheEpoch()
    {
        var request = new UndoRequested(Key(KeyKind.Backspace), _epoch);

        Assert.Equal(KeyKind.Backspace, request.Keystroke.Kind);
        Assert.Equal(_epoch, request.Epoch);
    }

    [Theory]
    [InlineData(KeyKind.Space, KeyDirection.Down)]
    [InlineData(KeyKind.Backspace, KeyDirection.Up)]
    public void UndoRequested_RejectsAnythingButABackspaceKeyDown(KeyKind kind, KeyDirection direction) =>
        Assert.Throws<ArgumentException>(() => new UndoRequested(Key(kind, direction), _epoch));

    [Fact]
    public void LayoutChanged_RejectsTheDefaultLayout() =>
        Assert.Throws<ArgumentException>(() => new LayoutChanged(default, IsUserInitiated: true));

    [Fact]
    public void Events_HaveValueEquality()
    {
        Keystroke key = Key(KeyKind.Printable);

        Assert.Equal(new KeystrokeEvent(key), new KeystrokeEvent(key));
        Assert.Equal(new GateForceOpened(_epoch), new GateForceOpened(_epoch));
        Assert.NotEqual(new GateForceOpened(_epoch), new GateForceOpened(new GateEpoch(8)));
        Assert.Equal(new MouseDown(), new MouseDown());
        Assert.Equal(new ForeignInput(), new ForeignInput());
        Assert.NotEqual<InputEvent>(new MouseDown(), new ForeignInput());
    }
}
