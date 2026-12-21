namespace LangSwitcher.Core;

/// <summary>
/// The counters of undos (ADR-0043, ticket 033), where the user turned the rule of undos on: how often the user took back a
/// correction, by each exception it would record: the core keys in their key-sequence form and the direction
/// (<see cref="KeySequenceForms"/>, Shift and Caps Lock ignored, ADR-0025), or the as-typed word of a typo correction in its
/// lower-cased form. In memory only, never persisted (ADR-0027): they start again after a restart.
/// </summary>
/// <param name="threshold">How many undos of one correction record its exception; 1 or more.</param>
internal sealed class UndoCounters(int threshold)
{
    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

    /// <summary>How many undos of one correction record its exception.</summary>
    internal int Needed => threshold;

    /// <summary>Counts an undo of a layout or combined correction, for one exception it would record.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> when the count reached the threshold: the counter is then forgotten.</returns>
    internal bool Count(UndoException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return Count(string.Concat("keys\0", exception.FromLanguage, "\0", exception.ToLanguage + "\0" + KeySequenceForms.Of(exception.CoreKeys)));
    }

    /// <summary>Counts an undo of a typo correction.</summary>
    /// <param name="word">The typo exception it would record.</param>
    /// <returns><see langword="true"/> when the count reached the threshold: the counter is then forgotten.</returns>
    internal bool Count(TypoWord word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return Count(string.Concat("typo\0", word.Language, "\0", string.Concat(word.Word.Select(LexiconForms.Lowered))));
    }

    private bool Count(string key)
    {
        int count = _counts.GetValueOrDefault(key) + 1;
        if (count >= threshold)
        {
            _ = _counts.Remove(key);
            return true;
        }

        _counts[key] = count;
        return false;
    }
}
