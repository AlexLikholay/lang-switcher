using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake.Tests.TestSupport;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>
/// Keystroke scripts (ticket 020): text typed through the inverse layout map, with the modifier presses it needs, other
/// keys, waits on fake time. Each script is played through an unarmed fake platform, so every key reaches the surface.
/// </summary>
public sealed class KeystrokeScriptTests
{
    private static readonly ScanCode _a = new(0x1E, IsExtended: false);
    private static readonly ScanCode _b = new(0x30, IsExtended: false);

    /// <summary>Every printable character of the committed en/ru/uk snapshots, with its keyboard.</summary>
    public static TheoryData<string, string> PrintableCharacters =>
    [
        .. Snapshots.Klids.SelectMany(klid => Snapshots.Load(klid).Map.Entries
            .Where(entry => !entry.IsDeadKey)
            .Select(entry => entry.Text)
            .Distinct(StringComparer.Ordinal)
            .Select(character => (klid, character))),
    ];

    [Theory]
    [MemberData(nameof(PrintableCharacters))]
    public async Task TypingACharacter_RendersIt(string klid, string character)
    {
        LayoutInfo layout = Snapshots.Load(klid);
        var platform = new FakePlatform([layout], layout.Id, new KeystrokeScript().Type(character, layout));

        await EventReader.PlayAsync(platform.Keyboard);

        Assert.Equal(character, platform.Surface.Text);
    }

    [Fact]
    public async Task Type_PressesShiftAroundAnUppercaseLetter()
    {
        Keystroke[] keys = await PlayAsync(new KeystrokeScript().Type("Ab", Snapshots.Us));

        Assert.Equal(
            [
                (KeyKind.LeftShift, ModifierState.None, KeyDirection.Down),
                (KeyKind.Printable, ModifierState.Shift, KeyDirection.Down),
                (KeyKind.Printable, ModifierState.Shift, KeyDirection.Up),
                (KeyKind.LeftShift, ModifierState.Shift, KeyDirection.Up),
                (KeyKind.Printable, ModifierState.None, KeyDirection.Down),
                (KeyKind.Printable, ModifierState.None, KeyDirection.Up),
            ],
            keys.Select(key => (key.Kind, key.Modifiers, key.Direction)));
        Assert.Equal([new ScanCode(0x2A, IsExtended: false), _a, _a, new ScanCode(0x2A, IsExtended: false), _b, _b], keys.Select(key => key.Code));
    }

    [Fact]
    public async Task Type_KeepsShiftDown_AcrossConsecutiveUppercaseLetters()
    {
        Keystroke[] keys = await PlayAsync(new KeystrokeScript().Type("AB", Snapshots.Us));

        Assert.Equal(
            [KeyKind.LeftShift, KeyKind.Printable, KeyKind.Printable, KeyKind.Printable, KeyKind.Printable, KeyKind.LeftShift],
            keys.Select(key => key.Kind));
        Assert.All(keys[1..5], key => Assert.Equal(ModifierState.Shift, key.Modifiers));
    }

    [Fact]
    public async Task Type_PressesRightAltForAltGr_AndShiftWithIt()
    {
        // A layout whose ŋ and Ŋ are typed only with AltGr and Shift + AltGr. (In the committed snapshots, Ukrainian's ґ
        // and Ґ are on AltGr too, but also on the OEM_102 key, without and with Shift.)
        var code = new ScanCode(0x10, IsExtended: false);
        var layout = new LayoutInfo(
            new LayoutId("altgr-test"),
            "xx",
            new LayoutMap([new(code, ModifierState.AltGr, "ŋ", IsDeadKey: false), new(code, ModifierState.Shift | ModifierState.AltGr, "Ŋ", IsDeadKey: false)]));
        var platform = new FakePlatform([layout], layout.Id, new KeystrokeScript().Type("ŋŊ", layout));
        await using var events = new EventReader(platform.Keyboard);
        await events.ToEndAsync();

        Assert.Equal(
            [
                (KeyKind.RightAlt, ModifierState.None, KeyDirection.Down),
                (KeyKind.Printable, ModifierState.AltGr, KeyDirection.Down),
                (KeyKind.Printable, ModifierState.AltGr, KeyDirection.Up),
                (KeyKind.LeftShift, ModifierState.AltGr, KeyDirection.Down),
                (KeyKind.Printable, ModifierState.Shift | ModifierState.AltGr, KeyDirection.Down),
                (KeyKind.Printable, ModifierState.Shift | ModifierState.AltGr, KeyDirection.Up),
                (KeyKind.RightAlt, ModifierState.Shift | ModifierState.AltGr, KeyDirection.Up),
                (KeyKind.LeftShift, ModifierState.Shift, KeyDirection.Up),
            ],
            events.Keystrokes.Select(key => (key.Kind, key.Modifiers, key.Direction)));
        Assert.Equal(new ScanCode(0x38, IsExtended: true), events.Keystrokes[0].Code);
        Assert.Equal("ŋŊ", platform.Surface.Text);
    }

    [Fact]
    public async Task Type_ChoosesTheKeyWithTheFewestModifiers()
    {
        // Ukrainian types ґ with AltGr + 0x16 and on the OEM_102 key (0x56) without a modifier.
        Keystroke[] keys = await PlayAsync(new KeystrokeScript().Type("ґ", Snapshots.Ukrainian), Snapshots.Ukrainian);

        Assert.Equal(
            [(new ScanCode(0x56, IsExtended: false), ModifierState.None), (new ScanCode(0x56, IsExtended: false), ModifierState.None)],
            keys.Select(key => (key.Code, key.Modifiers)));
    }

