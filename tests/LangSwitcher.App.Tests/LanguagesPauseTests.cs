using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests;

/// <summary>
/// No enabled language keeps the engine paused (ticket 093; decision of the user, 2026-12-21): the app pauses it while the
/// list is empty and resumes it once a language is enabled again, only where it paused it itself.
/// </summary>
public sealed class LanguagesPauseTests
{
    private static readonly UserSettings _none = UserSettings.Default with { EnabledLanguages = [] };
    private static readonly UserSettings _en = UserSettings.Default with { EnabledLanguages = ["en"] };

    private readonly List<string> _asked = [];

    [Fact]
    public void AnEmptyList_PausesTheEngine_Once()
    {
        LanguagesPause pause = Create();

        pause.Follow(_none);
        pause.Follow(_none);

        Assert.Equal(["pause"], _asked);
        Assert.True(pause.IsPausing);
    }

    [Fact]
    public void ALanguageEnabledAgain_ResumesTheEngineItPaused()
    {
        LanguagesPause pause = Create();
        pause.Follow(_none);

        pause.Follow(_en);
        pause.Follow(_en);

        Assert.Equal(["pause", "resume"], _asked);
        Assert.False(pause.IsPausing);
    }

    [Fact]
    public void Languages_NeverResumeAnEngineTheUserPaused()
    {
        LanguagesPause pause = Create();

        pause.Follow(_en);
        pause.Follow(UserSettings.Default);

        Assert.Empty(_asked);
    }

    private LanguagesPause Create() => new(() => _asked.Add("pause"), () => _asked.Add("resume"));
}
