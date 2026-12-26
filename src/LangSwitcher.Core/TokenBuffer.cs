using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The token buffer (CONTEXT, tickets 014 and 021), in memory only, never logged or persisted: the key sequence of the
/// token being typed, and the previous token, the one the last word boundary ended, with that boundary's kind, and the few
/// tokens before that one, for the short-word run (ADR-0057). Printable keys append, Backspace takes the
/// last key back, a word boundary ends the token; every buffer reset trigger empties all of them, while modifier-only presses and key-ups change nothing (ADR-0021). It buffers only for a classified focus that
/// is no password field (ADR-0010), and marks a token it did not see whole incomplete, or one in which the user switched
/// the layout (ticket 073). It gives the count of the hook's
/// spec table (tests/Shared/PrintableKeyCountSpec.cs, ticket 012).
/// </summary>
/// <remarks>It starts with no focus classified: nothing is buffered until a focus snapshot classifies one.</remarks>
internal sealed class TokenBuffer
{
    private const ModifierState ShortcutModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win;

    private Keystroke[] _keys = new Keystroke[16];
    private int _count;
    private bool _incomplete;
    private bool _manual;
    private bool _labelled;
    private bool _undone;

    private Keystroke[] _previousKeys = new Keystroke[16];
    private int _previousCount;
    private BoundaryKind _previousBoundary;
    private bool _previousIncomplete;
    private bool _previousManual;
    private bool _previousLabelled;
    private bool _previousFollowsDeletion;
    private bool _previousUnproved;
    private bool _previousConverted;
    private bool _previousUndone;
    private SentenceStart _previousSentenceStart;

    /// <summary>
    /// The tokens right before the previous one, the nearest first (ADR-0057): each has keys and was ended by the one Space
    /// between it and the next. At most as many as a short-word run has besides the previous token.
    /// </summary>
    private EndedToken[] _earlier = [];

    /// <summary>Whether the previous token's text on screen ends a sentence (ADR-0056).</summary>
    private bool _previousEndsSentence;

    /// <summary>How many Backspaces delete the previous token's text as it stands on screen; <see cref="Unknown"/> where that is not known.</summary>
    private int _previousShown = Unknown;

    /// <summary>
    /// The text on screen for the previous token, where the engine knows it (ADR-0076): as typed, or what it was corrected to; none
    /// once the Space before it was moved, as its keys are then no word of their own. Typed content: in memory only.
    /// </summary>
    private string? _previousText;

    /// <summary>
    /// Where the caret is after Backspaces with no key of the current token to take back (ADR-0043): how many more delete what
    /// is left of the previous token, 0 where it is gone, so that the token stands where that one began;
    /// <see cref="Unknown"/> within text the buffer never saw; null where no such Backspace came before the token.
    /// </summary>
    private int? _leftBefore;

    /// <summary>
    /// Whether the current token is unproved (ADR-0045): nothing the buffer saw tells what stands right before it, neither a
    /// word boundary nor the place of a deleted token that was proved itself. At first the caret may be anywhere.
    /// </summary>
    private bool _unproved = true;

    /// <summary>A count of characters the buffer cannot tell.</summary>
    private const int Unknown = -1;

    /// <summary>The focus context of the latest snapshot; the default value while the focus is not classified.</summary>
    private FocusContextId _focus;

    /// <summary>Whether keys are buffered: the focus is classified and no password field.</summary>
    private bool _buffering;

    /// <summary>Whether text the buffer cannot tell may be right before the current token's keys (ADR-0043).</summary>
    private bool MayJoinText => _leftBefore is not (null or 0);

    /// <summary>
    /// Whether the current token is at a sentence start (ADR-0056): after a previous token that Enter ended or whose text ends a
    /// sentence. Without a previous token, only reading the text tells.
    /// </summary>
    private SentenceStart SentenceStartOfCurrent =>
        _previousBoundary == BoundaryKind.None ? SentenceStart.WhereNothingIsBefore
        : _previousBoundary == BoundaryKind.Enter || _previousEndsSentence ? SentenceStart.Yes
        : SentenceStart.No;

