namespace LangSwitcher.App;

/// <summary>
/// While the user writes a word for one of the settings' lists, automatic correction is paused (ticket 096): the word is often
/// the very one the engine would convert, at the Tab or Enter after it. A pause that is there already, the user's own or for
/// want of a language, stays as it is.
/// </summary>
/// <param name="isPaused">Whether the engine is paused now.</param>
/// <param name="pause">Pauses the engine.</param>
/// <param name="resume">Resumes the engine.</param>
internal sealed class WritingPause(Func<bool> isPaused, Action pause, Action resume)
{
    private bool _isPausing;

    /// <summary>The user starts or stops writing.</summary>
    internal void Follow(bool isWriting)
    {
        if (isWriting && !_isPausing && !isPaused())
        {
            _isPausing = true;
            pause();
        }
        else if (!isWriting && _isPausing)
        {
            _isPausing = false;
            resume();
        }
    }
}
