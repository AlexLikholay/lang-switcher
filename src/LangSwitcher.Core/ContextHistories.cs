using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The context histories (CONTEXT: context history; ARCHITECTURE §6, ADR-0007, ADR-0026, ticket 025): for each focus
/// context, the language labels of its last <see cref="Capacity"/> tokens, each with the time it was recorded; never a
/// word. A history expires once <see cref="IdleTimeout"/> has passed since its newest label, when the user has not written
/// in its focus context for that long: it then has no labels, and is dropped when the next label is recorded. In memory
/// only, on the engine thread.
/// </summary>
internal sealed class ContextHistories
{
    /// <summary>How many labels a history keeps, the newest (decision of 2026-12-03).</summary>
    internal const int Capacity = 8;

    /// <summary>How long a history lasts after its newest label (ADR-0007).</summary>
    internal static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(10);

    private readonly TimeProvider _time;
    private readonly Dictionary<FocusContextId, Queue<LanguageLabel>> _histories = [];

    /// <summary>Creates the histories, empty.</summary>
    /// <param name="time">The clock of the labels' timestamps.</param>
    internal ContextHistories(TimeProvider time) => _time = time;

    /// <summary>How many focus contexts have a history kept: an expired one is dropped when the next label is recorded.</summary>
    internal int Count => _histories.Count;

    /// <summary>
    /// Records a language label as the newest of a focus context's history; beyond <see cref="Capacity"/>, the oldest goes.
    /// The histories that expired are dropped first, so an expired history starts afresh.
    /// </summary>
    /// <param name="context">The focus context the token was typed in.</param>
    /// <param name="language">The language: the target language of a correction, the current language of a token vetoed as a word of it (ADR-0026), or that of a telling word (ADR-0079).</param>
    /// <param name="ofTellingWord">Whether it is that of a telling word.</param>
    /// <returns>The label recorded.</returns>
    internal LanguageLabel Record(FocusContextId context, string language, bool ofTellingWord = false)
    {
        long now = _time.GetTimestamp();
        foreach ((FocusContextId other, Queue<LanguageLabel> labels) in _histories)
        {
            if (IsExpired(labels, now))
            {
                _ = _histories.Remove(other);
            }
        }

        if (!_histories.TryGetValue(context, out Queue<LanguageLabel>? history))
        {
            history = new Queue<LanguageLabel>(Capacity);
            _histories.Add(context, history);
        }

        if (history.Count == Capacity)
        {
            _ = history.Dequeue();
        }

        var recorded = new LanguageLabel(language, now, ofTellingWord);
        history.Enqueue(recorded);
        return recorded;
    }

    /// <summary>
    /// Replaces the newest label of a focus context's history with another language: that of a token a manual conversion gave
    /// another language (ticket 028); records it where the context has no history, or its history expired.
    /// </summary>
    /// <param name="context">The focus context.</param>
    /// <param name="language">The language converted to.</param>
    /// <returns>The label recorded.</returns>
    internal LanguageLabel ReplaceNewest(FocusContextId context, string language)
    {
        if (_histories.TryGetValue(context, out Queue<LanguageLabel>? history) && !IsExpired(history, _time.GetTimestamp()))
        {
            LanguageLabel[] older = [.. history.Take(history.Count - 1)];
            history.Clear();
            foreach (LanguageLabel label in older)
            {
                history.Enqueue(label);
            }

            var recorded = new LanguageLabel(language, _time.GetTimestamp());
            history.Enqueue(recorded);
            return recorded;
        }

        return Record(context, language);
    }

    /// <summary>
    /// Removes the newest label of a focus context's history: that of a word whose correction records another (ADR-0080), as if it had not
    /// been recorded. A history left without labels is dropped; one that expired changes nothing.
    /// </summary>
    /// <param name="context">The focus context.</param>
    /// <returns>The label; <see langword="null"/> where there is none.</returns>
    internal LanguageLabel? RemoveNewest(FocusContextId context)
    {
        if (!_histories.TryGetValue(context, out Queue<LanguageLabel>? history) || IsExpired(history, _time.GetTimestamp()))
        {
            return null;
        }

        LanguageLabel newest = history.Last();
        Keep(context, history.Take(history.Count - 1));
        return newest;
    }

