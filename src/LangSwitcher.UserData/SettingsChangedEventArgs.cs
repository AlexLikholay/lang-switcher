namespace LangSwitcher.UserData;

/// <summary>The settings changed (<see cref="SettingsStore.Changed"/>): what they were and what they are.</summary>
/// <param name="previous">The settings before the change.</param>
/// <param name="current">The settings now.</param>
public sealed class SettingsChangedEventArgs(UserSettings previous, UserSettings current) : EventArgs
{
    /// <summary>The settings before the change.</summary>
    public UserSettings Previous { get; } = previous;

    /// <summary>The settings now.</summary>
    public UserSettings Current { get; } = current;
}
