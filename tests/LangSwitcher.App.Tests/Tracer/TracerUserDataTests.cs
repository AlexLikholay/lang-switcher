using LangSwitcher.App.Tracer;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>The tracer host's user data (ticket 023, tracer-only): none, and what is added is dropped.</summary>
public sealed class TracerUserDataTests
{
    private static readonly Keystroke[] _keys =
    [
        new(new ScanCode(0x22, IsExtended: false), KeyKind.Printable, ModifierState.None, KeyDirection.Down, TimestampMs: 1),
        new(new ScanCode(0x23, IsExtended: false), KeyKind.Printable, ModifierState.None, KeyDirection.Down, TimestampMs: 2),
        new(new ScanCode(0x30, IsExtended: false), KeyKind.Printable, ModifierState.None, KeyDirection.Down, TimestampMs: 3),
    ];

    [Fact]
    public void HasNoUserLexiconWordAndNoException()
    {
        Assert.False(TracerUserData.Instance.ContainsWord("ru", "привет"));
        Assert.False(TracerUserData.Instance.HasException(_keys, "en", "ru"));
    }

    [Fact]
    public void KeepsNothingThatIsAdded()
    {
        TracerUserData.Instance.AddWord("ru", "кот", UserLexiconSource.Manual);
        TracerUserData.Instance.AddException(_keys, "en", "ru", ExceptionSource.Undo);

        Assert.False(TracerUserData.Instance.ContainsWord("ru", "кот"));
        Assert.False(TracerUserData.Instance.HasException(_keys, "en", "ru"));
    }
}
