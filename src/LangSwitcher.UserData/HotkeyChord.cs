namespace LangSwitcher.UserData;

/// <summary>
/// The text of a hotkey chord in the settings (ticket 061), such as <c>Ctrl+Shift+K</c>: modifiers in the order
/// <c>Ctrl</c>, <c>Alt</c>, <c>Shift</c>, <c>Win</c>, each at most once, then one key: <c>A</c>–<c>Z</c>, <c>0</c>–<c>9</c>,
/// <c>F1</c>–<c>F24</c>, <c>Space</c>, <c>Pause</c>, <c>Insert</c>, <c>Delete</c>, <c>Home</c>, <c>End</c>, <c>PageUp</c>,
/// <c>PageDown</c>. A key other than F1–F24 and Pause needs Ctrl, Alt or Win, so that no chord swallows what the user
/// types or edits with (a letter, Space, Shift+Insert). Only the syntax: conflicts are the hotkey editor's (094).
/// </summary>
public static class HotkeyChord
{
    private static readonly string[] _modifiers = ["Ctrl", "Alt", "Shift", "Win"];
    private static readonly HashSet<string> _namedKeys = new(StringComparer.Ordinal) { "Space", "Insert", "Delete", "Home", "End", "PageUp", "PageDown" };

    /// <summary>Whether a text is a chord the settings accept.</summary>
    /// <param name="chord">The text.</param>
    /// <returns><see langword="true"/> when it is valid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="chord"/> is null.</exception>
    public static bool IsValid(string chord)
    {
        ArgumentNullException.ThrowIfNull(chord);
        string[] parts = chord.Split('+');
        int next = 0;
        bool commandModifier = false;
        foreach (string modifier in parts[..^1])
        {
            int index = Array.IndexOf(_modifiers, modifier, next);
            if (index < 0)
            {
                return false;
            }

            commandModifier |= modifier != "Shift";
            next = index + 1;
        }

        string key = parts[^1];
        return IsFunctionKey(key) || key == "Pause"
            || (commandModifier && (IsLetterOrDigit(key) || _namedKeys.Contains(key)));
    }

    private static bool IsLetterOrDigit(string key) => key.Length == 1 && key[0] is (>= 'A' and <= 'Z') or (>= '0' and <= '9');

    private static bool IsFunctionKey(string key) =>
        key.Length is 2 or 3 && key[0] == 'F' && key[1] != '0' && int.TryParse(key.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) && n is >= 1 and <= 24;
}
