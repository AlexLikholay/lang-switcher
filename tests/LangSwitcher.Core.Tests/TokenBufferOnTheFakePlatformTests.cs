using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The token buffer of ticket 021 in replayed keystroke streams through the fake platform (ticket 020): the real engine,
/// the golden lexicon {ru: привет, как; en: hello}, the result read from the text surface. Typed in one go,
/// <c>ghbdtn␣</c> becomes <c>привет␣</c>; split by a buffer reset trigger, or not seen whole by the buffer, it stays as
/// typed. The test arms the gate, as the tracer host of ticket 015 did (the engine publishes no arming before ticket 026).
/// </summary>
public sealed class TokenBufferOnTheFakePlatformTests
{
    public static TheoryData<string> ResetTriggers =>
    [
        "mouse button down", "focus change", "navigation key", "Delete", "Escape", "function key",
        "a key no layout map covers (Insert, the numpad with Num Lock on, ...)", "Ctrl shortcut", "Alt shortcut",
        "Win shortcut", "the user's layout switch", "foreign input",
    ];

    public static TheoryData<KeyKind> ModifierKeys =>
    [
        KeyKind.LeftShift, KeyKind.RightShift, KeyKind.LeftCtrl, KeyKind.RightCtrl, KeyKind.LeftAlt, KeyKind.RightAlt,
        KeyKind.LeftWin, KeyKind.RightWin,
    ];

    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    [Fact]
    public void GhbdtnTypedInOneGo_IsConverted()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us, FocusSnapshots.TextField);

        Run(platform);

        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Theory]
    [MemberData(nameof(ResetTriggers))]
    public void AResetTriggerInTheMiddleOfAWord_KeepsItFromBeingConverted(string trigger)
    {
        (KeystrokeScript script, LayoutInfo current, string typed) = Split(trigger);
        FakePlatform platform = Armed(script, current, FocusSnapshots.TextField);

        Run(platform);

        Assert.Equal(typed, platform.Surface.Text);
    }

    [Theory]
    [MemberData(nameof(ModifierKeys))]
    public void AModifierKeyPressedAlone_InTheMiddleOfAWord_ChangesNothing(KeyKind modifier)
    {
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("ghb", Layouts.Us).Press(modifier).Type("dtn ", Layouts.Us), Layouts.Us, FocusSnapshots.TextField);

        Run(platform);

        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Fact]
    public void AWordTypedBeforeTheFocusIsClassified_StaysAsTyped_TheNextOneIsConverted()
    {
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Focus(FocusSnapshots.TextField).Type("ghbdtn ", Layouts.Us),
            Layouts.Us,
            focus: null);

        Run(platform);

        Assert.Equal("ghbdtn привет ", platform.Surface.Text);
    }

    [Fact]
    public void AWordWhoseStartWasTypedBeforeTheFocusWasClassified_StaysAsTyped()
    {
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("ghb", Layouts.Us).Focus(FocusSnapshots.TextField).Type("dtn ", Layouts.Us), Layouts.Us, focus: null);

        Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
    }

    [Fact]
    public void InAPasswordField_NothingIsConverted()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us, FocusSnapshots.PasswordField);

        Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
    }

    [Fact]
    public void AWordJoinedToTheOneBeforeItByABackspace_StaysAsTyped()
    {
        // The Backspace deletes the Space after x, so the next word is xghbdtn on the screen, not ghbdtn (decision of
        // 2026-12-01). Converting the buffer's ghbdtn would make it xпривет.
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("x ", Layouts.Us).Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us), Layouts.Us, FocusSnapshots.TextField);

        Run(platform);

        Assert.Equal("xghbdtn ", platform.Surface.Text);
    }

    /// <summary>
    /// <c>ghbdtn␣</c> with a reset trigger after its third key, and what the surface shows then: the trigger types
    /// nothing there. A shortcut comes after a fourth key and is a Backspace, which would take that key back if it were
    /// not a shortcut. The user's layout switch goes from Russian to US, so that the keys before it type при.
    /// </summary>
    private static (KeystrokeScript Script, LayoutInfo Current, string Typed) Split(string trigger) => trigger switch
    {
        "mouse button down" => Around(script => script.Click()),
        "focus change" => Around(script => script.Focus(FocusSnapshots.OtherTextField)),
        "navigation key" => Around(script => script.Press(KeyKind.Navigation)),
        "Delete" => Around(script => script.Press(KeyKind.Delete)),
        "Escape" => Around(script => script.Press(KeyKind.Escape)),
        "function key" => Around(script => script.Press(KeyKind.Function)),
        "a key no layout map covers (Insert, the numpad with Num Lock on, ...)" => Around(script => script.Press(KeyKind.Other)),
        "Ctrl shortcut" => ShortcutAround(ModifierState.Ctrl),
        "Alt shortcut" => ShortcutAround(ModifierState.Alt),
        "Win shortcut" => ShortcutAround(ModifierState.Win),
        "the user's layout switch" => (
            new KeystrokeScript().Type("при", Layouts.Russian).SwitchLayout(Layouts.Us.Id).Type("dtn ", Layouts.Us),
            Layouts.Russian,
            "приdtn "),
        "foreign input" => Around(script => script.ForeignInput()),
        _ => throw new ArgumentOutOfRangeException(nameof(trigger), trigger, "Not a buffer reset trigger of CONTEXT."),
    };

    private static (KeystrokeScript Script, LayoutInfo Current, string Typed) Around(Func<KeystrokeScript, KeystrokeScript> trigger) =>
        (trigger(new KeystrokeScript().Type("ghb", Layouts.Us)).Type("dtn ", Layouts.Us), Layouts.Us, "ghbdtn ");

    private static (KeystrokeScript Script, LayoutInfo Current, string Typed) ShortcutAround(ModifierState modifier) =>
        (new KeystrokeScript().Type("ghbd", Layouts.Us).Press(KeyKind.Backspace, modifier).Type("dtn ", Layouts.Us), Layouts.Us, "ghbddtn ");

    /// <summary>US and Russian installed, the current layout given, the focus published (none: not classified), the gate armed.</summary>
    private static FakePlatform Armed(KeystrokeScript script, LayoutInfo current, FocusSnapshot? focus)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], current.Id, script);
        if (focus is FocusSnapshot snapshot)
        {
            platform.Focus.Publish(snapshot);
        }

        platform.Keyboard.SetArming(new GateArming(IsArmed: true, IsUndoPending: false));
        return platform;
    }

    /// <summary>Runs the engine on the platform, on a thread of its own, until the script has played.</summary>
    private static void Run(FakePlatform platform) =>
        EngineThread.RunUntilStopped(
            new Engine(platform.Keyboard, platform.Layouts, platform.Focus, platform.Injector, platform.Verifier, Golden, new TestUserData(), TestLanguages.Enabled, TestThresholds.Lowest));
}
