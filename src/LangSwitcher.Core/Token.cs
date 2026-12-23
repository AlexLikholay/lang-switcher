using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// A token of the token buffer (CONTEXT, ticket 021): its key sequence, the word boundary that ended it, and whether it
/// is an incomplete token, one the buffer did not see whole, so that its rendering need not be the text before the
/// caret. A view of the buffer's memory: valid until the buffer follows its next event or focus snapshot.
/// </summary>
internal readonly ref struct Token
{
    /// <summary>Describes a token.</summary>
    /// <param name="keys">Its key sequence: its printable key-downs, oldest first.</param>
    /// <param name="boundary">The word boundary that ended it; <see cref="BoundaryKind.None"/> while it is typed.</param>
    /// <param name="isIncomplete">Whether the buffer missed some of it.</param>
    /// <param name="isManual">Whether it was converted manually (ticket 028).</param>
    /// <param name="isLabelled">Whether its language is the newest label of its focus's context history already (ticket 028).</param>
    /// <param name="followsDeletion">Whether the buffer has all its keys, the first typed after a Backspace deleted text before it (ADR-0043).</param>
    /// <param name="isUnproved">Whether nothing the buffer saw tells what stands right before it (ADR-0045).</param>
    /// <param name="isConverted">Whether it was converted automatically (ADR-0006 (a), ADR-0049).</param>
    /// <param name="isUndone">Whether the user undid a correction of it and it stays as typed (ADR-0050).</param>
    /// <param name="sentenceStart">Whether it is at a sentence start (ADR-0056).</param>
    internal Token(
        ReadOnlySpan<Keystroke> keys, BoundaryKind boundary, bool isIncomplete, bool isManual = false, bool isLabelled = false, bool followsDeletion = false,
        bool isUnproved = false, bool isConverted = false, bool isUndone = false, SentenceStart sentenceStart = SentenceStart.No)
    {
        Keys = keys;
        Boundary = boundary;
        IsIncomplete = isIncomplete;
        IsManual = isManual;
        IsLabelled = isLabelled;
        FollowsDeletion = followsDeletion;
        IsUnproved = isUnproved;
        IsConverted = isConverted;
        IsUndone = isUndone;
        SentenceStart = sentenceStart;
    }

    /// <summary>Whether the token is at a sentence start (CONTEXT; ADR-0056).</summary>
    internal SentenceStart SentenceStart { get; }

    /// <summary>
    /// Whether the user undid a correction of the token, or of the keys it began with, and the setting that corrects it again
    /// is off (ADR-0050): the as-typed text is the user's choice, so it is never decided automatically.
    /// </summary>
    internal bool IsUndone { get; }

    /// <summary>
    /// Whether the token was converted automatically (ADR-0006 (a)): since ADR-0049 a listed short word can be, and the
    /// retroactive pair of the word after it never takes it again.
    /// </summary>
    internal bool IsConverted { get; }

    /// <summary>The key sequence: the token's printable key-downs that the buffer kept, oldest first.</summary>
    internal ReadOnlySpan<Keystroke> Keys { get; }

    /// <summary>The word boundary that ended the token; <see cref="BoundaryKind.None"/> while it is typed, and when there is no token.</summary>
    internal BoundaryKind Boundary { get; }

    /// <summary>Whether the token is incomplete (CONTEXT): never converted automatically.</summary>
    internal bool IsIncomplete { get; }

    /// <summary>
    /// Whether the buffer has every key of the token and the first was typed after a Backspace that deleted text before it
    /// (ADR-0043): the token may join what is left of that text. Reading the text tells whether it stands alone; where it
    /// cannot be read, the token is incomplete unless the count of the Backspaces tells.
    /// </summary>
    internal bool FollowsDeletion { get; }

    /// <summary>
    /// Whether the token is unproved (CONTEXT, ADR-0045): its first key came where the buffer cannot tell the text around the
    /// caret, so the token may join other text. It is converted automatically only once the text was read.
    /// </summary>
    internal bool IsUnproved { get; }

    /// <summary>The token as a complete one, to decide on it before the text proves that it stands alone (ADR-0043).</summary>
    internal Token AsComplete() => new(Keys, Boundary, isIncomplete: false, IsManual, IsLabelled, isUndone: IsUndone, sentenceStart: SentenceStart);

    /// <summary>
    /// Whether the user converted the token manually (CONTEXT: manual conversion, ticket 028): the text is the user's
    /// choice, so it is never decided automatically.
    /// </summary>
    internal bool IsManual { get; }

    /// <summary>
    /// Whether a conversion cycle of the token recorded its language in the context history of its focus already (ticket
    /// 028), so that a later one replaces that label rather than adding one.
    /// </summary>
    internal bool IsLabelled { get; }

    /// <summary>
    /// Whether the token may be converted automatically, typed in a layout: it is complete, and none of its keys is a dead
    /// key there, since a dead key changes the next key and what the token typed is then unknown (ADR-0003: tokens with dead
    /// keys are not auto-converted in v1). A key the layout does not render is the decision policy's to judge.
    /// </summary>
    /// <param name="typedIn">The map of the layout the token was typed in.</param>
    /// <returns><see langword="true"/> when it may.</returns>
    internal bool IsAutoConvertibleIn(LayoutMap typedIn)
    {
        ArgumentNullException.ThrowIfNull(typedIn);
        if (IsIncomplete)
        {
            return false;
        }

        foreach (Keystroke key in Keys)
        {
            if (typedIn.Lookup(key.Code, key.Modifiers) is { IsDeadKey: true })
            {
                return false;
            }
        }

        return true;
    }
}
