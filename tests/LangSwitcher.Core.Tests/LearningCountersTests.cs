using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The in-memory counters of implicit learning (ADR-0013, ADR-0027, ticket 028): two kept manual conversions of a key
/// sequence, Shift and Caps Lock ignored, to one language reach the threshold; the counter is then forgotten.
/// </summary>
public sealed class LearningCountersTests
{
    private readonly LearningCounters _counters = new();

    [Fact]
    public void TheSecondConversion_ReachesTheThreshold()
    {
        Assert.False(_counters.Count(Typing.Keys(Layouts.Us, "ghbdtn"), "ru"));
        Assert.True(_counters.Count(Typing.Keys(Layouts.Us, "ghbdtn"), "ru"));
    }

    [Fact]
    public void ShiftAndCapsLock_AreIgnored()
    {
        Keystroke[] withCapsLock = [.. Typing.Keys(Layouts.Us, "ghbdtn").Select(key => key with { Modifiers = ModifierState.CapsLock })];

        Assert.False(_counters.Count(Typing.Keys(Layouts.Us, "Ghbdtn"), "ru"));
        Assert.True(_counters.Count(withCapsLock, "ru"));
    }

    [Fact]
    public void OtherKeys_OrAnotherLanguage_AreCountedApart()
    {
        Assert.False(_counters.Count(Typing.Keys(Layouts.Us, "ghbdtn"), "ru"));
        Assert.False(_counters.Count(Typing.Keys(Layouts.Us, "ghbdtn"), "uk"));
        Assert.False(_counters.Count(Typing.Keys(Layouts.Us, "ghbdt"), "ru"));
        Assert.False(_counters.Count(Typing.Keys(Layouts.Us, "ghbdtnn"), "ru"));
    }

    [Fact]
    public void AltGr_IsNotIgnored()
    {
        Keystroke[] withAltGr = [.. Typing.Keys(Layouts.Us, "ghbdtn").Select(key => key with { Modifiers = ModifierState.AltGr })];

        Assert.False(_counters.Count(Typing.Keys(Layouts.Us, "ghbdtn"), "ru"));
        Assert.False(_counters.Count(withAltGr, "ru"));
    }

    [Fact]
    public void ACounterThatReachedTheThreshold_StartsAgain()
    {
        _ = _counters.Count(Typing.Keys(Layouts.Us, "ghbdtn"), "ru");
        _ = _counters.Count(Typing.Keys(Layouts.Us, "ghbdtn"), "ru");

        Assert.False(_counters.Count(Typing.Keys(Layouts.Us, "ghbdtn"), "ru"));
    }
}