    /// <summary>
    /// Removes a label of a focus context's history, whatever was recorded since (tickets 027, 092): that of a correction undone. The labels that correction
    /// removed (ADR-0080) stand in its place again. A history left without labels is dropped; a label it no longer has changes nothing.
    /// </summary>
    /// <param name="context">The focus context.</param>
    /// <param name="label">The label, as <see cref="Record"/> returned it; the user's switch since may have changed what it tells (<see cref="ForgetTellingWords"/>).</param>
    /// <param name="replaced">The labels to put back, the newest first, as <see cref="RemoveNewest"/> returned them; none by default.</param>
    internal void Remove(FocusContextId context, LanguageLabel label, IReadOnlyList<LanguageLabel>? replaced = null)
    {
        if (!_histories.TryGetValue(context, out Queue<LanguageLabel>? history))
        {
            return;
        }

        List<LanguageLabel> labels = [.. history];
        int at = labels.FindLastIndex(kept => kept.Language == label.Language && kept.Timestamp == label.Timestamp);
        if (at < 0)
        {
            return;
        }

        labels.RemoveAt(at);
        labels.InsertRange(at, (replaced ?? []).Reverse());
        Keep(context, labels.TakeLast(Capacity));
    }

    /// <summary>Gives a focus context's history other labels, or drops it where there are none.</summary>
    private void Keep(FocusContextId context, IEnumerable<LanguageLabel> labels)
    {
        var history = new Queue<LanguageLabel>(labels);
        if (history.Count == 0)
        {
            _ = _histories.Remove(context);
        }
        else
        {
            _histories[context] = history;
        }
    }

    /// <summary>The message written in a focus context ended (ADR-0062): its labels go.</summary>
    /// <param name="context">The focus context.</param>
    /// <param name="keep">How many of the newest labels stay: those of words of the message after it, already labelled.</param>
    internal void End(FocusContextId context, int keep = 0)
    {
        if (!_histories.TryGetValue(context, out Queue<LanguageLabel>? history))
        {
            return;
        }

        if (keep == 0)
        {
            _ = _histories.Remove(context);
            return;
        }

        while (history.Count > keep)
        {
            _ = history.Dequeue();
        }
    }

    /// <summary>The user switched the layout: the telling words typed before say nothing about the words typed after it (ADR-0079). Their labels stay, as any other.</summary>
    internal void ForgetTellingWords()
    {
        foreach (FocusContextId context in _histories.Keys)
        {
            _histories[context] = new Queue<LanguageLabel>(_histories[context].Select(label => label with { OfTellingWord = false }));
        }
    }

    /// <summary>Whether a focus context's history has the label of a telling word typed since the user's own last switch (ADR-0079).</summary>
    /// <param name="context">The focus context.</param>
    internal bool HasTellingWord(FocusContextId context) =>
        _histories.TryGetValue(context, out Queue<LanguageLabel>? history) && !IsExpired(history, _time.GetTimestamp()) && history.Any(label => label.OfTellingWord);

    /// <summary>The languages of a focus context's history.</summary>
    /// <param name="context">The focus context.</param>
    /// <returns>Its labels' languages, oldest first; none when it has no history or its history expired.</returns>
    internal IReadOnlyList<string> LanguagesOf(FocusContextId context) =>
        _histories.TryGetValue(context, out Queue<LanguageLabel>? history) && !IsExpired(history, _time.GetTimestamp())
            ? [.. history.Select(label => label.Language)]
            : [];

    /// <summary>Whether a history's newest label is <see cref="IdleTimeout"/> old or older.</summary>
    private bool IsExpired(Queue<LanguageLabel> history, long now) => _time.GetElapsedTime(history.Last().Timestamp, now) >= IdleTimeout;
}

/// <summary>A label of a context history: a language and when it was recorded; never a word (ADR-0007).</summary>
/// <param name="Language">The BCP-47 language, e.g. <c>uk</c>.</param>
/// <param name="Timestamp">When it was recorded, a timestamp of the histories' clock.</param>
/// <param name="OfTellingWord">Whether it is that of a telling word typed since the user's own last layout switch (ADR-0079).</param>
internal readonly record struct LanguageLabel(string Language, long Timestamp, bool OfTellingWord = false);
