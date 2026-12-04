using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The counters of implicit learning from manual conversions (ADR-0013, ADR-0027, ticket 028): how often the user kept a
/// manual conversion of a key sequence, Shift and Caps Lock ignored (ADR-0025), to a language. In memory only, never
/// persisted: a single conversion leaves no trace after a restart.
/// </summary>
internal sealed class LearningCounters
{
    /// <summary>How many kept conversions make a learned user-lexicon entry.</summary>
    internal const int Threshold = 2;

    /// <summary>Counts a kept conversion.</summary>
    /// <param name="coreKeys">The core keys of the candidate converted to.</param>
    /// <param name="language">The language converted to.</param>
    /// <returns><see langword="true"/> when the count reached the threshold: the counter is then forgotten.</returns>
    internal bool Count(ReadOnlySpan<Keystroke> coreKeys, string language)
    {
        string key = KeyOf(coreKeys, language);
        int count = _counts.GetValueOrDefault(key) + 1;
        if (count >= Threshold)
        {
            _ = _counts.Remove(key);
            return true;
        }

        _counts[key] = count;
        return false;
    }

    private const ModifierState Ignored = ModifierState.Shift | ModifierState.CapsLock;

    /// <summary>The counts, by a key of the language and the keys' scan codes and modifiers, Shift and Caps Lock removed.</summary>
    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

    private static string KeyOf(ReadOnlySpan<Keystroke> keys, string language)
    {
        var text = new System.Text.StringBuilder(language).Append('\0');
        foreach (Keystroke key in keys)
        {
            text.Append((char)key.Code.Value).Append((char)(key.Modifiers & ~Ignored));
        }

        return text.ToString();
    }
}
