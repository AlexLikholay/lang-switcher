namespace LangSwitcher.App.Tests;

/// <summary>The engine is paused while the user writes a word for a list (ticket 096), and only a pause of its own ends then.</summary>
public sealed class WritingPauseTests
{
    private readonly List<string> _asked = [];
    private bool _isPaused;

    [Fact]
    public void Writing_PausesTheEngine_Once_AndResumesItAfterwards()
    {
        WritingPause pause = Create();

        pause.Follow(true);
        pause.Follow(true);
        pause.Follow(false);
        pause.Follow(false);

        Assert.Equal(["pause", "resume"], _asked);
    }

    [Fact]
    public void AnEngineTheUserPaused_StaysPaused()
    {
        _isPaused = true;
        WritingPause pause = Create();

        pause.Follow(true);
        pause.Follow(false);

        Assert.Empty(_asked);
    }

    private WritingPause Create() => new(() => _isPaused, () => _asked.Add("pause"), () => _asked.Add("resume"));
}