    /// <summary>Whether a key is pressed with Ctrl, Alt or Win held (CONTEXT: shortcut).</summary>
    internal static bool IsShortcut(Keystroke keystroke) => (keystroke.Modifiers & ShortcutModifiers) != 0;

    /// <summary>The token being typed; its boundary is <see cref="BoundaryKind.None"/>.</summary>
    internal Token Current => new(_keys.AsSpan(0, _count), BoundaryKind.None, _incomplete || MayJoinText, _manual, _labelled, !_incomplete && _leftBefore is not null, _unproved, isUndone: _undone, sentenceStart: SentenceStartOfCurrent);

    /// <summary>
    /// The previous token: the one the last word boundary ended, with that boundary's kind, while only keys of the current
    /// token came after it (CONTEXT). Without one, its boundary is <see cref="BoundaryKind.None"/> and it has no keys.
    /// </summary>
    internal Token Previous =>
        new(_previousKeys.AsSpan(0, _previousCount), _previousBoundary, _previousIncomplete, _previousManual, _previousLabelled, _previousFollowsDeletion, _previousUnproved, _previousConverted, _previousUndone, _previousSentenceStart);

    /// <summary>Follows an input event of the keyboard source.</summary>
    /// <param name="inputEvent">The event.</param>
    /// <returns>Whether the event was a word boundary that ended the token, which is now the previous token.</returns>
    internal bool Apply(InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case KeystrokeEvent keystroke:
                return Apply(keystroke.Keystroke);

            // A boundary the gate held ends the token as one it passed does.
            case BoundaryHeld held:
                End(held.Keystroke.Kind.ToBoundaryKind());
                return true;

            // Applied only when the engine releases the Backspace to the target unchanged: no undo window was open, or the
            // undo did not happen. An undo puts the token back instead (Restore, ADR-0050).
            case UndoRequested:
                TakeBack();
                return false;

            // Buffer reset triggers (CONTEXT).
            case MouseDown or ForeignInput:
                Reset(incomplete: false);
                return false;

            // The platform sees the user's switch only once Windows has made it, which may be after keys typed after the
            // hotkey: the rest of a token being typed is incomplete, as after a focus change (decision of 2026-12-11).
            // With no key of it typed, the caret is where the Backspaces before it left it (ADR-0043).
            case LayoutChanged { IsUserInitiated: true }:
                (int? leftBefore, bool unproved) = _count == 0 ? (_leftBefore, _unproved) : (null, true);
                Reset(incomplete: _count > 0 || _incomplete);
                (_leftBefore, _unproved) = (leftBefore, unproved);
                return false;

            // The engine's own layout switch and a forced gate opening (which replays what the engine saw) change nothing.
            default:
                return false;
        }
    }

    /// <summary>
    /// Follows a focus snapshot. A snapshot of another focus context is a buffer reset trigger, and a focus that is not
    /// classified, or a password field, keeps nothing (ADR-0010). Either way, if keys of the token being typed came
    /// before the snapshot, the rest of that token is incomplete: they may have reached either focus, or the buffer has
    /// dropped them (decision of 2026-12-01). Another snapshot of the same focus that is still buffered changes nothing.
    /// </summary>
    /// <param name="snapshot">The snapshot; the default one for a focus that is not classified.</param>
    internal void Apply(FocusSnapshot snapshot) => Apply(snapshot, mayBuffer: true);

    /// <summary>
    /// Follows a focus snapshot, as <see cref="Apply(FocusSnapshot)"/> does, in a focus where the engine may forbid
    /// buffering: an excluded application or an elevated window keeps nothing either (ticket 031).
    /// </summary>
    /// <param name="snapshot">The snapshot; the default one for a focus that is not classified.</param>
    /// <param name="mayBuffer">Whether the engine allows buffering in that focus.</param>
    internal void Apply(FocusSnapshot snapshot, bool mayBuffer)
    {
        bool focusChanged = snapshot.Id != _focus;
        _focus = snapshot.Id;
        _buffering = mayBuffer && snapshot.Id != default && snapshot.PasswordStatus != PasswordStatus.Password;
        if (focusChanged || !_buffering)
        {
            Reset(incomplete: _count > 0 || _incomplete || MayJoinText);
        }
    }

    /// <summary>
    /// The platform inserted part of a plan (ticket 026): the text before the caret is unknown, so the previous token no
    /// longer stands for text one boundary away.
    /// </summary>
    internal void ForgetPrevious() => ClearPrevious();

    /// <summary>
    /// A fault while the engine handled an input (ticket 026): the buffer may not reflect the text, so it drops what it
    /// holds and the token after the fault is incomplete (decision of 2026-12-04).
    /// </summary>
    internal void ResetAfterFault() => Reset(incomplete: true);

    /// <summary>
    /// A copy of the current token's keys and of the tokens before it, taken before a boundary ends the current one, so that an
    /// undo can put both back (ADR-0050).
    /// </summary>
    internal Saved Save() => new()
    {
        Keys = _keys.AsSpan(0, _count).ToArray(),
        PreviousKeys = _previousKeys.AsSpan(0, _previousCount).ToArray(),
        PreviousBoundary = _previousBoundary,
        PreviousIncomplete = _previousIncomplete,
        PreviousManual = _previousManual,
        PreviousLabelled = _previousLabelled,
        PreviousFollowsDeletion = _previousFollowsDeletion,
        PreviousUnproved = _previousUnproved,
        PreviousConverted = _previousConverted,
        PreviousUndone = _previousUndone,
        PreviousShown = _previousShown,
        PreviousText = _previousText,
        PreviousSentenceStart = _previousSentenceStart,
        PreviousEndsSentence = _previousEndsSentence,
        Earlier = _earlier,
    };

    /// <summary>
    /// An undo put a corrected token's as-typed text back, without the Space that ended it (ADR-0050): the token is the current
    /// one again, with the tokens before it. It was corrected, so it stands alone; the correction's label is gone.
    /// </summary>
    /// <param name="saved">The buffer before the token's boundary.</param>
    /// <param name="undone">Whether the token stays as typed from now on, whatever keys join it.</param>
    internal void Restore(Saved saved, bool undone)
    {
        Fill(ref _keys, out _count, saved.Keys);
        Fill(ref _previousKeys, out _previousCount, saved.PreviousKeys);
        (_incomplete, _manual, _labelled, _undone, _leftBefore, _unproved) = (false, false, false, undone, null, false);
        (_previousBoundary, _previousIncomplete, _previousManual, _previousLabelled) = (saved.PreviousBoundary, saved.PreviousIncomplete, saved.PreviousManual, saved.PreviousLabelled);
        (_previousFollowsDeletion, _previousUnproved) = (saved.PreviousFollowsDeletion, saved.PreviousUnproved);
        (_previousConverted, _previousUndone, _previousShown) = (saved.PreviousConverted, saved.PreviousUndone, saved.PreviousShown);
        _previousText = saved.PreviousText;
        (_previousSentenceStart, _previousEndsSentence) = (saved.PreviousSentenceStart, saved.PreviousEndsSentence);
        _earlier = saved.Earlier;

        static void Fill(ref Keystroke[] memory, out int count, Keystroke[] keys)
        {
            if (memory.Length < keys.Length)
            {
                memory = new Keystroke[keys.Length];
            }

            keys.CopyTo(memory, 0);
            count = keys.Length;
        }
    }

    /// <summary>
    /// The current token's text was deleted whole (ADR-0051), as if its keys had been taken back one by one: the token typed
    /// next stands where it began.
    /// </summary>
    /// <param name="withPrevious">Whether the text and Space of the previous token, or of more tokens, were deleted with it, an undone pair's.</param>
    internal void DeleteCurrent(bool withPrevious)
    {
        (_count, _manual, _labelled, _undone) = (0, false, false, false);
        if (withPrevious)
        {
            ClearPrevious();
        }
    }

    /// <summary>
    /// Marks the current token, or the previous one, converted manually (ticket 028): it is never decided automatically.
    /// </summary>
    /// <param name="previous">Whether the previous token is meant.</param>
    internal void MarkManual(bool previous)
    {
        if (previous)
        {
            _previousManual = true;
        }
        else
        {
            _manual = true;
        }
    }

    /// <summary>
    /// Marks the previous token converted automatically (ADR-0006 (a), ADR-0049): a listed short word converted on its own is
    /// never taken again by the retroactive pair of the word after it.
    /// </summary>
    internal void MarkPreviousConverted() => _previousConverted = true;

    /// <summary>
    /// Marks the current token, or the previous one, labelled (ticket 028): its language is the newest label of the context
    /// history of its focus.
    /// </summary>
    /// <param name="previous">Whether the previous token is meant.</param>
    /// <param name="labelled">Whether it is: not once an undo removed its label (ADR-0043).</param>
    internal void MarkLabelled(bool previous, bool labelled = true)
    {
        if (previous)
        {
            _previousLabelled = labelled;
        }
        else
        {
            _labelled = labelled;
        }
    }

    /// <summary>
    /// The text that stands on screen for the previous token (ADR-0043): as typed, or what a correction, an undo or a manual
    /// conversion put in its place. Only its length is kept, so that Backspaces tell when the whole of it is gone, and whether it
    /// ends a sentence (ADR-0056).
    /// </summary>
    /// <param name="text">The text, without its boundary; null where it is not known.</param>
    internal void ShowPrevious(string? text)
    {
        _previousShown = text is null || text.AsSpan().ContainsAnyInRange('\uD800', '\uDFFF') ? Unknown : text.Length;
        _previousText = text;
        _previousEndsSentence = text is [.., '.' or '!' or '?' or '…'];
    }

    /// <summary>Forgets the text of the previous token, whose Space was moved (ADR-0076): its keys are no word, so the next token never moves a Space against them.</summary>
    internal void ForgetPreviousText() => _previousText = null;

    /// <summary>The text right before the previous token was read: it stands alone (ADR-0043, ADR-0045).</summary>
    internal void MarkPreviousComplete() => (_previousIncomplete, _previousFollowsDeletion, _previousUnproved) = (false, false, false);

    /// <summary>
    /// A manual conversion of the current token left its text unknown to the buffer (ticket 028; decision of 2026-12-04), or a
    /// selection's conversion typed text the buffer never saw (ticket 029): the buffer drops what it holds and the token
    /// after is incomplete, as after a fault.
    /// </summary>
    internal void ForgetCurrent() => Reset(incomplete: true);

    /// <summary>
    /// An undo from the journal's window changed the text before the caret (ticket 092): the buffer drops what it holds, as at
    /// a buffer reset trigger, and the token after is unproved (ADR-0045).
    /// </summary>
    internal void ForgetText() => Reset(incomplete: false);

    private bool Apply(Keystroke keystroke)
    {
        if (keystroke.Direction == KeyDirection.Up || keystroke.Kind.IsModifier())
        {
            return false;
        }

        // A shortcut is a buffer reset trigger, never a word boundary or a Backspace (CONTEXT).
        if (IsShortcut(keystroke))
        {
            Reset(incomplete: false);
            return false;
        }

        switch (keystroke.Kind)
        {
            case KeyKind.Printable:
                Append(keystroke);
                return false;
            case KeyKind.Backspace:
                TakeBack();
                return false;

            // A boundary the gate did not hold.
            case KeyKind.Space or KeyKind.Enter or KeyKind.Tab:
                End(keystroke.Kind.ToBoundaryKind());
                return true;

            // Navigation keys, Delete, Escape, function keys and the keys no layout map covers: buffer reset triggers.
            default:
                Reset(incomplete: false);
                return false;
        }
    }

    private void Append(Keystroke keystroke)
    {
        if (!_buffering)
        {
            // The key goes to the target without the buffer: the token is incomplete.
            _incomplete = true;
            return;
        }

        if (_count == _keys.Length)
        {
            Array.Resize(ref _keys, _keys.Length * 2);
        }

        _keys[_count++] = keystroke;
    }

    /// <summary>
    /// A Backspace takes the token's last key back. With none to take back, it deletes text before it: the keys after it may
    /// join what is left, and the previous token is no longer one boundary away (decision of 2026-12-01). Once the Space
    /// after a complete previous token and the whole of its text are gone, the token stands where that one began
    /// (ADR-0043), as proved as that one was (ADR-0045); one Backspace more deletes text the buffer never saw.
    /// </summary>
    private void TakeBack()
    {
        if (_count > 0)
        {
            // A token taken back to nothing is no token: what is typed next is not what was converted manually, or undone.
            if (--_count == 0)
            {
                (_manual, _labelled, _undone) = (false, false, false);
            }

            return;
        }

        if (_previousBoundary != BoundaryKind.None)
        {
            _unproved = _previousUnproved;
        }

        _leftBefore = _leftBefore switch
        {
            null => _previousBoundary == BoundaryKind.Space && !_previousIncomplete ? _previousShown : Unknown,
            > 0 and int left => left - 1,
            _ => Unknown,
        };
        ClearPrevious();
    }

    /// <summary>A word boundary ends the token, which becomes the previous token; the next one starts complete and proved.</summary>
    private void End(BoundaryKind boundary)
    {
        _earlier = _previousBoundary == BoundaryKind.Space && _previousCount > 0 && _count > 0
            ? [new EndedToken(Previous), .. _earlier.Take(RetroactivePair.MaxShortWords - 2)]
            : [];
        (_previousSentenceStart, _previousEndsSentence, _previousText) = (SentenceStartOfCurrent, false, null);
        (_keys, _previousKeys) = (_previousKeys, _keys);
        (_previousCount, _previousBoundary, _previousManual, _previousLabelled) = (_count, boundary, _manual, _labelled);
        (_previousIncomplete, _previousFollowsDeletion, _previousShown) = (_incomplete || MayJoinText, !_incomplete && _leftBefore is not null, Unknown);
        (_previousUnproved, _unproved, _previousConverted, _previousUndone) = (_unproved, false, false, _undone);
        (_count, _incomplete, _manual, _labelled, _undone, _leftBefore) = (0, false, false, false, false, null);
    }

    /// <summary>Empties the token and drops the previous one; the token after the reset is unproved (ADR-0045).</summary>
    /// <param name="incomplete">Whether the token after the reset is incomplete.</param>
    private void Reset(bool incomplete)
    {
        (_count, _incomplete, _manual, _labelled, _undone, _leftBefore, _unproved) = (0, incomplete, false, false, false, null, true);
        ClearPrevious();
    }

    private void ClearPrevious()
    {
        _earlier = [];
        (_previousCount, _previousBoundary, _previousManual, _previousLabelled) = (0, BoundaryKind.None, false, false);
        (_previousIncomplete, _previousFollowsDeletion, _previousShown, _previousUnproved, _previousConverted, _previousUndone) = (false, false, Unknown, false, false, false);
        (_previousSentenceStart, _previousEndsSentence, _previousText) = (SentenceStart.No, false, null);
    }

    /// <summary>What <see cref="Save"/> kept. Holds typed content: in memory only.</summary>
    internal sealed class Saved
    {
        internal required Keystroke[] Keys { get; init; }

        internal required Keystroke[] PreviousKeys { get; init; }

        internal required BoundaryKind PreviousBoundary { get; init; }

        internal required bool PreviousIncomplete { get; init; }

        internal required bool PreviousManual { get; init; }

        internal required bool PreviousLabelled { get; init; }

        internal required bool PreviousFollowsDeletion { get; init; }

        internal required bool PreviousUnproved { get; init; }

        internal required bool PreviousConverted { get; init; }

        internal required bool PreviousUndone { get; init; }

        internal required int PreviousShown { get; init; }

        /// <summary>The text on screen for the previous token (ADR-0076); none where the engine does not know it.</summary>
        internal required string? PreviousText { get; init; }

        internal required SentenceStart PreviousSentenceStart { get; init; }

        internal required bool PreviousEndsSentence { get; init; }

        /// <summary>The tokens before the previous one, the nearest first (ADR-0057).</summary>
        internal required EndedToken[] Earlier { get; init; }

        /// <summary>The previous token, a view of this copy.</summary>
        internal Token Previous =>
            new(PreviousKeys, PreviousBoundary, PreviousIncomplete, PreviousManual, PreviousLabelled, PreviousFollowsDeletion, PreviousUnproved, PreviousConverted, PreviousUndone, PreviousSentenceStart);
    }
}
