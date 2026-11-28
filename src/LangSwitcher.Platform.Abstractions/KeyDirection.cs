namespace LangSwitcher.Platform.Abstractions;

/// <summary>Whether a keystroke presses or releases its key.</summary>
public enum KeyDirection
{
    /// <summary>The key goes down (auto-repeat sends further key-downs).</summary>
    Down = 0,

    /// <summary>The key goes up.</summary>
    Up,
}
