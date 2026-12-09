using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The key-sequence form (ticket 060): the form a key sequence is matched and stored in, Shift and Caps Lock ignored
/// (ADR-0025); shared by the learning counters, the user store and the in-test user data.
/// </summary>
public sealed class KeySequenceFormsTests
{
    [Fact]
    public void ShiftAndCapsLock_DoNotChangeTheForm()
    {
        Keystroke[] withCapsLock = [.. Typing.Keys(Layouts.Us, "ghbdtn").Select(key => key with { Modifiers = ModifierState.CapsLock })];
        Keystroke[] withBoth = [.. Typing.Keys(Layouts.Us, "GHBDTN").Select(key => key with { Modifiers = key.Modifiers | ModifierState.CapsLock })];

        string form = KeySequenceForms.Of(Typing.Keys(Layouts.Us, "ghbdtn"));

        Assert.Equal(form, KeySequenceForms.Of(Typing.Keys(Layouts.Us, "Ghbdtn")));
        Assert.Equal(form, KeySequenceForms.Of(withCapsLock));
        Assert.Equal(form, KeySequenceForms.Of(withBoth));
    }

    [Fact]
    public void OtherModifiers_TheScanCodesAndTheirOrder_ChangeTheForm()
    {
        Keystroke[] keys = Typing.Keys(Layouts.Us, "ghbdtn");
        Keystroke[] withAltGr = [.. keys.Select(key => key with { Modifiers = ModifierState.AltGr })];
        Keystroke[] extended = [.. keys.Select(key => key with { Code = new ScanCode(key.Code.MakeCode, IsExtended: true) })];

        string form = KeySequenceForms.Of(keys);

        Assert.NotEqual(form, KeySequenceForms.Of(withAltGr));
        Assert.NotEqual(form, KeySequenceForms.Of(extended));
        Assert.NotEqual(form, KeySequenceForms.Of(Typing.Keys(Layouts.Us, "hgbdtn")));
        Assert.NotEqual(form, KeySequenceForms.Of(Typing.Keys(Layouts.Us, "ghbdt")));
    }

    [Fact]
    public void TheFormHoldsEachKeysScanCodeThenItsOtherModifiers()
    {
        Keystroke key = new(new ScanCode(0x1E, IsExtended: true), KeyKind.Printable,
            ModifierState.Shift | ModifierState.AltGr | ModifierState.CapsLock, KeyDirection.Down, TimestampMs: 7);

        string form = KeySequenceForms.Of([key]);

        Assert.Equal(KeySequenceForms.Length(1), form.Length);
        Assert.Equal((char)0xE01E, form[0]);
        Assert.Equal((char)ModifierState.AltGr, form[1]);
    }

    [Fact]
    public void Write_FillsTheSpanWithTheForm()
    {
        Keystroke[] keys = Typing.Keys(Layouts.Us, "Ghbdtn");
        Span<char> form = stackalloc char[KeySequenceForms.Length(keys.Length)];

        KeySequenceForms.Write(keys, form);

        Assert.Equal(KeySequenceForms.Of(keys), form.ToString());
    }
}