    [Fact]
    public async Task Type_TypesASpaceALineFeedAndATab_WithTheirKeys()
    {
        var platform = Unarmed(new KeystrokeScript().Type("a b\nc\td", Snapshots.Us));

        await using var events = new EventReader(platform.Keyboard);
        await events.ToEndAsync();

        Assert.Equal("a b\nc\td", platform.Surface.Text);
        Assert.Equal(
            [KeyKind.Printable, KeyKind.Space, KeyKind.Printable, KeyKind.Enter, KeyKind.Printable, KeyKind.Tab, KeyKind.Printable],
            events.Keystrokes.Where(key => key.Direction == KeyDirection.Down).Select(key => key.Kind));
    }

    [Fact]
    public async Task Type_OfACharacterTheLayoutCannotType_ThrowsAndAddsNothing()
    {
        var script = new KeystrokeScript();

        Assert.Throws<ArgumentException>(() => script.Type("aж", Snapshots.Us));

        Assert.Empty(await PlayAsync(script));
    }

    [Fact]
    public void Type_RejectsNulls()
    {
        Assert.Throws<ArgumentNullException>(() => new KeystrokeScript().Type(null!, Snapshots.Us));
        Assert.Throws<ArgumentNullException>(() => new KeystrokeScript().Type("a", null!));
    }

    [Fact]
    public async Task Press_HoldsTheModifiersAroundTheKey()
    {
        Keystroke[] keys = await PlayAsync(new KeystrokeScript().Press(KeyKind.Backspace, ModifierState.Ctrl));

        Assert.Equal(
            [
                (KeyKind.LeftCtrl, ModifierState.None, KeyDirection.Down),
                (KeyKind.Backspace, ModifierState.Ctrl, KeyDirection.Down),
                (KeyKind.Backspace, ModifierState.Ctrl, KeyDirection.Up),
                (KeyKind.LeftCtrl, ModifierState.Ctrl, KeyDirection.Up),
            ],
            keys.Select(key => (key.Kind, key.Modifiers, key.Direction)));
        Assert.Equal([new ScanCode(0x1D, IsExtended: false), new ScanCode(0x0E, IsExtended: false)], keys[..2].Select(key => key.Code));
    }

    [Fact]
    public async Task Press_OfAModifierKeyAlone_PressesAndReleasesIt()
    {
        Keystroke[] keys = await PlayAsync(new KeystrokeScript().Press(KeyKind.RightCtrl));

        Assert.Equal(
            [(KeyKind.RightCtrl, ModifierState.None, KeyDirection.Down), (KeyKind.RightCtrl, ModifierState.Ctrl, KeyDirection.Up)],
            keys.Select(key => (key.Kind, key.Modifiers, key.Direction)));
        Assert.All(keys, key => Assert.Equal(new ScanCode(0x1D, IsExtended: true), key.Code));
    }

    [Theory]
    [InlineData(KeyKind.Printable, ModifierState.None)]
    [InlineData(KeyKind.CapsLock, ModifierState.None)]
    [InlineData(KeyKind.Space, ModifierState.CapsLock)]
    [InlineData(KeyKind.Space, (ModifierState)(1 << 6))]
    public void Press_RejectsPrintableKeysAndCapsLock(KeyKind key, ModifierState modifiers) =>
        Assert.Throws<ArgumentException>(() => new KeystrokeScript().Press(key, modifiers));

    [Fact]
    public void Wait_RejectsANegativeTime() => Assert.Throws<ArgumentOutOfRangeException>(() => new KeystrokeScript().Wait(-1));

    [Fact]
    public void SwitchLayout_RejectsTheDefaultLayout() => Assert.Throws<ArgumentException>(() => new KeystrokeScript().SwitchLayout(default));

    [Fact]
    public async Task Keystrokes_AreStampedWithTheFakeTime_AndWaitsMoveIt()
    {
        var platform = Unarmed(new KeystrokeScript().Type("a", Snapshots.Us).Wait(10).Type("b", Snapshots.Us));
        DateTimeOffset start = platform.Time.GetUtcNow();

        await using var events = new EventReader(platform.Keyboard);
        await events.ToEndAsync();

        Assert.Equal([0L, 0L, 10L, 10L], events.Keystrokes.Select(key => key.TimestampMs));
        Assert.Equal(TimeSpan.FromMilliseconds(10), platform.Time.GetUtcNow() - start);
    }

    [Fact]
    public async Task Keystrokes_AreTheKeysTheScriptPlays_InOrder()
    {
        KeystrokeScript script = new KeystrokeScript().Type("Ab", Snapshots.Us).Click().Press(KeyKind.Space);

        Keystroke[] played = await PlayAsync(script);

        Assert.Equal(
            played.Select(key => (key.Code, key.Kind, key.Modifiers, key.Direction)),
            script.Keystrokes.Select(key => (key.Code, key.Kind, key.Modifiers, key.Direction)));
    }

    private static FakePlatform Unarmed(KeystrokeScript script) => new([Snapshots.Us, Snapshots.Ukrainian], Snapshots.Us.Id, script);

    /// <summary>Plays a script on a platform whose active layout is US (or the one given) and returns its keystrokes.</summary>
    private static async Task<Keystroke[]> PlayAsync(KeystrokeScript script, LayoutInfo? current = null)
    {
        var platform = new FakePlatform([Snapshots.Us, Snapshots.Ukrainian], (current ?? Snapshots.Us).Id, script);
        await using var events = new EventReader(platform.Keyboard);
        await events.ToEndAsync();
        return events.Keystrokes;
    }
}
