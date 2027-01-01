using System.Collections.Frozen;
using System.Diagnostics;
using System.Threading.Channels;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The engine (ARCHITECTURE §4.1, §5): a single-threaded actor that owns all engine state. It follows the keyboard
/// source's events and the focus context's snapshots in its token buffer, decides at every boundary the input gate
/// holds, and applies corrections through the ports. It runs on a thread the host gives it (<see cref="Run"/>); Core
/// starts no thread of its own.
/// </summary>
/// <remarks>
/// Ticket 014's slice: the token buffer, a tracer decision policy and the application of a correction (inject under the
/// closing, switch the layout, open the gate); ticket 015 times the decision, the injection and the switch
/// (<see cref="EngineMetric"/>); ticket 021 gives the buffer the focus, the previous token and incomplete tokens; ticket
/// 022 puts the token filter before the veto; ticket 023 makes the hard rules of the decision policy real (length, veto,
/// candidates, exceptions, eligibility), on the user data and the languages enabled in the settings; ticket 024 scores the
/// eligible texts against the as-typed text, with the threshold set of the focus the token was typed in, under its app
/// profile; ticket 025 keeps the context history of each focus context and
/// the last manual layout of each script, for the context prior and the same-script tie-break; ticket 026 applies a
/// correction in full (ARCHITECTURE §5.5): verification, injection, the layout switch and the opening, the correction
/// journal, the gate arming it publishes from the focus it follows, content-free counters of every no action and every
/// correction's outcome, and fail-open handling of a fault in any engine input; ticket 027 opens the undo window after a
/// correction whose boundary was Space (ARCHITECTURE §5.6, ADR-0025); ticket 028 adds manual conversion on double Right
/// Ctrl, with its conversion cycle, implicit learning and the "add last word to dictionary" command (ADR-0014, ADR-0027);
/// ticket 029 converts a selection, read on double Right Ctrl or copied through the clipboard by the "convert selection"
/// command (ADR-0025); ticket 030 adds the engine settings and the retroactive pair correction (ADR-0006), on by default since ADR-0061.
/// Ticket 031 adds the engine states (<see cref="State"/>, <see cref="StateChanged"/>, <see cref="Pause"/>), the app
/// profiles resolved for the focus followed, and the password policy of ADR-0024 (ARCHITECTURE §4.2, §6).
/// </remarks>
public sealed class Engine
{
    /// <summary>How long the engine waits for a layout switch to be confirmed (ARCHITECTURE §11.2).</summary>
    private static readonly TimeSpan _layoutSwitchTimeout = TimeSpan.FromMilliseconds(50);

    /// <summary>How long the engine waits for verification; no answer by then is no verification (ARCHITECTURE §11.2, ADR-0032).</summary>
    private static readonly TimeSpan _verificationTimeout = TimeSpan.FromMilliseconds(30);

    /// <summary>
    /// How long the engine waits for the selection on double Right Ctrl; no answer by then is no selection (ticket 029: the
    /// caller's deadline, as verification's, ADR-0032; spike 016 read it at p95 ≤ 4.6 ms).
    /// </summary>
    private static readonly TimeSpan _selectionTimeout = TimeSpan.FromMilliseconds(30);

    /// <summary>
    /// How long a selection takes to settle (ADR-0043, ticket 034): the deletion rule reads it this long after the last input
    /// that could change it. Measured: applications show a new selection through UI Automation within 24 ms, after a burst of
    /// nine presses within 55 ms; the slowest shows a typed letter after 79 ms (spike 016).
    /// </summary>
    private static readonly TimeSpan _selectionSettles = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// How long the engine waits for the clipboard's copy of the selection on the "convert selection" command; nothing by then
    /// is no selection (ticket 029; ticket 072 measures the copy).
    /// </summary>
    private static readonly TimeSpan _clipboardTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>How long the selection of a word addition may take to read (ADR-0073): the user waits for it, no key does.</summary>
    private static readonly TimeSpan _additionTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>How long the tray's menu may take to give the focus back to the field a word addition reads (ADR-0073).</summary>
    private static readonly TimeSpan _trayAdditionTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How long until the text before the caret is read again for the journal's window where the last reading gave no answer
    /// (ticket 092): a field that does not answer costs the engine 30 ms of each such time at most.
    /// </summary>
    private static readonly TimeSpan _journalReadsAgain = TimeSpan.FromMilliseconds(500);

    private readonly IKeyboardSource _keyboard;
    private readonly ILayoutService _layouts;
    private readonly IFocusContextProvider _focus;
    private readonly ITextInjector _injector;
    private readonly ITextVerifier _verifier;
    private readonly ISelectionReader _selection;
    private readonly IClipboardBridge _clipboard;
    private readonly ILexiconProvider _lexicons;
    private readonly IUserStore _userData;
    private readonly Thresholds _thresholds;

    /// <summary>The decision policy, made anew with the settings (ticket 093); the engine thread alone touches it.</summary>
    private DecisionPolicy _policy;
    private readonly IDiagnosticsSink _diagnostics;
    private readonly TimeProvider _time;
    private readonly TokenBuffer _buffer = new();
    private readonly ContextHistories _contextHistories;

    /// <summary>
    /// The last manual layout of each script, by the script's name (CONTEXT): the layout the user most recently switched to
    /// by themselves. In memory, global across focus contexts, for as long as the engine runs.
    /// </summary>
    private readonly Dictionary<string, ManualLayout> _lastManualLayouts = new(StringComparer.Ordinal);

    /// <summary>
    /// The place of each last manual layout's switch among the words, in <see cref="_words"/>: whether it was made for the message
    /// being written, or before it (ADR-0062).
    /// </summary>
    private readonly Dictionary<string, long> _manualSwitchedAt = new(StringComparer.Ordinal);

    /// <summary>
    /// Counts the word boundaries, and the clicks and shortcuts, which a word may have ended at without one (a message sent with
    /// the mouse or Ctrl+Enter): between two words of one message only their boundaries come.
    /// </summary>
    private long _words;

    /// <summary>The focus the engine follows: the latest snapshot, which the token buffer applied too.</summary>
    private FocusSnapshot _focusSnapshot;

    /// <summary>The app profiles (ticket 031): the built-in ones with the user's overrides.</summary>
    private AppProfiles _profiles;

    /// <summary>The app profile of the focus followed (ticket 031).</summary>
    private AppProfile _profile = AppProfile.Default;

    /// <summary>The engine's state machine (ticket 031).</summary>
    private readonly EngineStateMachine _states;

    /// <summary>The languages enabled in the settings, which the engine looks up when it starts: one without a pack degrades it.</summary>
    private string[] _enabledLanguages;

    /// <summary>Whether the engine decides with <see cref="Thresholds.Unavailable"/> (ticket 090): it is then Degraded.</summary>
    private readonly bool _thresholdsUnavailable;

    /// <summary>The state as <see cref="State"/> reads it from any thread: the <see cref="EngineState"/> value.</summary>
    private int _state;
    private readonly Channel<EngineInput> _inputs = Channel.CreateUnbounded<EngineInput>(new UnboundedChannelOptions { SingleReader = true });
    private int _started;

    /// <summary>The arming the engine published last; <see langword="null"/> before its first publication.</summary>
    private GateArming? _arming;

    /// <summary>The one-key words of a layout (<see cref="OneKeyWordsNow"/>), with what they were made of.</summary>
    private (LayoutId Current, IReadOnlyList<LayoutInfo>? Installed, string[]? Enabled, IReadOnlyList<ScanCode>? Keys) _oneKeyWords;

    /// <summary>The undo window open, if one is (ADR-0025, ticket 027), or the deletion window an undo opened (ADR-0051).</summary>
    private UndoWindow? _undoWindow;

    /// <summary>How many undo windows the engine opened: the last one's number.</summary>
    private long _undoWindows;

    /// <summary>
    /// The detector of the manual conversion hotkey's double tap (ADR-0014, ticket 028): double Right Ctrl by default, the key
    /// and the interval of the engine settings (ADR-0040).
    /// </summary>
    private ManualConversionHotkey _hotkey;

    /// <summary>The counters of implicit learning from manual conversions, in memory only (ADR-0027).</summary>
    private readonly LearningCounters _learning = new();

    /// <summary>The counters of ignored typo hints, in memory only (ADR-0027, ADR-0035, ticket 085).</summary>
    private readonly IgnoredHints _ignoredHints = new();

    /// <summary>
    /// The counters of undos, in memory only (ADR-0027, ADR-0043), where the user turned the rule of undos on; null where it is
    /// off, and an undo records nothing.
    /// </summary>
    private UndoCounters? _undos;

    /// <summary>Whether a token an undo put back may be corrected automatically again (ADR-0050).</summary>
    private bool _correctsUndone;

    /// <summary>How long the next undo window stays open after its correction (ADR-0053).</summary>
    private TimeSpan _undoWindowLength;

    /// <summary>How long after an undo the next Backspace deletes the undone text (ADR-0051); null where the user has that off.</summary>
    private TimeSpan? _deletionWindow;

    /// <summary>Whether the user turned the deletion rule on (ADR-0043, ticket 034).</summary>
    private bool _followsDeletion;

    /// <summary>The corrected word the deletion rule follows, while it does; always null where the rule is off.</summary>
    private CorrectedWord? _correctedWord;

    /// <summary>
    /// The policy a conversion cycle asks for its texts, typo texts included (ticket 085): it counts nothing and has no
    /// observer, as a manual conversion decides nothing.
    /// </summary>
    private DecisionPolicy _cyclePolicy;

    /// <summary>The typo hint pending, if one is (ticket 085).</summary>
    private PendingHint? _hint;

    /// <summary>
    /// The word of a hint the next token's first key ended, until that token is decided (ADR-0072): it counts as ignored unless
    /// that decision corrects it or brings its hint back.
    /// </summary>
    private TypoWord? _ignoredHint;

    /// <summary>The conversion cycle of a manual conversion, while one is open (ticket 028).</summary>
    private ConversionCycle? _cycle;

    /// <summary>The conversion cycle of a selection, while one is open (ticket 029); never open with <see cref="_cycle"/>.</summary>
    private SelectionCycle? _selectionCycle;

    /// <summary>
    /// The last focus followed whose selection could be read (ADR-0073): the field the user came from when the tray's menu,
    /// which has none, asks for its selected word.
    /// </summary>
    private FocusContextId _lastSelectableFocus;

    /// <summary>The word addition asked for from the tray's menu, until it ends (ADR-0073).</summary>
    private TrayAddition? _trayAddition;

    /// <summary>How many word additions the tray asked for: the last one's number.</summary>
    private long _trayAdditions;

    /// <summary>The last word (CONTEXT): the last finished token as it stands on screen; null where that is unknown.</summary>
    private LastWord? _lastWord;

    /// <summary>The journal as its window reads it from any thread (ticket 092).</summary>
    private volatile IReadOnlyList<JournalItem> _journalItems = [];

    /// <summary>Whether the journal's window is open (ticket 092).</summary>
    private bool _followsJournal;

    /// <summary>The entry last verified to stand right before the caret, while the journal's window is open (ADR-0028).</summary>
    private CorrectionJournalEntry? _undoable;

    /// <summary>Has the text before the caret read once the user's input has settled; made when the window first opens.</summary>
    private ITimer? _journalUndoDue;

    /// <summary>
    /// The correction journal: the last corrections, as many as the user chose (ADR-0054), in memory only; the engine thread
    /// alone touches it.
    /// </summary>
    internal CorrectionJournal Journal { get; private set; }

    /// <summary>The context histories of the focus contexts (ticket 025); the engine thread alone touches them.</summary>
    internal ContextHistories ContextHistories => _contextHistories;

    /// <summary>Creates the engine on its ports; it reports no diagnostics and reads no selection.</summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="focus">The focus context: keys are buffered only for a classified focus that is no password field.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="verifier">Verifies the text before the caret before a correction, where the focus lets it be read.</param>
    /// <param name="lexicons">The lexicons of the languages that have a pack.</param>
    /// <param name="userData">The user's own data: user lexicon and exceptions.</param>
    /// <param name="enabledLanguages">
    /// The languages enabled in the settings (BCP-47, e.g. <c>uk</c>): only their layouts are candidates. The engine keeps a
    /// copy of the set.
    /// </param>
    /// <param name="thresholds">The weights of the scores and the threshold sets (ADR-0023).</param>
    /// <exception cref="ArgumentNullException">A port, the user data, the set of enabled languages or the thresholds are null.</exception>
    public Engine(
        IKeyboardSource keyboard,
        ILayoutService layouts,
        IFocusContextProvider focus,
        ITextInjector injector,
        ITextVerifier verifier,
        ILexiconProvider lexicons,
        IUserStore userData,
        IReadOnlySet<string> enabledLanguages,
        Thresholds thresholds)
        : this(keyboard, layouts, focus, injector, verifier, lexicons, userData, enabledLanguages, thresholds, NoDiagnostics.Instance, TimeProvider.System)
    {
    }

    /// <summary>
    /// Creates the engine on its ports, reporting its latency (<see cref="EngineMetric"/>, ticket 015). It reads no selection:
    /// double Right Ctrl converts the last word only, and the "convert selection" command does nothing.
    /// </summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="focus">The focus context: keys are buffered only for a classified focus that is no password field.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="verifier">Verifies the text before the caret before a correction, where the focus lets it be read.</param>
    /// <param name="lexicons">The lexicons of the languages that have a pack.</param>
    /// <param name="userData">The user's own data: user lexicon and exceptions.</param>
    /// <param name="enabledLanguages">
    /// The languages enabled in the settings (BCP-47, e.g. <c>uk</c>): only their layouts are candidates. The engine keeps a
    /// copy of the set.
    /// </param>
    /// <param name="thresholds">The weights of the scores and the threshold sets (ADR-0023).</param>
    /// <param name="diagnostics">Where the engine's content-free durations go.</param>
    /// <param name="time">The clock the durations are measured on.</param>
    /// <exception cref="ArgumentNullException">
    /// A port, the user data, the set of enabled languages, the thresholds, the sink or the clock is null.
    /// </exception>
    public Engine(
        IKeyboardSource keyboard,
        ILayoutService layouts,
        IFocusContextProvider focus,
        ITextInjector injector,
        ITextVerifier verifier,
        ILexiconProvider lexicons,
        IUserStore userData,
        IReadOnlySet<string> enabledLanguages,
        Thresholds thresholds,
        IDiagnosticsSink diagnostics,
        TimeProvider time)
        : this(keyboard, layouts, focus, injector, verifier, NoSelection.Instance, NoSelection.Instance, lexicons, userData, enabledLanguages, thresholds, diagnostics, time)
    {
    }

    /// <summary>
    /// Creates the engine on its ports, the selection's included (ticket 029), reporting its latency
    /// (<see cref="EngineMetric"/>).
    /// </summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="focus">The focus context: keys are buffered only for a classified focus that is no password field.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="verifier">Verifies the text before the caret before a correction, where the focus lets it be read.</param>
    /// <param name="selection">Reads the selection on double Right Ctrl, where the focus lets it be read.</param>
    /// <param name="clipboard">Copies the selection for the "convert selection" command.</param>
    /// <param name="lexicons">The lexicons of the languages that have a pack.</param>
    /// <param name="userData">The user's own data: user lexicon and exceptions.</param>
    /// <param name="enabledLanguages">
    /// The languages enabled in the settings (BCP-47, e.g. <c>uk</c>): only their layouts are candidates. The engine keeps a
    /// copy of the set.
    /// </param>
    /// <param name="thresholds">The weights of the scores and the threshold sets (ADR-0023).</param>
    /// <param name="diagnostics">Where the engine's content-free durations go.</param>
    /// <param name="time">The clock the durations are measured on.</param>
    /// <param name="settings">The engine settings (ticket 030); <see cref="EngineSettings.Default"/> when null.</param>
    /// <exception cref="ArgumentNullException">
    /// A port, the user data, the set of enabled languages, the thresholds, the sink or the clock is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The settings' manual conversion key is neither Right Ctrl nor Right Shift, their double-tap interval is not positive, or
    /// their number of undos before an exception is below 1, their undo or deletion window is not 1 to 10 s, or their journal's
    /// size is not 1 to 500.
    /// </exception>
    public Engine(
        IKeyboardSource keyboard,
        ILayoutService layouts,
        IFocusContextProvider focus,
        ITextInjector injector,
        ITextVerifier verifier,
        ISelectionReader selection,
        IClipboardBridge clipboard,
        ILexiconProvider lexicons,
        IUserStore userData,
        IReadOnlySet<string> enabledLanguages,
        Thresholds thresholds,
        IDiagnosticsSink diagnostics,
        TimeProvider time,
        EngineSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(focus);
        ArgumentNullException.ThrowIfNull(injector);
        ArgumentNullException.ThrowIfNull(verifier);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(lexicons);
        ArgumentNullException.ThrowIfNull(userData);
        ArgumentNullException.ThrowIfNull(enabledLanguages);
        ArgumentNullException.ThrowIfNull(thresholds);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(time);
        _keyboard = keyboard;
        _layouts = layouts;
        _focus = focus;
        _injector = injector;
        _verifier = verifier;
        _selection = selection;
        _clipboard = clipboard;
        _lexicons = lexicons;
        _userData = userData;
        settings ??= EngineSettings.Default;
        Validate(settings);
        _thresholds = thresholds;
        _diagnostics = diagnostics;
        Journal = new CorrectionJournal(settings.JournalSize);
        _undoWindowLength = settings.UndoWindow;
        _correctsUndone = settings.CorrectsUndoneTokens;
        _deletionWindow = settings.DeletesUndoneText ? settings.DeletionWindow : null;
        _followsDeletion = settings.ExceptionAfterDeletion;
        _undos = settings.UndosBeforeException is int undos ? new UndoCounters(undos) : null;
        _hotkey = new ManualConversionHotkey(settings.ManualConversionKey, settings.DoubleTapInterval);
        _profiles = settings.Profiles ?? AppProfiles.BuiltIn;
        FrozenSet<string> enabled = enabledLanguages.ToFrozenSet(StringComparer.Ordinal);
        (_policy, _cyclePolicy) = PoliciesFor(enabled, settings);
        _enabledLanguages = [.. enabled];
        _thresholdsUnavailable = thresholds.IsUnavailable;

        // Whether a language has a pack is read on the engine thread, when the engine starts (ports are the engine thread's).
        _states = new EngineStateMachine(degraded: false);
        _state = (int)_states.State;
        _time = time;
        _contextHistories = new ContextHistories(time);
    }

    /// <summary>
    /// The "add last word to dictionary" command (ARCHITECTURE §5.6, ticket 028): adds the core of the last word, the last
    /// finished token as it stands on screen, to the user lexicon of its language (source <c>manual</c>). Nothing happens
    /// where that token was typed in a field with no positive evidence of no password field, or where its text or language
    /// is unknown. Safe to call from any thread: the command is an engine input, handled in order on the engine thread.
    /// </summary>
    public void AddLastWordToDictionary() => _ = _inputs.Writer.TryWrite(new AddLastWordCommand());

    /// <summary>
    /// The "add selected word to dictionary" command of the tray's menu (ADR-0073, ticket 115): once the focus is back in the
    /// last field whose selection could be read, within 1 s, the one word selected there joins the user lexicon (source
    /// <c>manual</c>); <see cref="WordAdditionChanged"/> tells what became of it. Safe to call from any thread: the command is
    /// an engine input, handled in order on the engine thread. The hotkey comes as <see cref="HotkeyPressed"/> among the keys
    /// and reads the selection at once.
    /// </summary>
    public void AddSelectionToDictionary() => _ = _inputs.Writer.TryWrite(new AddSelectionCommand());

    /// <summary>
    /// The user's answer to a word addition that needs its language (ADR-0073, ticket 115): the word joins the user lexicon of
    /// that language. Safe to call from any thread: the command is an engine input, handled in order on the engine thread.
    /// </summary>
    /// <param name="addition">The addition, as published.</param>
    /// <param name="language">One of its languages.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The addition needs no language, or the language is none of its.</exception>
    public void AddWordToDictionary(WordAddition addition, string language)
    {
        ArgumentNullException.ThrowIfNull(addition);
        ArgumentNullException.ThrowIfNull(language);
        if (addition is not { Outcome: WordAdditionOutcome.LanguageNeeded, Word: { } word } || !addition.Languages.Contains(language, StringComparer.Ordinal))
        {
            throw new ArgumentException("The addition does not ask for that language.", nameof(language));
        }

        _ = _inputs.Writer.TryWrite(new AddWordCommand(word, language));
    }

    /// <summary>
    /// Raised on the engine thread each time a word addition ends or needs the word's language (ADR-0073, ticket 115). A
    /// handler must return at once, as the engine waits for it; one that throws is counted
    /// (<see cref="NoActionReason.InternalError"/>) and the engine goes on. It holds typed content: never log it.
    /// </summary>
    public event EventHandler<WordAddition>? WordAdditionChanged;

    /// <summary>
    /// The explicit "convert selection" command (ARCHITECTURE §5.6, ADR-0014, ticket 029): converts the selection the
    /// clipboard bridge copies to the next target language, or, while a selection's conversion cycle is open, types its next
    /// text, as double Right Ctrl does. Nothing happens in a password field or a focus that is not classified, or where
    /// nothing is copied in time. Safe to call from any thread: the command is an engine input, handled in order on the
    /// engine thread.
    /// </summary>
    public void ConvertSelection() => _ = _inputs.Writer.TryWrite(new ConvertSelectionCommand());

    /// <summary>
    /// The "accept typo fix" command (ARCHITECTURE §5.7 step 7, ADR-0035, ticket 085): types the pending typo hint's text in
    /// place of its word, verified where the focus can read its text, and ends the hint; nothing happens without a hint. Safe
    /// to call from any thread: the command is an engine input, handled in order on the engine thread. Its hotkey comes as
    /// <see cref="HotkeyPressed"/> among the keys (ADR-0040).
    /// </summary>
    public void AcceptTypoFix() => _ = _inputs.Writer.TryWrite(new AcceptTypoFixCommand());

    /// <summary>
    /// "Never like this" on an entry of the correction journal (ADR-0035, ticket 085): a typo entry (a combined one included)
    /// records its typo exception, a layout entry its undo's exceptions, as the user's own rules (source <c>manual</c>); an
    /// undo records nothing. Safe to call from any thread: the command is an engine input, handled in order on the engine
    /// thread.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> is null.</exception>
    internal void NeverLikeThis(CorrectionJournalEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _ = _inputs.Writer.TryWrite(new NeverLikeThisCommand(entry));
    }

    /// <summary>
    /// "Never like this" on an entry of the correction journal's window (ticket 092): its exceptions become the user's own
    /// rules (source <c>manual</c>), and <see cref="JournalItems"/> then shows it as forbidden. Safe to call from any thread:
    /// the command is an engine input, handled in order on the engine thread.
    /// </summary>
    /// <param name="item">The entry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void NeverLikeThis(JournalItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        NeverLikeThis(item.Entry);
    }

    /// <summary>
    /// Undoes an entry from the correction journal's window (ADR-0028, ticket 092): the as-typed text takes the correction's
    /// place and the layout is switched back, only where the text before the caret is read once more and is the correction's,
    /// alone, in the focus it was made in; otherwise nothing happens. Safe to call from any thread: the command is an engine
    /// input, handled in order on the engine thread.
    /// </summary>
    /// <param name="item">The entry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void UndoFromJournal(JournalItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _ = _inputs.Writer.TryWrite(new UndoFromJournalCommand(item.Entry));
    }

    /// <summary>
    /// Whether the journal's window is open (ticket 092): only then the engine reads the text before the caret after the
    /// user's input has settled, to tell whether the last correction there can be undone (<see cref="JournalItem.CanUndo"/>).
    /// Safe to call from any thread: the command is an engine input, handled in order on the engine thread.
    /// </summary>
    /// <param name="follow">Whether to follow.</param>
    public void FollowJournal(bool follow) => _ = _inputs.Writer.TryWrite(new FollowJournalCommand(follow));

    /// <summary>
    /// Empties the correction journal (ADR-0054, ticket 107), which cannot be undone; the undo window of the last correction and
    /// the exceptions recorded stay. Safe to call from any thread: the command is an engine input, handled in order on the
    /// engine thread.
    /// </summary>
    public void ClearJournal() => _ = _inputs.Writer.TryWrite(new ClearJournalCommand());

    /// <summary>
    /// The correction journal's entries (ARCHITECTURE §10, ticket 092), newest first, as published last; safe to read from any
    /// thread. They hold typed content: never log them.
    /// </summary>
    public IReadOnlyList<JournalItem> JournalItems => _journalItems;

    /// <summary>
    /// Raised on the engine thread each time <see cref="JournalItems"/> changes (ticket 092). A handler must return at once, as
    /// the engine waits for it; one that throws is counted (<see cref="NoActionReason.InternalError"/>) and the engine goes on.
    /// </summary>
    public event EventHandler? JournalChanged;

    /// <summary>
    /// Raised on the engine thread each time the typo hint changes (ADR-0035, ARCHITECTURE §5.7 step 6, ticket 085): a hint
    /// when one is shown, <see langword="null"/> when it ends; for the tray. A hint belongs to the last word, the token a
    /// Space ended, and ends with the next token's first key, any buffer reset trigger, a Backspace, its acceptance, a manual
    /// conversion, a pause and the end of the run. A handler must return at once, as the engine waits for it; one that throws
    /// is counted (<see cref="NoActionReason.InternalError"/>) and the engine goes on. A hint holds typed content: never log it.
    /// </summary>
    public event EventHandler<TypoHint?>? TypoHintChanged;

    /// <summary>
    /// Pauses the engine (ARCHITECTURE §4.2, ticket 031): nothing is corrected automatically until <see cref="Resume"/>, and
    /// the gate is disarmed; manual conversion still works where the focus allows it (decision of 2026-12-04). Safe to call
    /// from any thread: the command is an engine input, handled in order on the engine thread.
    /// </summary>
    public void Pause() => _ = _inputs.Writer.TryWrite(new PauseCommand());

    /// <summary>
    /// Resumes the engine after <see cref="Pause"/>: its state is the focus's again. Safe to call from any thread: the command
    /// is an engine input, handled in order on the engine thread.
    /// </summary>
    public void Resume() => _ = _inputs.Writer.TryWrite(new ResumeCommand());

    /// <summary>
    /// Applies changed settings to the running engine (ticket 093): the enabled languages and the engine settings, as the
    /// settings window saves them. They hold from the next engine input on, as the decision policy, the app profiles, the
    /// manual conversion hotkey and the exception rules are made anew; whether an enabled language lacks a pack is looked up
    /// again. A smaller journal drops its oldest entries at once (ADR-0054). The journal otherwise, the context histories,
    /// the last word and the counters in memory stay; the counters of undos start again when their number changes. A typo hint
    /// ends where the enabled languages or the typo mode change, and the deletion rule stops following its word once it is
    /// turned off. Safe to call from any thread: the change is an engine input, handled in order on the engine thread.
    /// </summary>
    /// <param name="enabledLanguages">The languages enabled in the settings; the engine keeps a copy of the set.</param>
    /// <param name="settings">The engine settings.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The settings are invalid, as the constructor tells.</exception>
    public void ApplySettings(IReadOnlySet<string> enabledLanguages, EngineSettings settings)
    {
        ArgumentNullException.ThrowIfNull(enabledLanguages);
        ArgumentNullException.ThrowIfNull(settings);
        Validate(settings);
        _ = _inputs.Writer.TryWrite(new ApplySettingsCommand(enabledLanguages.ToFrozenSet(StringComparer.Ordinal), settings));
    }

    /// <summary>
    /// The engine's state (ARCHITECTURE §4.2, ticket 031), for the tray: as of the last engine input it handled. Before the
    /// engine runs, <see cref="EngineState.Active"/>, or <see cref="EngineState.Degraded"/> where a language enabled in the
    /// settings has no pack. Safe to read from any thread.
    /// </summary>
    public EngineState State => (EngineState)Volatile.Read(ref _state);

    /// <summary>
    /// Raised on the engine thread each time the engine's state changes (ticket 031), with the new state; a handler must
    /// return at once, as the engine waits for it. A handler that throws is counted
    /// (<see cref="NoActionReason.InternalError"/>) and the engine goes on.
    /// </summary>
    public event EventHandler<EngineState>? StateChanged;

    /// <summary>
    /// Raised on the engine thread after each automatic correction the platform applied (ticket 091), with its kind, once the
    /// gate was asked to open: what the tray's feedback follows (ARCHITECTURE §10). Not raised for an undo, a manual
    /// conversion or an accepted typo hint, which the user asked for. Content-free. A handler must return at once, as the
    /// engine waits for it; one that throws is counted (<see cref="NoActionReason.InternalError"/>) and the engine goes on.
    /// </summary>
    public event EventHandler<CorrectionKind>? Corrected;

    /// <summary>
    /// Runs the engine on the calling thread, which becomes the engine thread (CONTEXT), until the keyboard source's
    /// events end or <paramref name="cancellationToken"/> is cancelled. The engine handles its inputs on this thread,
    /// one at a time, a correction's awaited port calls included: their continuations come back to this thread, so no
    /// other thread touches engine state. A correction in progress when the token is cancelled is finished first. The
    /// engine follows the focus context while it runs: its current snapshot first, then each one it publishes, as an
    /// engine input in order with the keyboard events, and publishes the gate arming each snapshot calls for. When the run
    /// ends, however it ends, the engine disarms the gate: nothing decides on a held boundary any more (ADR-0016).
    /// </summary>
    /// <param name="cancellationToken">Stops the engine; <see cref="Run"/> then returns normally.</param>
    /// <exception cref="InvalidOperationException">The engine has run before: it runs once.</exception>
    /// <remarks>
    /// A fault while the engine handles an engine input (a port's or its own) is fail-open (ADR-0016, ticket 026): the gate
    /// is opened with what it holds for that input, the fault is counted (<see cref="NoActionReason.InternalError"/>), never
    /// its message, the token buffer starts afresh, and the engine goes on with the next input. A fault of the keyboard
    /// source's events ends the run and is rethrown here; the input gate's watchdog then replays what it holds, so no key
    /// is lost.
    /// </remarks>
    public void Run(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException("The engine runs once.");
        }

        SynchronizationContext? hostContext = SynchronizationContext.Current;
        var engineContext = new EngineSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(engineContext);

        // Followed before the current snapshot is read, so that none is missed; one published meanwhile comes as an
        // engine input ahead of every keyboard event, while the buffer is still empty.
        _focus.Changed += OnFocusChanged;
        try
        {
            FindMissingPacks();
            Follow(_focus.Current);
            Task loop = RunLoopAsync(cancellationToken);
            engineContext.RunUntilCompleted(loop);
            loop.GetAwaiter().GetResult();
        }
        finally
        {
            _focus.Changed -= OnFocusChanged;
            EndHint(ignored: false);
            SynchronizationContext.SetSynchronizationContext(hostContext);
            DisposeUndoWindow();
            ForgetCorrectedWord();
            _journalUndoDue?.Dispose();
            _keyboard.SetArming(default);
        }
    }

    /// <summary>The engine settings the constructor and <see cref="ApplySettings"/> refuse.</summary>
    private static void Validate(EngineSettings settings)
    {
        if (settings.ManualConversionKey is { } doubleTapKey && !ManualConversionHotkey.IsDoubleTapKey(doubleTapKey))
        {
            throw new ArgumentException("The manual conversion key is Right Ctrl or Right Shift, or none.", nameof(settings));
        }

        if (settings.DoubleTapInterval <= TimeSpan.Zero)
        {
            throw new ArgumentException("The double-tap interval is positive.", nameof(settings));
        }

        if (settings.UndosBeforeException is < 1)
        {
            throw new ArgumentException("An exception takes one undo or more.", nameof(settings));
        }

        if (IsOutOfRange(settings.UndoWindow))
        {
            throw new ArgumentException("The undo window is 1 to 10 s.", nameof(settings));
        }

        if (IsOutOfRange(settings.DeletionWindow))
        {
            throw new ArgumentException("The deletion window is 1 to 10 s.", nameof(settings));
        }

        if (settings.JournalSize is < 1 or > EngineSettings.MaxJournalSize)
        {
            throw new ArgumentException("The journal keeps 1 to 500 corrections.", nameof(settings));
        }

        static bool IsOutOfRange(TimeSpan window) => window < TimeSpan.FromSeconds(1) || window > TimeSpan.FromSeconds(10);
    }

    /// <summary>
    /// The decision policy, which counts and has the observer, and the conversion cycle's, which counts nothing (ticket 085),
    /// for the enabled languages and the settings.
    /// </summary>
    private (DecisionPolicy Policy, DecisionPolicy CyclePolicy) PoliciesFor(FrozenSet<string> enabled, EngineSettings settings) =>
        (new DecisionPolicy(_lexicons, _userData, enabled, _thresholds, _diagnostics, settings.RetroactivePairCorrection, settings.Observer, settings.TypoMode),
         new DecisionPolicy(_lexicons, _userData, enabled, _thresholds, NoDiagnostics.Instance, typoMode: settings.TypoMode));

    /// <summary>
    /// The settings changed (ticket 093): what the engine made of them is made anew, on the engine thread, and the state, the
    /// arming and the profile of the focus followed are published again.
    /// </summary>
    private void Apply(FrozenSet<string> enabled, EngineSettings settings)
    {
        bool languagesChanged = !enabled.SetEquals(_enabledLanguages);
        if (languagesChanged || settings.TypoMode != _policy.TypoMode)
        {
            EndHint(ignored: false);
        }

        (_policy, _cyclePolicy) = PoliciesFor(enabled, settings);
        _enabledLanguages = [.. enabled];
        _profiles = settings.Profiles ?? AppProfiles.BuiltIn;
        if (!_hotkey.Has(settings.ManualConversionKey, settings.DoubleTapInterval))
        {
            _hotkey = new ManualConversionHotkey(settings.ManualConversionKey, settings.DoubleTapInterval);
        }

        if (settings.UndosBeforeException != _undos?.Needed)
        {
            _undos = settings.UndosBeforeException is int undos ? new UndoCounters(undos) : null;
        }

        _undoWindowLength = settings.UndoWindow;
        _correctsUndone = settings.CorrectsUndoneTokens;
        _deletionWindow = settings.DeletesUndoneText ? settings.DeletionWindow : null;
        if (_deletionWindow is null && _undoWindow is { DeletesUndoneText: true })
        {
            DisposeUndoWindow();
        }

        _followsDeletion = settings.ExceptionAfterDeletion;
        if (!_followsDeletion)
        {
            ForgetCorrectedWord();
        }

        if (settings.JournalSize != Journal.Capacity)
        {
            ResizeTheJournal(settings.JournalSize);
        }

        if (languagesChanged)
        {
            FindMissingPacks();
        }

        // The profile of the focus followed may have changed, and with it the state and the arming.
        Follow(_focusSnapshot);
    }

    /// <summary>
    /// An enabled language without a pack makes the engine Degraded (ticket 031), as do unavailable thresholds (ticket 090);
    /// published with the first focus, and looked up again when the enabled languages change (ticket 093). A pack
    /// that failed to load gives neither its facts nor its character model; its lexicon is looked up only to decide. A fault
    /// while looking is counted and leaves the engine Degraded, as the packs cannot be told (fail-open, ADR-0016).
    /// </summary>
    private void FindMissingPacks()
    {
        bool missing;
        try
        {
            missing = _enabledLanguages.Any(language => _lexicons.LanguageInfoFor(language) is null || _lexicons.CharModelFor(language) is null);
        }
        catch (Exception)
        {
            _diagnostics.Count(NoActionReason.InternalError);
            missing = true;
        }

        if (missing || _thresholdsUnavailable)
        {
            _ = _states.Degrade();
        }
        else
        {
            _ = _states.Restore();
        }
    }

    /// <summary>The actor loop: the engine inputs in order, each handled to its end before the next one.</summary>
    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        Task pump = PumpKeyboardEventsAsync(cancellationToken);
        ChannelReader<EngineInput> inputs = _inputs.Reader;
        try
        {
            while (await inputs.WaitToReadAsync(cancellationToken))
            {
                while (!cancellationToken.IsCancellationRequested && inputs.TryRead(out EngineInput? input))
                {
                    try
                    {
                        await HandleAsync(input);
                    }
                    catch (Exception)
                    {
                        // Fail-open per input (ADR-0016): whatever went wrong, the typing goes on.
                        FailOpen(input);
                    }

                    FollowInputForTheJournal(input);
                }
            }

            // The events ended; a fault of the keyboard source surfaces here.
            await pump;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopped. The keyboard events end with the token too.
        }
    }

    /// <summary>Writes the keyboard source's events into the engine's channel, on the engine thread too.</summary>
    private async Task PumpKeyboardEventsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (InputEvent inputEvent in _keyboard.Events.WithCancellation(cancellationToken))
            {
                _ = _inputs.Writer.TryWrite(new KeyboardInput(inputEvent));
            }
        }
        finally
        {
            _ = _inputs.Writer.TryComplete();
        }
    }

    /// <summary>Queues a focus snapshot as an engine input; called on whichever thread the focus context provider reports on.</summary>
    private void OnFocusChanged(object? sender, FocusSnapshot snapshot) => _ = _inputs.Writer.TryWrite(new FocusInput(snapshot));

    private Task HandleAsync(EngineInput input)
    {
        if (input is KeyboardInput { Event: var keyboardEvent })
        {
            // What ends a conversion cycle: any non-modifier key-down, a held key and every buffer reset trigger (ticket 028).
            if (ClosesTheUndoWindow(keyboardEvent) || keyboardEvent is UndoRequested)
            {
                EndCycle();
            }

            if (!StepsTheUndoWindow(keyboardEvent) && ClosesTheUndoWindow(keyboardEvent))
            {
                CloseUndoWindow();
            }

            if (ClosesTheUndoWindow(keyboardEvent))
            {
                // More keys join an undone token, or take some of it back: it is no last word any more (ADR-0050).
                if (_lastWord is { IsUnfinished: true } && keyboardEvent is KeystrokeEvent)
                {
                    _lastWord = null;
                }

                // The same keys end a typo hint (ticket 085); the next token's first key leaves its word as typed.
                EndHint(ignored: IsTheNextTokensFirstKey(keyboardEvent));
            }

            if (keyboardEvent is KeystrokeEvent { Keystroke: { Kind: KeyKind.Backspace, Direction: KeyDirection.Down } })
            {
                ForgetTheLastWordIfDeleted();
            }

            // Anything but the next token's keys and its held boundary: no decision takes the word any more (ADR-0072).
            if (ClosesTheUndoWindow(keyboardEvent) && keyboardEvent is not BoundaryHeld and not KeystrokeEvent { Keystroke.Kind: KeyKind.Printable or KeyKind.Backspace })
            {
                CountIgnoredHint();
            }

            FollowCorrectedWord(keyboardEvent);
            if (_hotkey.Observe(keyboardEvent))
            {
                return ConvertManuallyAsync();
            }
        }

        switch (input)
        {
            case AddLastWordCommand:
                AddLastWord();
                return Task.CompletedTask;

            case AddSelectionCommand:
                AddSelectionFromTheTray();
                return Task.CompletedTask;

            case TrayAdditionSettled { Addition: var addition }:
                return ReadForTheTrayAsync(addition);

            case TrayAdditionExpired { Addition: var addition }:
                ExpireTrayAddition(addition);
                return Task.CompletedTask;

            case AddWordCommand { Word: var word, Language: var language }:
                AddWord(word, [language]);
                return Task.CompletedTask;

            case ConvertSelectionCommand:
                return ConvertSelectionAsync();

            case PauseCommand:
                PauseEngine();
                return Task.CompletedTask;

            case ResumeCommand:
                ResumeEngine();
                return Task.CompletedTask;

            case ApplySettingsCommand { EnabledLanguages: var enabled, Settings: var settings }:
                Apply(enabled, settings);
                return Task.CompletedTask;

            case AcceptTypoFixCommand:
                return AcceptTypoFixAsync();

            case NeverLikeThisCommand { Entry: var entry }:
                NeverLikeThisEntry(entry);
                return Task.CompletedTask;

            case UndoFromJournalCommand { Entry: var entry }:
                return UndoFromJournalAsync(entry);

            case FollowJournalCommand { Follow: var follow }:
                FollowTheJournal(follow);
                return Task.CompletedTask;

            case ClearJournalCommand:
                ClearTheJournal();
                return Task.CompletedTask;

            case JournalUndoDue:
                return FindUndoableAsync();

            case KeyboardInput { Event: HotkeyPressed { Hotkey: var hotkey } }:
                return OnHotkeyAsync(hotkey);

            case FocusInput { Snapshot: var snapshot }:
                Follow(snapshot);
                return Task.CompletedTask;

            case UndoWindowTimeout { Window: var window }:
                if (_undoWindow?.Number == window)
                {
                    CloseUndoWindow();
                }

                return Task.CompletedTask;

            case SelectionSettled { Settling: var settling }:
                return ReadSettledSelectionAsync(settling);

            case KeyboardInput { Event: BoundaryHeld boundary }:
                return DecideAndEndMessageAsync(boundary);

            case KeyboardInput { Event: UndoRequested undo }:
                if (_undoWindow is { } open)
                {
                    return open.DeletesUndoneText ? DeleteUndoneTextAsync(open, undo) : UndoAsync(open, undo);
                }

                // No undo window is open (the gate held the Backspace before the publication that ended undo pending reached
                // it): it goes to the target as typed.
                ReleaseBackspace(undo);
                return Task.CompletedTask;

            case KeyboardInput { Event: LayoutChanged { IsUserInitiated: true } change }:
                _ = _buffer.Apply(change);
                FollowManualSwitch(change.Layout);
                _contextHistories.ForgetTellingWords();
                return Task.CompletedTask;

            case KeyboardInput { Event: var inputEvent }:
                if (_buffer.Apply(inputEvent))
                {
                    FollowTokenEnded(_layouts.Current);
                    _words++;
                    if (inputEvent is KeystrokeEvent { Keystroke: var ending })
                    {
                        EndMessageAt(ending);
                    }
                }
                else if (inputEvent is MouseDown || (inputEvent is KeystrokeEvent { Keystroke: { Direction: KeyDirection.Down } key } && !key.Kind.IsModifier() && TokenBuffer.IsShortcut(key)))
                {
                    _words++;
                }

                return Task.CompletedTask;

            default:
                throw new UnreachableException($"An unknown engine input: {input.GetType().Name}.");
        }
    }

    /// <summary>
    /// A hotkey chord the keyboard source reported (ADR-0040): acted on as the matching command, in its place among the keys.
    /// It is no key: it ends no token, conversion cycle or undo window by itself.
    /// </summary>
    private Task OnHotkeyAsync(Hotkey hotkey)
    {
        switch (hotkey)
        {
            case Hotkey.ManualConversion:
                return ConvertManuallyAsync();

            case Hotkey.ConvertSelection:
                return ConvertSelectionAsync();

            case Hotkey.Pause:
                if (_states.State == EngineState.Paused)
                {
                    ResumeEngine();
                }
                else
                {
                    PauseEngine();
                }

                return Task.CompletedTask;

            case Hotkey.AddLastWord:
                AddLastWord();
                return Task.CompletedTask;

            case Hotkey.AcceptTypoFix:
                return AcceptTypoFixAsync();

            case Hotkey.AddSelection:
                return AddSelectionAsync();

            default:
                return Task.CompletedTask;
        }
    }

    /// <summary>The user's pause (ticket 031): automatic correction stops, and with it the undo window.</summary>
    private void PauseEngine()
    {
        if (_states.Pause())
        {
            // An undo, the deletion rule and a typo hint belong to automatic correction, which a pause stops.
            DisposeUndoWindow();
            ForgetCorrectedWord();
            EndHint(ignored: false);
            PublishArming();
        }

        PublishState();
    }

    /// <summary>The user's resume: the state is the focus's again.</summary>
    private void ResumeEngine()
    {
        _ = _states.Resume();
        PublishArming();
        PublishState();
    }

    /// <summary>
    /// After a fault while handling an input: counts it, content-free; lets the token buffer start afresh, since it may not
    /// reflect the text; and opens what the input closed, with its closing key, as for no action. An opening the engine
    /// made already, or the watchdog, makes this one stale, and a stale opening does nothing.
    /// </summary>
    private void FailOpen(EngineInput input)
    {
        _diagnostics.Count(NoActionReason.InternalError);
        _buffer.ResetAfterFault();
        (_cycle, _selectionCycle, _lastWord) = (null, null, null);
        _hotkey.Reset();
        ForgetCorrectedWord();
        EndHint(ignored: false);
        switch (input)
        {
            case KeyboardInput { Event: BoundaryHeld boundary }:
                OpenWithClosingKey(boundary.Epoch);
                break;
            case KeyboardInput { Event: UndoRequested undo }:
                OpenWithClosingKey(undo.Epoch);
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Follows a focus snapshot: its application's profile is resolved, the engine's state follows it (ticket 031), the
    /// token buffer applies it, the decisions until the next one are made in it, and the gate is armed for it or not.
    /// </summary>
    private void Follow(FocusSnapshot snapshot)
    {
        AppProfile profile = _profiles.For(snapshot.ProcessName);
        _ = _states.Follow(snapshot, profile);

        // A buffer reset trigger closes the undo window (ADR-0025): another focus context, or one that keeps nothing.
        if (snapshot.Id != _focusSnapshot.Id || snapshot.Id == default || snapshot.PasswordStatus == PasswordStatus.Password || !_states.FocusMayBuffer)
        {
            DisposeUndoWindow();
            ForgetCorrectedWord();
            EndCycle();
            _hotkey.Reset();
            EndHint(ignored: false);
            CountIgnoredHint();
        }

        _focusSnapshot = snapshot;
        _profile = profile;
        _buffer.Apply(snapshot, _states.FocusMayBuffer);
        PublishArming();
        PublishState();
        if (MayConvert() && snapshot.CanReadSelection)
        {
            _lastSelectableFocus = snapshot.Id;
            SettleTrayAddition();
        }
    }

    /// <summary>
    /// Publishes the engine's state where it differs from the one published last (ticket 031): for <see cref="State"/>,
    /// counted content-free, and raised as <see cref="StateChanged"/>; a handler's fault is counted and goes no further
    /// (ADR-0016).
    /// </summary>
    private void PublishState()
    {
        EngineState state = _states.State;
        if (state == State)
        {
            return;
        }

        Volatile.Write(ref _state, (int)state);
        _diagnostics.Count(state);
        try
        {
            StateChanged?.Invoke(this, state);
        }
        catch (Exception)
        {
            _diagnostics.Count(NoActionReason.InternalError);
        }
    }

    /// <summary>
    /// Publishes the gate arming the engine's state, the focus followed and the undo window call for (ADR-0021), where it
    /// differs from the last one: armed only in the states that correct automatically (<c>Active</c>, <c>Degraded</c>;
    /// ticket 031), for a classified focus with positive evidence of no password field, or with none either way where its
    /// app profile allows it (<c>passwordUnknown: allow</c>, ADR-0024); unarmed otherwise; undo pending while an undo
    /// window is open and its first Backspace was released (ADR-0025, ADR-0050), or a deletion window and the undo's Backspace
    /// was (ADR-0051). The hook counts the printable keys itself.
    /// </summary>
    private void PublishArming()
    {
        FocusSnapshot snapshot = _focusSnapshot;
        var arming = new GateArming(
            IsArmed: _states.CorrectsAutomatically && snapshot.Id != default && _profile.AllowsAutomaticCorrection(snapshot.PasswordStatus),
            IsUndoPending: _undoWindow is { Step: UndoStep.Pending });
        arming = arming with { OneKeyWords = arming.IsArmed ? OneKeyWordsNow() : null };
        if (_arming != arming)
        {
            _arming = arming;
            _keyboard.SetArming(arming);
        }
    }

    /// <summary>
    /// The one-key words of the current layout (ADR-0081). Asked at every key-down, which closes the undo window and publishes the arming: the list is made anew only where the layout, the installed
    /// layouts or the enabled languages changed, so that the same one is published only once.
    /// </summary>
    private IReadOnlyList<ScanCode>? OneKeyWordsNow()
    {
        IReadOnlyList<LayoutInfo> installed = _layouts.Installed;
        LayoutId current = _layouts.Current;
        if (_oneKeyWords.Current != current || !ReferenceEquals(_oneKeyWords.Installed, installed) || !ReferenceEquals(_oneKeyWords.Enabled, _enabledLanguages))
        {
            // None, until something changes, where the packs cannot be read: the arming is published all the same (ADR-0016).
            _oneKeyWords = (current, installed, _enabledLanguages, null);
            try
            {
                _oneKeyWords.Keys = installed.FirstOrDefault(layout => layout.Id == current) is { } layout ? OneKeyWords.Of(_lexicons, _enabledLanguages, layout, installed) : null;
            }
            catch (Exception)
            {
                _diagnostics.Count(NoActionReason.InternalError);
            }
        }

        return _oneKeyWords.Keys;
    }

    /// <summary>
    /// The user switched the layout by themselves: it becomes the last manual layout of its language's script (ADR-0026).
    /// A layout that is not installed, or whose language has no pack facts, is of no script the engine knows: it changes
    /// nothing.
    /// </summary>
    private void FollowManualSwitch(LayoutId layout)
    {
        if (_layouts.Installed.FirstOrDefault(installed => installed.Id == layout) is { } switchedTo
            && _lexicons.LanguageInfoFor(switchedTo.Language) is { } facts)
        {
            _lastManualLayouts[facts.Script] = new ManualLayout(layout);
            _manualSwitchedAt[facts.Script] = _words;
        }
    }

    /// <summary>Decides on the token a held boundary ended; then the message ends, where the boundary was its Enter (ADR-0062), whatever became of the decision.</summary>
    private async Task DecideAndEndMessageAsync(BoundaryHeld boundary)
    {
        try
        {
            await DecideAsync(boundary);
        }
        finally
        {
            CountIgnoredHint();
            _words++;
            EndMessageAt(boundary.Keystroke);
        }
    }

    /// <summary>Ends the message at its Enter (ADR-0062). Shift+Enter is a new line of the same message, and Tab ends none.</summary>
    private void EndMessageAt(Keystroke boundary)
    {
        if (boundary.Kind == KeyKind.Enter && (boundary.Modifiers & ModifierState.Shift) == 0)
        {
            EndMessage(_words);
        }
    }

    /// <summary>
    /// The message written in the focus followed ended (ADR-0062): the context history drops its labels, and the last manual
    /// layouts switched to before the next one say nothing about the language any more.
    /// </summary>
    /// <param name="nextStart">Where the next message starts, in <see cref="_words"/>.</param>
    /// <param name="labelled">How many words of the next message have a label already: the newest, which stay.</param>
    private void EndMessage(long nextStart, int labelled = 0)
    {
        _contextHistories.End(_focusSnapshot.Id, labelled);
        foreach (string script in ScriptsSwitchedBefore(nextStart))
        {
            _lastManualLayouts[script] = _lastManualLayouts[script] with { TellsLanguage = false };
        }
    }

    /// <summary>The scripts whose last manual layout still tells the language, though the user switched to it before a place in <see cref="_words"/>.</summary>
    private string[] ScriptsSwitchedBefore(long place) =>
        [.. _lastManualLayouts.Where(manual => manual.Value.TellsLanguage && _manualSwitchedAt[manual.Key] < place).Select(manual => manual.Key)];

    /// <summary>
    /// Finds out whether the token just ended begins a message although no Enter ended the one before (ADR-0062: it was sent with
    /// the mouse or Ctrl+Enter, another chat was opened in the same element, the text was deleted whole): where the buffer
    /// has nothing before the token but words of one key, whose boundaries the gate does not hold, the verifier is asked whether
    /// they and the token are all the text before the caret. Then the message before ends; a line break before them ends none (ADR-0062, ADR-0064). Asked only where the text can be
    /// read and there is something to end.
    /// </summary>
    /// <returns>The text asked about, and where it starts; none where nothing was asked.</returns>
    private async Task<(string Text, TextPlace Place)?> FindMessageStartAsync(TokenBuffer.Saved saved, LayoutId current, FocusSnapshot focus)
    {
        if (!focus.CanReadText || MapOf(current) is not { } map || FirstWordsOf(saved, _buffer.Previous, map) is not var (text, before, labelled))
        {
            return null;
        }

        long start = _words - before;
        if (_contextHistories.LanguagesOf(focus.Id).Count <= labelled && ScriptsSwitchedBefore(start).Length == 0)
        {
            return null;
        }

        TextPlace place = await PlaceAsync(text);
        if (place == TextPlace.TextStart)
        {
            EndMessage(start, labelled);
        }

        return (text, place);
    }

    /// <summary>
    /// The text of the token just ended with the words of one key before it, each a Space from the next, where the buffer has
    /// nothing before those; none where it has, or lost what it had.
    /// </summary>
    /// <returns>The text as typed, how many words are before the token, and how many of them all have a label.</returns>
    private static (string Text, int Before, int Labelled)? FirstWordsOf(TokenBuffer.Saved saved, Token ended, LayoutMap map)
    {
        if (Rendering.Render(ended.Keys, map) is not { Length: > 0 } text)
        {
            return null;
        }

        int before = 0;
        int labelled = ended.IsLabelled ? 1 : 0;
        Token first = ended;
        while (first.SentenceStart != SentenceStart.WhereNothingIsBefore)
        {
            if (before > saved.Earlier.Length)
            {
                return null;
            }

            first = before == 0 ? saved.Previous : saved.Earlier[before - 1].Token;
            if (first.Boundary != BoundaryKind.Space || first.Keys.Length != 1 || Rendering.Render(first.Keys, map) is not { } word)
            {
                return null;
            }

            text = $"{word} {text}";
            labelled += first.IsLabelled ? 1 : 0;
            before++;
        }

        return (text, before, labelled);
    }

    /// <summary>
    /// Decides on the token the held boundary ended, in the focus it was typed in: a change of focus ends the token (ticket
    /// 021), with that focus context's history and the last manual layouts (ticket 025), and applies a conversion
    /// (ARCHITECTURE §5.5, ticket 026). Every no action is counted by its reason; a token vetoed as a word of the current
    /// language records that language in the context history (ADR-0026), a telling word its own (ADR-0079). The decision is timed (<see cref="EngineMetric"/>,
    /// ticket 015).
    /// </summary>
    private async Task DecideAsync(BoundaryHeld boundary)
    {
        long decisionStart = _time.GetTimestamp();

        // The token before this one is the buffer's previous token until the boundary ends this one: the retroactive pair's
        // short word (ticket 030), with the tokens before it (ADR-0057), and the typo stage's sentence start (ticket
        // 081). A copy, since the buffer reuses its memory;
        // an undo of the correction puts it back (ADR-0050).
        TokenBuffer.Saved saved = _buffer.Save();

        // The held boundary ends the token: the buffer keeps it as its previous token, with the boundary's kind.
        _ = _buffer.Apply(boundary);
        FocusSnapshot focus = _focusSnapshot;
        LayoutId current = _layouts.Current;
        FollowTokenEnded(current);

        // A boundary the gate held before it learnt of the state (ticket 031).
        if (!_states.CorrectsAutomatically)
        {
            NoAction(NoActionReason.NotActive, boundary.Epoch);
            return;
        }

        // The message before may have ended without Enter (ADR-0062). The reading is no part of the decision's time.
        long readingStart = _time.GetTimestamp();
        (string Text, TextPlace Place)? read = await FindMessageStartAsync(saved, current, focus);
        decisionStart += _time.GetTimestamp() - readingStart;

        // A token typed after a deletion that is incomplete until the text, where it can be read, proves that it stands alone
        // (ADR-0043) is decided as a complete one; anything else it might get (a hint, a label) is not proved, so it gets none.
        Token ended = _buffer.Previous;
        bool incomplete = ended.IsIncomplete && ended.FollowsDeletion && focus.CanReadText;
        IReadOnlyList<LayoutInfo> installed = _layouts.Installed;
        Decision decision = _policy.Decide(
            incomplete ? ended.AsComplete() : ended, current, installed, focus, _profile, _contextHistories.LanguagesOf(focus.Id), _lastManualLayouts, saved.Previous, saved.Earlier, saved.PreviousText, _contextHistories.HasTellingWord(focus.Id));
        if (incomplete && decision is not Decision.Convert)
        {
            decision = new Decision.NoAction(NoActionReason.Incomplete);
        }

        // What an undo of a conversion would forbid is read off the token while it is the buffer's (ticket 027), with the
        // short words' of a retroactive pair (ticket 030); a combined correction names its layout exceptions (ticket 083).
        IReadOnlyList<UndoException> undoExceptions = UndoExceptionsOf(decision, current, installed);
        bool unproved = ended.IsUnproved;
        _diagnostics.RecordDuration(EngineMetric.Decision, _time.GetElapsedTime(decisionStart));

        // A conversion that is right only where nothing is before the text in its line (ADR-0056, ADR-0064), or where the text stands alone
        // (ADR-0058), and that another decision replaces otherwise: reading the text tells.
        bool isRead = false;
        if (decision is Decision.Convert { Otherwise: { } otherwise } first)
        {
            IReadOnlyList<UndoException> otherwiseExceptions = UndoExceptionsOf(otherwise, current, installed);
            string expected = first.Plan.ExpectedText;
            isRead = first.Place == RequiredPlace.StartsALine
                ? StartsALine(read is var (text, place) && text == expected ? place : focus.CanReadText ? await PlaceAsync(expected) : TextPlace.Unknown)
                : (read is { } known && known.Text == expected && StartsALine(known.Place))
                    || (focus.CanReadText && await VerifyAsync(expected, standsAlone: true) == VerifyResult.Ok);
            if (!isRead)
            {
                (decision, undoExceptions) = (incomplete && otherwise is not Decision.Convert ? new Decision.NoAction(NoActionReason.Incomplete) : otherwise, otherwiseExceptions);
            }
        }

        switch (decision)
        {
            case Decision.Convert convert:
                unproved |= convert.Pair is { IsUnproved: true };
                isRead |= read is { } known && StartsALine(known.Place) && known.Text == convert.Plan.ExpectedText;
                await ConvertAsync(convert, boundary.Epoch, focus, installed.First(layout => layout.Id == current), undoExceptions, unproved, incomplete, isRead, saved);
                return;

            case Decision.Hint hint:
                // The hint of the word before was not ignored: it comes back for both words (ADR-0076).
                if (hint.MovesSpace && _ignoredHint == hint.Word)
                {
                    _ignoredHint = null;
                }

                // The text stays as typed. A hint belongs to the last word while it can be replaced: never after Enter or
                // Tab (ADR-0025, ADR-0035).
                ShowHint(hint, focus);
                NoAction(hint.Reason, boundary.Epoch);
                return;

            case Decision.NoAction { Reason: var reason }:
                if (reason == NoActionReason.Veto)
                {
                    // The policy vetoes a word of the current layout's language only where that layout is installed.
                    _contextHistories.Record(focus.Id, installed.First(layout => layout.Id == current).Language);
                    _buffer.MarkLabelled(previous: true);
                }
                else if (reason == NoActionReason.OtherLanguageWord && _policy.LanguageToldBy(_buffer.Previous.Keys, installed.First(layout => layout.Id == current), installed) is { } told)
                {
                    _contextHistories.Record(focus.Id, told, ofTellingWord: true);
                    _buffer.MarkLabelled(previous: true);
                }

                NoAction(reason, boundary.Epoch);
                return;

            default:
                throw new UnreachableException($"An unknown decision: {decision.GetType().Name}.");
        }
    }

    /// <summary>What an undo of a conversion would forbid, read off the token while it is the buffer's previous one; none for any other decision.</summary>
    private IReadOnlyList<UndoException> UndoExceptionsOf(Decision decision, LayoutId current, IReadOnlyList<LayoutInfo> installed) =>
        decision is Decision.Convert conversion
            ? [.. conversion.CombinedExceptions ?? _policy.UndoExceptionsFor(_buffer.Previous, current, installed, conversion.TokenText), .. conversion.Pair?.UndoExceptions ?? []]
            : [];

    /// <summary>
    /// Applies a conversion (ARCHITECTURE §5.5): verifies that the text it replaces stands alone before the caret (ADR-0045),
    /// where the focus lets it be read; injects
    /// the plan under the boundary's closing; when the platform applied it, records its target language in the context
    /// history (where the decision names one), switches the layout, records the correction in the journal and opens the
    /// gate without the closing key (the plan re-emitted it), for the new layout if the switch was confirmed. Verification
    /// that mismatches aborts; verification that cannot tell aborts a conversion the verified set decided, since only the
    /// unverified set may decide without it. A plan the platform did not apply opens the gate with the closing key, which
    /// stays the gate's to replay unless the plan took its place (ticket 013). Verification, the injection and the switch
    /// are timed, each over its own span. A correction whose boundary was Space opens the undo window before the gate
    /// opens (ADR-0025, ticket 027), with the buffer as it was before that Space (<paramref name="saved"/>, ADR-0050). A token that is
    /// <paramref name="unproved"/>, or <paramref name="incomplete"/> until it is read (ADR-0043), converts only once the text
    /// was read. Text already read, as standing alone or as all there is before the caret (<paramref name="isRead"/>, ADR-0056, ADR-0058), is not read again.
    /// </summary>
    private async Task ConvertAsync(
        Decision.Convert conversion, GateEpoch epoch, FocusSnapshot focus, LayoutInfo current, IReadOnlyList<UndoException> undoExceptions, bool unproved, bool incomplete, bool isRead, TokenBuffer.Saved saved)
    {
        ReplacementPlan plan = conversion.Plan;
        VerifyResult verification = isRead ? VerifyResult.Ok
            : focus.CanReadText ? await VerifyAsync(plan.ExpectedText, standsAlone: true)
            : VerifyResult.Unavailable;
        if (incomplete && verification != VerifyResult.Ok)
        {
            NoAction(NoActionReason.Incomplete, epoch);
            return;
        }

        if (verification == VerifyResult.Mismatch || (verification != VerifyResult.Ok && (conversion.NeedsVerification || unproved)))
        {
            NoAction(verification == VerifyResult.Mismatch ? NoActionReason.VerifyMismatch : NoActionReason.VerifyUnavailable, epoch);
            return;
        }

        long injectionStart = _time.GetTimestamp();
        InjectionResult injection = await _injector.ApplyAsync(plan, epoch);
        _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
        switch (injection.Status)
        {
            case InjectionStatus.Applied:
                _diagnostics.Count(CorrectionOutcome.Applied);
                LanguageLabel? label = null;
                List<LanguageLabel> replaced = [];
                if (conversion.TargetLanguage is { } targetLanguage)
                {
                    // The words taken were labelled as they were typed (ADR-0080).
                    while (replaced.Count < conversion.LabelsReplaced && _contextHistories.RemoveNewest(focus.Id) is { } ofWord)
                    {
                        replaced.Add(ofWord);
                    }

                    label = _contextHistories.Record(focus.Id, targetLanguage, conversion.OfTellingWord);
                    _buffer.MarkLabelled(previous: true);
                }

                _buffer.MarkPreviousComplete();
                _buffer.MarkPreviousConverted();

                _buffer.ShowPrevious(conversion.TokenText);
                if (conversion.ThresholdSet == ThresholdSetId.SpaceAuto)
                {
                    _buffer.ForgetPreviousText();
                }

                _lastWord = ShownAfterCorrection(plan.TargetLayout, conversion.TokenText, conversion.TargetLanguage, focus);

                bool switched = plan.TargetLayout is LayoutId target && await SwitchAsync(target);
                if (plan.TargetLayout is not null && !switched)
                {
                    _diagnostics.Count(CorrectionOutcome.SwitchUnconfirmed);
                }

                var correction = new CorrectionJournalEntry(
                    _time.GetUtcNow(),
                    focus.Id,
                    current.Id,
                    current.Language,
                    conversion.TargetLanguage,
                    plan.TargetLayout,
                    switched,
                    plan.ExpectedText,
                    plan.Text,
                    plan.Boundary,
                    undoExceptions,
                    IsUndo: false,
                    Kind: conversion.Kind,
                    TypoException: conversion.TypoException,
                    Label: label,
                    LabelsReplaced: replaced.Count > 0 ? replaced : null);
                RecordInJournal(correction);

                // The mistyped word before it was not ignored: it was corrected too (ADR-0072, ADR-0076), or its hint comes back for both.
                if (_ignoredHint is { } mistyped && (mistyped == conversion.TypoException || mistyped == conversion.HintAfter?.Word))
                {
                    _ignoredHint = null;
                }

                if (conversion.HintAfter is { } hint)
                {
                    ShowHint(hint, focus);
                }

                if (plan.Boundary == BoundaryKind.Space)
                {
                    OpenUndoWindow(new UndoWindow(++_undoWindows, correction, saved, IsPair: conversion.Pair is not null), _undoWindowLength);

                    // A retroactive pair is several words: which of them a deletion means is not certain (ADR-0043).
                    if (_followsDeletion && conversion.Pair is null)
                    {
                        _correctedWord = new CorrectedWord(correction);
                    }
                }

                _keyboard.OpenGate(new GateRelease(epoch, ReplayClosingKey: false, switched ? plan.TargetLayout : null));
                PublishCorrected(conversion.Kind);
                return;

            case InjectionStatus.GateTimeout:
                // The watchdog replayed everything already: the opening does nothing.
                NoAction(NoActionReason.GateTimeout, epoch);
                return;

            case InjectionStatus.Partial:
                // The text before the caret is unknown (decision of 2026-12-04): nothing is recorded and the layout kept.
                _diagnostics.Count(CorrectionOutcome.Partial);
                _buffer.ForgetPrevious();
                _lastWord = null;
                OpenWithClosingKey(epoch);
                return;

            default:
                _diagnostics.Count(CorrectionOutcome.NotInserted);
                OpenWithClosingKey(epoch);
                return;
        }
    }

    /// <summary>
    /// Undoes a correction (ARCHITECTURE §5.6, ADR-0025, ADR-0050): the second Backspace in its undo window, which the gate
    /// held, takes back the correction's text, whose Space the first one deleted, and types the as-typed text, under the
    /// Backspace's closing, in its place; the layout the correction switched from is switched back to; the correction's label
    /// is removed from the context history; the undo is journalled. It records no exception unless the user turned the rule of
    /// undos on (ADR-0043): then the undo that rule asks for records every exception the correction's text calls for (source
    /// <c>undo</c>). Where the focus can read its text, verification that mismatches (the
    /// application changed the text) releases the Backspace as typed; one that cannot tell does not stop the undo
    /// (decisions of 2026-12-04): nothing came between the correction and the Backspace. A plan the platform did not apply
    /// releases the Backspace too. After an undo the token buffer is as it was before the Space: the as-typed token is the
    /// current one, which stays as typed unless the setting corrects it again; then the gate learns how many keys it has. A
    /// layout that could not be restored leaves the token's keys no rendering of the text: it is forgotten. Otherwise the undo
    /// opens the deletion window, where the user turned it on (ADR-0051).
    /// </summary>
    private async Task UndoAsync(UndoWindow window, UndoRequested undo)
    {
        CorrectionJournalEntry correction = window.Correction;

        // An undo window is used once.
        CloseUndoWindow();
        FocusSnapshot focus = _focusSnapshot;
        LayoutId before = _layouts.Current;
        LayoutId? restored = correction.TargetLayout is null ? null : correction.SourceLayout;
        var plan = new ReplacementPlan(
            correction.Text.Length, correction.AsTyped, BoundaryKind.None, restored, expectedText: correction.Text);
        if (!await ReplacesTheBackspaceAsync(plan, undo))
        {
            return;
        }

        _diagnostics.Count(CorrectionOutcome.Undone);
        bool switched = restored is LayoutId source && await SwitchAsync(source);
        if (restored is not null && !switched)
        {
            _diagnostics.Count(CorrectionOutcome.SwitchUnconfirmed);
        }

        CountUndo(correction);
        if (correction.Label is { } label)
        {
            // The correction recorded its target language (ticket 025): the same keys are decided again as they were before it.
            _contextHistories.Remove(focus.Id, label, correction.LabelsReplaced);
        }

        // The as-typed text is on screen again (ticket 028), and its token the current one (ADR-0050).
        Keystroke[] keys = window.Before.Keys;
        _lastWord = _layouts.Installed.FirstOrDefault(layout => layout.Id == correction.SourceLayout) is { } sourceLayout
            ? new LastWord(keys, sourceLayout, correction.SourceLanguage, focus.PasswordStatus, IsUnfinished: true)
            : null;
        bool known = restored is null || switched;
        if (known)
        {
            _buffer.Restore(window.Before, undone: !_correctsUndone);
            if (_deletionWindow is TimeSpan length)
            {
                // The undo's Backspace is still down as far as the engine knows: the deletion is pending from its release on.
                OpenUndoWindow(window with { Number = ++_undoWindows, DeletesUndoneText = true, Step = UndoStep.BackspaceDown }, length);
            }
        }
        else
        {
            _buffer.ForgetCurrent();
        }

        RecordInJournal(UndoOf(correction, before, restored, switched) with { Boundary = BoundaryKind.None });
        _keyboard.OpenGate(new GateRelease(
            undo.Epoch, ReplayClosingKey: false, switched ? restored : null, TokenKeys: known && _correctsUndone ? keys.Length : 0));
    }

    /// <summary>
    /// Deletes the undone text (ADR-0051, ticket 109): the next Backspace after an undo, which the gate held, takes back the
    /// whole as-typed text the undo put back, every word of a retroactive pair, and types nothing; the layout stays. The token
    /// typed there is decided as the first time. It counts for no rule and is not journalled. Verified as an undo is.
    /// </summary>
    private async Task DeleteUndoneTextAsync(UndoWindow window, UndoRequested request)
    {
        CloseUndoWindow();

        // The undone token is the last word until some of it is taken back, by the plan or by the Backspace released.
        _lastWord = null;
        string undone = window.Correction.AsTyped;
        var plan = new ReplacementPlan(undone.Length, string.Empty, BoundaryKind.None, targetLayout: null, expectedText: undone);
        if (!await ReplacesTheBackspaceAsync(plan, request))
        {
            return;
        }

        _diagnostics.Count(CorrectionOutcome.UndoneTextDeleted);
        _buffer.DeleteCurrent(withPrevious: window.IsPair);
        _keyboard.OpenGate(new GateRelease(request.Epoch, ReplayClosingKey: false, Layout: null));
    }

    /// <summary>
    /// Injects a plan in the place of a Backspace the gate held as an undo request, verified first where the focus can read its
    /// text. Whether the platform applied it; the gate is then still to open. Otherwise the Backspace was released as typed, or
    /// the text is unknown after a plan inserted in part, and the gate is open.
    /// </summary>
    private async Task<bool> ReplacesTheBackspaceAsync(ReplacementPlan plan, UndoRequested undo)
    {
        if (_focusSnapshot.CanReadText && await VerifyAsync(plan.ExpectedText) == VerifyResult.Mismatch)
        {
            _diagnostics.Count(NoActionReason.VerifyMismatch);
            ReleaseBackspace(undo);
            return false;
        }

        long injectionStart = _time.GetTimestamp();
        InjectionResult injection = await _injector.ApplyAsync(plan, undo.Epoch);
        _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
        switch (injection.Status)
        {
            case InjectionStatus.Applied:
                return true;

            case InjectionStatus.GateTimeout:
                // The watchdog replayed the Backspace already: it reached the target as typed.
                ForgetTheLastWordIfDeleted();
                _ = _buffer.Apply(undo);
                NoAction(NoActionReason.GateTimeout, undo.Epoch);
                return false;

            case InjectionStatus.Partial:
                _diagnostics.Count(CorrectionOutcome.Partial);
                _buffer.ForgetCurrent();
                _lastWord = null;
                OpenWithClosingKey(undo.Epoch);
                return false;

            default:
                _diagnostics.Count(CorrectionOutcome.NotInserted);
                ReleaseBackspace(undo);
                return false;
        }
    }

    /// <summary>The journal's entry of an undo of a correction, in the same focus (tickets 027, 092).</summary>
    private CorrectionJournalEntry UndoOf(CorrectionJournalEntry correction, LayoutId before, LayoutId? restored, bool switched) => new(
        _time.GetUtcNow(),
        correction.Focus,
        before,
        correction.TargetLanguage,
        correction.SourceLanguage,
        restored,
        switched,
        correction.Text,
        correction.AsTyped,
        correction.Boundary,
        [],
        IsUndo: true,
        Kind: correction.Kind);

    /// <summary>
    /// Counts an undo where the user turned the rule of undos on (ADR-0043, ticket 033): the one that reaches the rule's number
    /// records the correction's exceptions (source <c>undo</c>), each counted by its keys and direction. A typo correction's
    /// is its typo exception; a combined one's are its layout exceptions only (ADR-0035, tickets 083 and 085).
    /// </summary>
    private void CountUndo(CorrectionJournalEntry correction)
    {
        if (_undos is not { } undos)
        {
            return;
        }

        RecordExceptions(correction, undos.Count, undos.Count);
    }

    /// <summary>
    /// Records what a correction the user took back would forbid (source <c>undo</c>): a typo correction's typo exception, any
    /// other's layout exceptions, a combined one's too (ADR-0035); each only where the rule that asks says so.
    /// </summary>
    private void RecordExceptions(CorrectionJournalEntry correction, Func<UndoException, bool> layout, Func<TypoWord, bool> typo)
    {
        foreach (UndoException exception in correction.UndoExceptions)
        {
            if (layout(exception))
            {
                _userData.AddException(exception.CoreKeys, exception.FromLanguage, exception.ToLanguage, ExceptionSource.Undo);
            }
        }

        if (correction.TypoException is { } word && correction.UndoExceptions.Count == 0 && typo(word))
        {
            _userData.AddTypoException(word.Language, word.Word, TypoExceptionSource.Undo);
        }
    }

    /// <summary>
    /// The deletion rule (ADR-0043, ticket 034): follows an input while a corrected word is followed. The keys and the mouse
    /// that select start the selection's settling, the mouse once no button is down; a key that deletes the selection records
    /// the correction's exceptions where the selection read is exactly the word; modifiers, key-ups and layout changes are
    /// nothing; any other input ends the following, since the text may no longer be the correction's.
    /// </summary>
    private void FollowCorrectedWord(InputEvent inputEvent)
    {
        if (_correctedWord is not { } word)
        {
            return;
        }

        switch (inputEvent)
        {
            case KeystrokeEvent { Keystroke: var key } when key.Direction == KeyDirection.Up || key.Kind.IsModifier():
            case LayoutChanged or GateForceOpened or HotkeyPressed:
                return;

            case MouseDown:
                word.Unsettle();
                return;

            case MouseUp:
                SettleSelection(word);
                return;

            case KeystrokeEvent { Keystroke: var key } when SelectionKeys.MaySelect(key, MapOf(_layouts.Current)):
                SettleSelection(word);
                return;

            case KeystrokeEvent { Keystroke: var key } when word.IsSelected && SelectionKeys.Deletes(key, MapOf(_layouts.Current)):
                RecordExceptions(word.Correction, static _ => true, static _ => true);
                break;

            default:
                break;
        }

        ForgetCorrectedWord();
    }

    /// <summary>Has the selection read once the application has had time to show it.</summary>
    private void SettleSelection(CorrectedWord word) => word.Settle(number => _time.CreateTimer(
        _ => _inputs.Writer.TryWrite(new SelectionSettled(number)), state: null, _selectionSettles, Timeout.InfiniteTimeSpan));

    /// <summary>
    /// Reads the settled selection (ADR-0043, ticket 034), within 30 ms. The inputs that come meanwhile wait, the deleting key
    /// among them: a selection that is still the word when it is read was not deleted yet.
    /// </summary>
    private async Task ReadSettledSelectionAsync(long settling)
    {
        if (_correctedWord is { } word && word.Settling == settling && _focusSnapshot.CanReadSelection)
        {
            long start = _time.GetTimestamp();
            word.Read(await _selection.GetSelectionAsync(_selectionTimeout));
            _diagnostics.RecordDuration(EngineMetric.SelectionRead, _time.GetElapsedTime(start));
        }
    }

    /// <summary>Follows no corrected word any more.</summary>
    private void ForgetCorrectedWord()
    {
        _correctedWord?.Dispose();
        _correctedWord = null;
    }

    private LayoutMap? MapOf(LayoutId layout) => _layouts.Installed.FirstOrDefault(installed => installed.Id == layout)?.Map;

    /// <summary>
    /// Whether an input event takes an open undo window a step on (ADR-0050): its first Backspace, which is no shortcut and
    /// deletes the correction's Space as an ordinary key; then that key's release, from which on undo is pending. A second
    /// key-down before the release is the auto-repeat of a Backspace held down, which closes the window as any other key. A
    /// deletion window starts at the release, that of the undo's Backspace (ADR-0051).
    /// </summary>
    private bool StepsTheUndoWindow(InputEvent inputEvent)
    {
        if (_undoWindow is not { } window || inputEvent is not KeystrokeEvent { Keystroke: { Kind: KeyKind.Backspace } key })
        {
            return false;
        }

        switch (window.Step, key.Direction)
        {
            case (UndoStep.Open, KeyDirection.Down) when (key.Modifiers & (ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win)) == 0:
                window.Step = UndoStep.BackspaceDown;
                return true;

            case (UndoStep.BackspaceDown, KeyDirection.Up):
                window.Step = UndoStep.Pending;
                PublishArming();
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// Whether an input event closes the undo window (ADR-0025), unless it is the window's first Backspace
    /// (<see cref="StepsTheUndoWindow"/>): any non-modifier key-down but the Backspace the gate holds as an undo request, a
    /// Backspace the gate let pass included, and every buffer reset trigger; modifier-only presses, key-ups, the engine's own
    /// layout switches and forced gate openings do not.
    /// </summary>
    private static bool ClosesTheUndoWindow(InputEvent inputEvent) => inputEvent switch
    {
        KeystrokeEvent { Keystroke: var key } => key.Direction == KeyDirection.Down && !key.Kind.IsModifier(),
        BoundaryHeld or MouseDown or ForeignInput => true,
        LayoutChanged { IsUserInitiated: true } => true,
        _ => false,
    };

    /// <summary>
    /// Opens an undo window after a correction whose boundary was Space (ADR-0025), or a deletion window after its undo
    /// (ADR-0051): it closes after its length on the engine's clock unless something closes it first. Undo is pending only once a
    /// Backspace was released (ADR-0050).
    /// </summary>
    private void OpenUndoWindow(UndoWindow window, TimeSpan length)
    {
        DisposeUndoWindow();
        _undoWindow = window with
        {
            Timer = _time.CreateTimer(
                _ => _inputs.Writer.TryWrite(new UndoWindowTimeout(window.Number)), state: null, length, Timeout.InfiniteTimeSpan),
        };
    }

    /// <summary>Closes the undo window, if one is open, and publishes that undo is no longer pending.</summary>
    private void CloseUndoWindow()
    {
        DisposeUndoWindow();
        PublishArming();
    }

    /// <summary>Closes the undo window, if one is open, without publishing the arming.</summary>
    private void DisposeUndoWindow()
    {
        _undoWindow?.Timer?.Dispose();
        _undoWindow = null;
    }

    /// <summary>Releases a Backspace the gate held as an undo request as typed: it reaches the target, and the buffer follows it.</summary>
    private void ReleaseBackspace(UndoRequested undo)
    {
        ForgetTheLastWordIfDeleted();
        _ = _buffer.Apply(undo);
        OpenWithClosingKey(undo.Epoch);
    }

    /// <summary>
    /// Verifies that the text before the caret ends with the text expected (a plan's), and, where asked, that it stands alone
    /// there (ADR-0043), within 30 ms, and times it.
    /// </summary>
    private async Task<VerifyResult> VerifyAsync(string expected, bool standsAlone = false)
    {
        long start = _time.GetTimestamp();
        VerifyResult result = await (standsAlone
            ? _verifier.WordBeforeCaretIsAsync(expected, _verificationTimeout)
            : _verifier.TextBeforeCaretEndsWithAsync(expected, _verificationTimeout));
        _diagnostics.RecordDuration(EngineMetric.Verification, _time.GetElapsedTime(start));
        return result;
    }

    /// <summary>Reads where the text expected starts in the text before the caret (ADR-0064), within 30 ms, and times it.</summary>
    private async Task<TextPlace> PlaceAsync(string expected)
    {
        long start = _time.GetTimestamp();
        TextPlace place = await _verifier.PlaceBeforeCaretAsync(expected, _verificationTimeout);
        _diagnostics.RecordDuration(EngineMetric.Verification, _time.GetElapsedTime(start));
        return place;
    }

    /// <summary>Whether a text starts its line, the first one included: a sentence start (ADR-0064), and proof that it stands alone.</summary>
    private static bool StartsALine(TextPlace place) => place is TextPlace.LineStart or TextPlace.TextStart;

    /// <summary>No action: the reason is counted and the gate opened with the closing key.</summary>
    private void NoAction(NoActionReason reason, GateEpoch epoch)
    {
        _diagnostics.Count(reason);
        OpenWithClosingKey(epoch);
    }

    private void OpenWithClosingKey(GateEpoch epoch) => _keyboard.OpenGate(new GateRelease(epoch, ReplayClosingKey: true, Layout: null));

    /// <summary>Switches the layout after a correction or an undo and times the switch; whether it was confirmed.</summary>
    private async Task<bool> SwitchAsync(LayoutId target)
    {
        long start = _time.GetTimestamp();
        bool confirmed = await _layouts.SwitchToAsync(target, _layoutSwitchTimeout);
        _diagnostics.RecordDuration(EngineMetric.LayoutSwitch, _time.GetElapsedTime(start));
        return confirmed;
    }

    /// <summary>
    /// A manual conversion (ARCHITECTURE §5.6, ADR-0014, ADR-0025, ticket 028; decisions of 2026-12-04), on the second release
    /// of double Right Ctrl: the first press opens a conversion cycle on the current token, or on the previous one when the
    /// current one is empty and its boundary was Space; each press types the cycle's next text in place of the one on screen,
    /// under no closing (the gate holds nothing of it), and switches the layout to the text's. It closes the undo window,
    /// which a modifier-only press does not. Where the focus can read its text, verification that mismatches forgets the
    /// token: the text is not what the buffer holds. A switch that is not confirmed ends the cycle and forgets the token,
    /// whose keys no longer render as the text on screen; a plan the platform inserted in part forgets it too. Ticket 029:
    /// while a selection's cycle is open, each press types its next text; otherwise, where no token's cycle is open and
    /// the focus can read its selection, a non-empty selection read within 30 ms is converted in place of the last word,
    /// or nothing happens when nothing in it converts, since the last word's Backspaces would delete the selection.
    /// </summary>
    private async Task ConvertManuallyAsync()
    {
        CloseUndoWindow();
        ForgetCorrectedWord();
        if (_selectionCycle is { } selectionCycle)
        {
            await ConvertSelectionStepAsync(selectionCycle);
            return;
        }

        // A non-empty selection is converted, never the last word, whose Backspaces would delete the selection (ticket 029).
        if (_cycle is null && MayConvert() && _focusSnapshot.CanReadSelection
            && await _selection.GetSelectionAsync(_selectionTimeout) is { Length: > 0 } selection)
        {
            EndHint(ignored: false);
            await StartSelectionCycleAsync(selection);
            return;
        }

        if ((_cycle ?? StartCycle()) is not { } cycle)
        {
            return;
        }

        _cycle = cycle;
        ManualTarget onScreen = cycle.Texts[cycle.OnScreen];
        int nextIndex = (cycle.OnScreen + 1) % cycle.Texts.Count;
        ManualTarget next = cycle.Texts[nextIndex];
        string space = cycle.OfPrevious ? " " : string.Empty;
        var plan = new ReplacementPlan(
            onScreen.Text.Length + space.Length, next.Text, cycle.OfPrevious ? BoundaryKind.Space : BoundaryKind.None, next.Layout.Id, onScreen.Text + space);
        if (_focusSnapshot.CanReadText && await VerifyAsync(plan.ExpectedText) == VerifyResult.Mismatch)
        {
            _diagnostics.Count(NoActionReason.VerifyMismatch);
            _cycle = null;
            Forget(cycle);
            return;
        }

        long injectionStart = _time.GetTimestamp();
        InjectionResult injection = await _injector.ApplyAsync(plan, heldGate: null);
        _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
        switch (injection.Status)
        {
            case InjectionStatus.Applied:
                _diagnostics.Count(CorrectionOutcome.ManuallyConverted);
                cycle.OnScreen = nextIndex;
                _buffer.MarkManual(cycle.OfPrevious);
                if (cycle.OfPrevious)
                {
                    _buffer.ShowPrevious(next.TokenText);
                }

                // The current token is the last word too where an undo put it back (ADR-0050).
                bool unfinished = !cycle.OfPrevious && _lastWord is { IsUnfinished: true };
                if (cycle.OfPrevious || unfinished)
                {
                    // A typo text is no rendering of the token's keys: what is on screen is no last word then (ticket 085).
                    _lastWord = next.Typo is null ? new LastWord(cycle.Keys, next.Layout, next.Layout.Language, cycle.PasswordStatus, unfinished) : null;
                }

                cycle.Switched = await SwitchAsync(next.Layout.Id);
                if (!cycle.Switched)
                {
                    _diagnostics.Count(CorrectionOutcome.SwitchUnconfirmed);
                    EndCycle();
                    Forget(cycle);
                }

                return;

            case InjectionStatus.Partial:
                _diagnostics.Count(CorrectionOutcome.Partial);
                _cycle = null;
                Forget(cycle);
                return;

            default:
                _diagnostics.Count(CorrectionOutcome.NotInserted);
                EndCycle();
                return;
        }
    }

    /// <summary>
    /// Opens a conversion cycle where there is a token to convert manually (ticket 028): the focus is classified and no
    /// password field (an unknown password status is allowed); the current token is complete, and the one converted, or the
    /// previous token, which must have ended at a Space and be the last word, so that what is on screen is known. Its texts
    /// come from the decision policy, then the original in the layout active now. Null when there is nothing to convert.
    /// </summary>
    private ConversionCycle? StartCycle()
    {
        FocusSnapshot focus = _focusSnapshot;
        IReadOnlyList<LayoutInfo> installed = _layouts.Installed;
        LayoutId currentId = _layouts.Current;
        Token current = _buffer.Current;
        if (!_states.FocusAllowsManualConversion
            || focus.Id == default
            || focus.PasswordStatus == PasswordStatus.Password
            || current.IsIncomplete
            || installed.FirstOrDefault(layout => layout.Id == currentId) is not { } original)
        {
            return null;
        }

        bool ofPrevious = current.Keys.IsEmpty;
        Token token = ofPrevious ? _buffer.Previous : current;
        LayoutInfo shown = original;
        if (ofPrevious)
        {
            if (token.Boundary != BoundaryKind.Space || token.Keys.IsEmpty || _lastWord is not { } last || !token.Keys.SequenceEqual(last.Keys))
            {
                return null;
            }

            shown = last.Shown;
        }

        if (!token.IsAutoConvertibleIn(shown.Map) || Rendering.Render(token.Keys, shown.Map) is not { } onScreen)
        {
            return null;
        }

        // The cycle's texts (ADR-0035, ticket 085): a pending hint's text of this token first, then the layout texts and the
        // typo texts by score. The cycle replaces the hint's word, so the hint ends.
        PendingHint? hint = _hint is { } pending && ofPrevious && pending.Focus == focus.Id && token.Keys.SequenceEqual(pending.Keys) ? pending : null;
        EndHint(ignored: false);
        List<ManualTarget> steps = [];
        if (hint is not null
            && (hint.TargetLayout is LayoutId target ? installed.FirstOrDefault(layout => layout.Id == target) : shown) is { } hintLayout)
        {
            steps.Add(new ManualTarget(hint.Hint.Suggestion, hintLayout, token.Keys.ToArray(), hint.Hint.Suggestion, hint.Word) { TokenText = hint.TokenText });
        }

        // The words before the token that the hint covers stay as they are in every other text (ADR-0072).
        string before = steps.Count > 0 && hint!.Hint.AsTyped.EndsWith(onScreen, StringComparison.Ordinal) ? hint.Hint.AsTyped[..^onScreen.Length] : string.Empty;

        foreach (ManualTarget text in _cyclePolicy.ManualTargetsFor(
            token, shown, installed, _contextHistories.LanguagesOf(focus.Id), new DecisionPolicy.ManualTypos(focus, _profile)))
        {
            if (!steps.Exists(step => step.Text == before + text.Text))
            {
                steps.Add(text with { Text = before + text.Text });
            }
        }

        if (steps.Count == 0)
        {
            return null;
        }

        steps.Add(new ManualTarget(before + onScreen, original, [], string.Empty) { TokenText = onScreen });
        return new ConversionCycle(ofPrevious, focus.Id, focus.PasswordStatus, token.Keys.ToArray(), steps) { OnScreen = steps.Count - 1 };
    }

    /// <summary>
    /// Ends the conversion cycle, if one is open (ticket 028; decision of 2026-12-04): the text it ends on, unless it is the
    /// original, counts once. Implicit learning counts the candidate's core keys to its language, and at the second count
    /// adds its core's rendering to the user lexicon (source <c>learned</c>, ADR-0013); the correction journal records the
    /// conversion; the context history of its focus gets the text's language, in place of the token's label where it had
    /// one. Called before the input that ends the cycle changes the token buffer.
    /// </summary>
    private void EndCycle()
    {
        // A selection's cycle counts nothing (decision of 2026-12-04).
        _selectionCycle = null;
        if (_cycle is not { } cycle)
        {
            return;
        }

        _cycle = null;
        ManualTarget original = cycle.Texts[^1];
        if (cycle.OnScreen == cycle.Texts.Count - 1)
        {
            return;
        }

        ManualTarget kept = cycle.Texts[cycle.OnScreen];
        string language = kept.Layout.Language;

        // A typo text teaches nothing (ADR-0035, ticket 085), nor does a text that is no word (`mp3`, ticket 096).
        if (kept.Typo is null && _learning.Count(kept.CoreKeys, language) && IsWord(kept.Word, language))
        {
            _userData.AddWord(language, kept.Word, UserLexiconSource.Learned);
        }

        LanguageLabel label = (cycle.OfPrevious ? _buffer.Previous.IsLabelled : _buffer.Current.IsLabelled)
            ? _contextHistories.ReplaceNewest(cycle.Focus, language)
            : _contextHistories.Record(cycle.Focus, language);
        _buffer.MarkLabelled(cycle.OfPrevious);
        RecordInJournal(new CorrectionJournalEntry(
            _time.GetUtcNow(),
            cycle.Focus,
            original.Layout.Id,
            original.Layout.Language,
            language,
            kept.Layout.Id,
            cycle.Switched,
            original.Text,
            kept.Text,
            cycle.OfPrevious ? BoundaryKind.Space : BoundaryKind.None,
            [],
            IsUndo: false,
            IsManual: true,
            Kind: kept.Kind,
            TypoException: kept.Typo,
            Label: label));
    }

    /// <summary>
    /// The "convert selection" command (ticket 029): the open selection's cycle types its next text; otherwise the conversion
    /// cycle of a token ends and the selection the clipboard bridge copies, within 100 ms, starts a cycle of its own. It
    /// closes the undo window, as double Right Ctrl does.
    /// </summary>
    private async Task ConvertSelectionAsync()
    {
        CloseUndoWindow();
        ForgetCorrectedWord();
        EndHint(ignored: false);
        if (_selectionCycle is { } open)
        {
            await ConvertSelectionStepAsync(open);
            return;
        }

        EndCycle();
        if (MayConvert() && await _clipboard.CopySelectionAsync(_clipboardTimeout) is { Length: > 0 } selection)
        {
            await StartSelectionCycleAsync(selection);
        }
    }

    /// <summary>
    /// Whether a manual conversion may run in the focus followed: one that is classified and no password field (an unknown
    /// status is allowed), in no excluded application or elevated window, paused or not (ticket 031).
    /// </summary>
    private bool MayConvert() => _states.FocusAllowsManualConversion;

    /// <summary>
    /// Opens a selection's conversion cycle (ticket 029) and types its first text over the selection: its texts come from the
    /// decision policy, then the selection itself in the layout active now. Nothing happens where the current layout is not
    /// installed, the selection does not convert (too long, a character outside the Basic Multilingual Plane) or nothing
    /// in it converts.
    /// </summary>
    private async Task StartSelectionCycleAsync(string selection)
    {
        IReadOnlyList<LayoutInfo> installed = _layouts.Installed;
        LayoutId currentId = _layouts.Current;
        if (installed.FirstOrDefault(layout => layout.Id == currentId) is not { } original)
        {
            return;
        }

        IReadOnlyList<SelectionTarget> texts = _policy.SelectionTargetsFor(
            selection, original, installed, _contextHistories.LanguagesOf(_focusSnapshot.Id), _lastManualLayouts);
        if (texts.Count == 0)
        {
            return;
        }

        List<SelectionTarget> steps = [.. texts, new SelectionTarget(selection, original)];
        await ConvertSelectionStepAsync(new SelectionCycle(steps) { OnScreen = steps.Count - 1 });
    }

    /// <summary>
    /// Types a selection's cycle's next text (ticket 029; decisions of 2026-12-04), under no closing, and switches the layout
    /// to its. The first text is typed over the selection; each later one deletes the text before it with Backspaces (a
    /// line break of <c>\r\n</c> one), verified first where the focus can read its text: a mismatch ends the cycle. Once
    /// a text is typed the token buffer forgets what it holds and the token typed next is incomplete, since it joins
    /// text the buffer never saw; the last word is dropped. A switch that is not confirmed, a plan inserted in part or one
    /// not inserted ends the cycle.
    /// </summary>
    private async Task ConvertSelectionStepAsync(SelectionCycle cycle)
    {
        _selectionCycle = null;
        SelectionTarget onScreen = cycle.Texts[cycle.OnScreen];
        int nextIndex = (cycle.OnScreen + 1) % cycle.Texts.Count;
        SelectionTarget next = cycle.Texts[nextIndex];
        ReplacementPlan plan = cycle.Typed
            ? new ReplacementPlan(SelectionConversion.BackspacesFor(onScreen.Text), next.Text, BoundaryKind.None, next.Layout.Id, onScreen.Text)
            : new ReplacementPlan(0, next.Text, BoundaryKind.None, next.Layout.Id, expectedText: string.Empty);
        if (cycle.Typed && _focusSnapshot.CanReadText && await VerifyAsync(plan.ExpectedText) == VerifyResult.Mismatch)
        {
            _diagnostics.Count(NoActionReason.VerifyMismatch);
            return;
        }

        long injectionStart = _time.GetTimestamp();
        InjectionResult injection = await _injector.ApplyAsync(plan, heldGate: null);
        _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
        switch (injection.Status)
        {
            case InjectionStatus.Applied:
                _diagnostics.Count(CorrectionOutcome.ManuallyConverted);
                _buffer.ForgetCurrent();
                _lastWord = null;
                cycle.OnScreen = nextIndex;
                cycle.Typed = true;
                if (await SwitchAsync(next.Layout.Id))
                {
                    _selectionCycle = cycle;
                }
                else
                {
                    _diagnostics.Count(CorrectionOutcome.SwitchUnconfirmed);
                }

                return;

            case InjectionStatus.Partial:
                _diagnostics.Count(CorrectionOutcome.Partial);
                _buffer.ForgetCurrent();
                _lastWord = null;
                return;

            default:
                _diagnostics.Count(CorrectionOutcome.NotInserted);
                return;
        }
    }

    /// <summary>A manual conversion left the token's text unknown to the buffer: it forgets the token (decision of 2026-12-04).</summary>
    private void Forget(ConversionCycle cycle)
    {
        if (cycle.OfPrevious)
        {
            _buffer.ForgetPrevious();
            _lastWord = null;
        }
        else
        {
            _buffer.ForgetCurrent();
            if (_lastWord is { IsUnfinished: true })
            {
                _lastWord = null;
            }
        }
    }

    /// <summary>
    /// Follows a boundary that ended a token (ticket 028): the token the buffer now keeps as its previous token becomes the
    /// last word, shown in the layout it was typed in. An empty token leaves the last word as it is; one whose text is
    /// unknown (incomplete, with a dead key, or keys the layout does not type) leaves no last word.
    /// </summary>
    private void FollowTokenEnded(LayoutId current)
    {
        Token token = _buffer.Previous;
        if (token.Keys.IsEmpty && !token.IsIncomplete)
        {
            return;
        }

        LayoutInfo? typedIn = _layouts.Installed.FirstOrDefault(layout => layout.Id == current);
        string? text = typedIn is not null && token.IsAutoConvertibleIn(typedIn.Map) ? Rendering.Render(token.Keys, typedIn.Map) : null;
        _lastWord = text is not null ? new LastWord(token.Keys.ToArray(), typedIn!, typedIn!.Language, _focusSnapshot.PasswordStatus) : null;

        // A token converted manually while it was typed may show a typo text, no rendering of its keys (ticket 085).
        _buffer.ShowPrevious(token.IsManual ? null : text);
    }

    /// <summary>
    /// The last word after a correction (ticket 028): the corrected token, shown in the layout the correction switched to,
    /// else in a layout of its target language that types the text; where the text's layouts were of several languages, in
    /// one of them, with no language.
    /// </summary>
    private LastWord? ShownAfterCorrection(LayoutId? targetLayout, string text, string? targetLanguage, FocusSnapshot focus)
    {
        Token token = _buffer.Previous;
        foreach (LayoutInfo layout in _layouts.Installed)
        {
            if (targetLayout is LayoutId target
                ? layout.Id == target
                : (targetLanguage is null || layout.Language == targetLanguage) && Rendering.Render(token.Keys, layout.Map) == text)
            {
                return new LastWord(token.Keys.ToArray(), layout, targetLanguage, focus.PasswordStatus);
            }
        }

        return null;
    }

    /// <summary>A Backspace with no key of the current token to take back deletes into the last word: it is no longer on screen.</summary>
    private void ForgetTheLastWordIfDeleted()
    {
        if (_buffer.Current.Keys.IsEmpty)
        {
            _lastWord = null;
        }
    }

    /// <summary>
    /// The "add last word to dictionary" command (ticket 028): the last word's core, in the layout it is shown in, joins the
    /// user lexicon of its language (source <c>manual</c>), where its focus had positive evidence of no password field and the
    /// core is a word by the rules of the selected word (ticket 096). A text of several languages asks which, as a selection does.
    /// </summary>
    private void AddLastWord()
    {
        if (_lastWord is not { Shown: var shown } word
            || Segmentation.Interpret(word.Keys, shown.Map) is not { } reading
            || Rendering.Render(word.Keys.AsSpan()[reading.Core], shown.Map) is not { } core)
        {
            PublishAddition(WordAdditionOutcome.NoLastWord);
        }
        else if (word.PasswordStatus != PasswordStatus.NotPassword)
        {
            PublishAddition(WordAdditionOutcome.NotAllowedHere);
        }
        else if (word.Language is not { } language)
        {
            AddWordOf(core);
        }
        else if (IsWord(core, language))
        {
            AddWord(core, [language]);
        }
        else
        {
            PublishAddition(WordAdditionOutcome.NoWord);
        }
    }

    /// <summary>Whether a token's core is a word its language can have (<see cref="SelectedWord"/>); of a language without a pack the letters are not known.</summary>
    private bool IsWord(string core, string language) =>
        SelectedWord.Find(core, out string word) is null && word == core && (_lexicons.LanguageInfoFor(language) is not { } facts || SelectedWord.Fits(core, facts));

    /// <summary>
    /// The hotkey <i>add selection</i> (ADR-0073, ticket 115): reads the selection where a manual conversion may run, through
    /// the clipboard where the focus cannot read it, and adds its word. It types nothing, so the token, the undo window and a
    /// hint stay as they are.
    /// </summary>
    private async Task AddSelectionAsync()
    {
        if (!MayConvert())
        {
            PublishAddition(_focusSnapshot.Id == default ? WordAdditionOutcome.NotReadable : WordAdditionOutcome.NotAllowedHere);
            return;
        }

        if (_focusSnapshot.CanReadSelection)
        {
            AddWordOf(await _selection.GetSelectionAsync(_additionTimeout));
            return;
        }

        // Editors copy the caret's whole line, its break included, when nothing is selected.
        string? copied = await _clipboard.CopySelectionAsync(_clipboardTimeout);
        AddWordOf(copied.AsSpan().ContainsAny('\r', '\n') ? null : copied);
    }

    /// <summary>
    /// The tray's menu asks for the selected word (ADR-0073): the menu may still have the foreground, so the selection is read
    /// once the focus has settled in the last field whose selection could be read, and only there.
    /// </summary>
    private void AddSelectionFromTheTray()
    {
        EndTrayAddition();
        if (_lastSelectableFocus == default)
        {
            PublishAddition(WordAdditionOutcome.NotReadable);
            return;
        }

        long number = ++_trayAdditions;
        _trayAddition = new TrayAddition(
            number,
            _lastSelectableFocus,
            _time.CreateTimer(_ => _inputs.Writer.TryWrite(new TrayAdditionSettled(number)), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan),
            _time.CreateTimer(_ => _inputs.Writer.TryWrite(new TrayAdditionExpired(number)), state: null, _trayAdditionTimeout, Timeout.InfiniteTimeSpan));
        SettleTrayAddition();
    }

    /// <summary>Has the selection read for the tray's word addition, if one waits for the focus followed, once it has settled.</summary>
    private void SettleTrayAddition()
    {
        if (_trayAddition is { } addition && MayReadFor(addition))
        {
            _ = addition.Settles.Change(_selectionSettles, Timeout.InfiniteTimeSpan);
        }
    }

    private bool MayReadFor(TrayAddition addition) => addition.Focus == _focusSnapshot.Id && MayConvert() && _focusSnapshot.CanReadSelection;

    /// <summary>
    /// Reads the selection for the tray's word addition. A reading that gives nothing is made again until the addition's
    /// second is over: the reader may still be at work on the focus that came back.
    /// </summary>
    private async Task ReadForTheTrayAsync(long number)
    {
        if (_trayAddition is not { } addition || addition.Number != number || !MayReadFor(addition))
        {
            return;
        }

        string? selection = await _selection.GetSelectionAsync(_additionTimeout);
        if (string.IsNullOrEmpty(selection))
        {
            addition.WasRead = true;
            SettleTrayAddition();
            return;
        }

        EndTrayAddition();
        AddWordOf(selection);
    }

    private void ExpireTrayAddition(long number)
    {
        if (_trayAddition is { } addition && addition.Number == number)
        {
            EndTrayAddition();
            PublishAddition(addition.WasRead ? WordAdditionOutcome.NothingSelected : WordAdditionOutcome.NotReadable);
        }
    }

    private void EndTrayAddition()
    {
        _trayAddition?.Settles.Dispose();
        _trayAddition?.Expires.Dispose();
        _trayAddition = null;
    }

    /// <summary>
    /// Adds the word of a selection (ADR-0073): at once where one enabled language has every letter of it, else the user is
    /// asked which of several it is of, but for those whose entry it is already.
    /// </summary>
    private void AddWordOf(string? selection)
    {
        if (SelectedWord.Find(selection, out string word) is { } reason)
        {
            PublishAddition(reason);
            return;
        }

        string[] languages =
        [
            .. _enabledLanguages
                .Where(language => _lexicons.LanguageInfoFor(language) is { } facts && SelectedWord.Fits(word, facts))
                .Order(StringComparer.Ordinal),
        ];
        if (languages.Length == 0)
        {
            PublishAddition(WordAdditionOutcome.NoWord);
        }
        else if (languages.Length == 1 || languages.All(language => _userData.ContainsWord(language, word)))
        {
            AddWord(word, languages);
        }
        else
        {
            ILookup<bool, string> added = languages.ToLookup(language => _userData.ContainsWord(language, word));
            PublishAddition(WordAdditionOutcome.LanguageNeeded, word, [.. added[false]], [.. added[true]]);
        }
    }

    /// <summary>Adds a word to the user lexicon of a language (source <c>manual</c>), unless each language given has it.</summary>
    private void AddWord(string word, string[] languages)
    {
        if (languages.All(language => _userData.ContainsWord(language, word)))
        {
            PublishAddition(WordAdditionOutcome.AlreadyAdded, word, languages);
            return;
        }

        _userData.AddWord(languages[0], word, UserLexiconSource.Manual);
        PublishAddition(WordAdditionOutcome.Added, word, languages);
    }

    /// <summary>Counts what became of a word addition and raises <see cref="WordAdditionChanged"/>; a handler's fault is counted and goes no further (ADR-0016).</summary>
    private void PublishAddition(WordAdditionOutcome outcome, string? word = null, string[]? languages = null, string[]? addedBefore = null)
    {
        _diagnostics.Count(outcome);
        try
        {
            WordAdditionChanged?.Invoke(this, new WordAddition(outcome, word, languages ?? []) { AddedBefore = addedBefore ?? [] });
        }
        catch (Exception)
        {
            _diagnostics.Count(NoActionReason.InternalError);
        }
    }

    /// <summary>
    /// Counts a typo hint and shows it (ticket 085): it replaces any hint pending and is published. It belongs to the last word while that can be replaced: never
    /// after Enter or Tab (ADR-0025, ADR-0035).
    /// </summary>
    private void ShowHint(Decision.Hint hint, FocusSnapshot focus)
    {
        _diagnostics.Count(TypoDiagnostic.Hint);
        if (_buffer.Previous.Boundary == BoundaryKind.Space)
        {
            _hint = new PendingHint(
                new TypoHint(hint.AsTyped, hint.Suggestion, hint.Language), hint.TokenText, hint.Word, hint.TargetLayout, focus.Id, _buffer.Previous.Keys.ToArray());
            PublishHint(_hint.Hint);
        }
    }

    /// <summary>
    /// Ends the typo hint, if one is pending (ticket 085), and publishes that none is. An ignored hint, ended by the next
    /// token's first key with its word still as typed, is counted once that token is decided without it (<see cref="CountIgnoredHint"/>).
    /// </summary>
    private void EndHint(bool ignored)
    {
        if (_hint is not { } hint)
        {
            return;
        }

        _hint = null;
        PublishHint(null);
        if (ignored)
        {
            _ignoredHint = hint.Word;
        }
    }

    /// <summary>Counts the ignored hint waiting, if one is; the third of one word records a typo exception (source <c>ignored</c>, ADR-0035).</summary>
    private void CountIgnoredHint()
    {
        if (_ignoredHint is not { } word)
        {
            return;
        }

        _ignoredHint = null;
        if (_ignoredHints.Count(word))
        {
            _userData.AddTypoException(word.Language, word.Word, TypoExceptionSource.Ignored);
        }
    }

    /// <summary>Raises <see cref="Corrected"/>; a handler's fault is counted and goes no further (ADR-0016).</summary>
    private void PublishCorrected(CorrectionKind kind)
    {
        try
        {
            Corrected?.Invoke(this, kind);
        }
        catch (Exception)
        {
            _diagnostics.Count(NoActionReason.InternalError);
        }
    }

    /// <summary>Raises <see cref="TypoHintChanged"/>; a handler's fault is counted and goes no further (ADR-0016).</summary>
    private void PublishHint(TypoHint? hint)
    {
        try
        {
            TypoHintChanged?.Invoke(this, hint);
        }
        catch (Exception)
        {
            _diagnostics.Count(NoActionReason.InternalError);
        }
    }

    /// <summary>
    /// Whether an input event is the next token's first key (ticket 085): a printable key going down that is no shortcut,
    /// with no key of a token typed since the boundary, so that it starts a token and leaves the word before as typed.
    /// </summary>
    private bool IsTheNextTokensFirstKey(InputEvent inputEvent) =>
        inputEvent is KeystrokeEvent { Keystroke: { Kind: KeyKind.Printable, Direction: KeyDirection.Down } key }
        && (key.Modifiers & (ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win)) == 0
        && _buffer.Current.Keys.IsEmpty;

    /// <summary>
    /// Accepts the pending typo hint (ARCHITECTURE §5.7 step 7, ticket 085): its text and the Space after it replace its word
    /// and Space, under no closing (the gate holds nothing of it), verified first where the focus can read its text; the
    /// layout is switched where the hint's text is a combined one's. Once applied, the context history records the hint's
    /// language, the token is a manual one (never decided again), the last word is unknown (the text is no rendering of the
    /// keys), and the correction journal records it as a manual entry of kind typo. A verification mismatch, or a hint whose
    /// word the buffer no longer holds as the last word, changes nothing; a plan inserted in part forgets the token.
    /// </summary>
    private async Task AcceptTypoFixAsync()
    {
        if (_hint is not { } hint)
        {
            return;
        }

        EndHint(ignored: false);

        // It may have come with a conversion (ADR-0072), whose text it replaces.
        CloseUndoWindow();
        ForgetCorrectedWord();
        FocusSnapshot focus = _focusSnapshot;
        Token word = _buffer.Previous;
        if (focus.Id != hint.Focus || !_buffer.Current.Keys.IsEmpty || word.Boundary != BoundaryKind.Space || !word.Keys.SequenceEqual(hint.Keys)
            || _layouts.Installed.FirstOrDefault(layout => layout.Id == _layouts.Current) is not { } current)
        {
            return;
        }

        string asTyped = hint.Hint.AsTyped;
        var plan = new ReplacementPlan(asTyped.Length + 1, hint.Hint.Suggestion, BoundaryKind.Space, hint.TargetLayout, asTyped + " ");
        if (focus.CanReadText && await VerifyAsync(plan.ExpectedText) == VerifyResult.Mismatch)
        {
            _diagnostics.Count(NoActionReason.VerifyMismatch);
            return;
        }

        long injectionStart = _time.GetTimestamp();
        InjectionResult injection = await _injector.ApplyAsync(plan, heldGate: null);
        _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
        switch (injection.Status)
        {
            case InjectionStatus.Applied:
                _diagnostics.Count(CorrectionOutcome.ManuallyConverted);
                _lastWord = null;
                _buffer.MarkManual(previous: true);
                _buffer.ShowPrevious(hint.TokenText);
                bool switched = hint.TargetLayout is LayoutId target && await SwitchAsync(target);
                if (hint.TargetLayout is not null && !switched)
                {
                    _diagnostics.Count(CorrectionOutcome.SwitchUnconfirmed);
                }

                LanguageLabel? label = null;
                if (hint.Hint.Language is { } language)
                {
                    label = _buffer.Previous.IsLabelled ? _contextHistories.ReplaceNewest(focus.Id, language) : _contextHistories.Record(focus.Id, language);
                    _buffer.MarkLabelled(previous: true);
                }

                RecordInJournal(new CorrectionJournalEntry(
                    _time.GetUtcNow(),
                    focus.Id,
                    current.Id,
                    current.Language,
                    hint.Hint.Language,
                    hint.TargetLayout,
                    switched,
                    asTyped,
                    hint.Hint.Suggestion,
                    BoundaryKind.Space,
                    [],
                    IsUndo: false,
                    IsManual: true,
                    Kind: CorrectionKind.Typo,
                    TypoException: hint.Word,
                    Label: label));
                return;

            case InjectionStatus.Partial:
                _diagnostics.Count(CorrectionOutcome.Partial);
                _buffer.ForgetPrevious();
                _lastWord = null;
                return;

            default:
                _diagnostics.Count(CorrectionOutcome.NotInserted);
                return;
        }
    }

    /// <summary>
    /// "Never like this" on a journal entry (ADR-0035, ticket 085): a typo entry's typo exception, or a layout entry's undo
    /// exceptions, become the user's own rules (source <c>manual</c>); an undo records nothing.
    /// </summary>
    private void NeverLikeThisEntry(CorrectionJournalEntry entry)
    {
        if (entry.IsUndo)
        {
            return;
        }

        if (entry.Kind == CorrectionKind.Typo)
        {
            if (entry.TypoException is { } typo)
            {
                _userData.AddTypoException(typo.Language, typo.Word, TypoExceptionSource.Manual);
            }
        }
        else
        {
            foreach (UndoException exception in entry.UndoExceptions)
            {
                _userData.AddException(exception.CoreKeys, exception.FromLanguage, exception.ToLanguage, ExceptionSource.Manual);
            }
        }

        PublishJournal();
    }

    /// <summary>Records an entry in the correction journal and publishes it for the journal's window (ticket 092).</summary>
    private void RecordInJournal(CorrectionJournalEntry entry)
    {
        Journal.Record(entry);
        _undoable = null;
        PublishJournal();
    }

    /// <summary>The user clears the journal (ADR-0054, ticket 107): its window learns at once, and nothing else changes.</summary>
    private void ClearTheJournal()
    {
        Journal = new CorrectionJournal(Journal.Capacity);
        _undoable = null;
        PublishJournal();
    }

    /// <summary>The user chose another size (ADR-0054, ticket 107): the newest entries stay, as many as it holds.</summary>
    private void ResizeTheJournal(int size)
    {
        var resized = new CorrectionJournal(size);
        foreach (CorrectionJournalEntry entry in Journal.Entries)
        {
            resized.Record(entry);
        }

        Journal = resized;
        PublishJournal();
    }

    /// <summary>
    /// Publishes the journal (ticket 092): its entries newest first, each with whether it can be undone and whether the user's
    /// exceptions forbid it; a fault of the user store or a handler is counted and goes no further (ADR-0016).
    /// </summary>
    private void PublishJournal()
    {
        try
        {
            _journalItems = [.. Journal.Entries.Reverse().Select(entry => new JournalItem(entry, ReferenceEquals(entry, _undoable), IsForbidden(entry)))];
            JournalChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception)
        {
            _diagnostics.Count(NoActionReason.InternalError);
        }
    }

    /// <summary>Whether the user's exceptions have all that "never like this" would record of an entry.</summary>
    private bool IsForbidden(CorrectionJournalEntry entry) => entry.Forbids
        && (entry.Kind == CorrectionKind.Typo
            ? _userData.HasTypoException(entry.TypoException!.Language, entry.TypoException.Word)
            : entry.UndoExceptions.All(exception => _userData.HasException(exception.CoreKeys, exception.FromLanguage, exception.ToLanguage)));

    /// <summary>The journal's window opened or closed (ticket 092): it is told what holds now.</summary>
    private void FollowTheJournal(bool follow)
    {
        _followsJournal = follow;
        _undoable = null;
        PublishJournal();
        ReadForTheJournalIn(follow ? _selectionSettles : Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// Follows an input while the journal's window is open (ticket 092): after any of the keyboard, the mouse or the focus,
    /// the text before the caret is read once it has settled. A key, or a focus the entry was not made in, disables its undo
    /// at once; a mouse button does not, as it may be the press on "Undo" itself, which reads the text once more.
    /// </summary>
    private void FollowInputForTheJournal(EngineInput input)
    {
        if (!_followsJournal || input is not (KeyboardInput or FocusInput))
        {
            return;
        }

        if (_undoable is not null && (!ReferenceEquals(_undoable, UndoableHere()) || (input is KeyboardInput { Event: not MouseDown and var pressed } && ClosesTheUndoWindow(pressed))))
        {
            _undoable = null;
            PublishJournal();
        }

        ReadForTheJournalIn(_selectionSettles);
    }

    private void ReadForTheJournalIn(TimeSpan due)
    {
        _journalUndoDue ??= _time.CreateTimer(
            _ => _inputs.Writer.TryWrite(new JournalUndoDue()), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _ = _journalUndoDue.Change(due, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// The entry that may stand right before the caret (ADR-0028, ticket 092): the newest of the focus followed, where its
    /// text can be read and a manual conversion may run; no undo, and none ended by Enter or Tab (ADR-0025). An older entry's
    /// text has the newest one's after it.
    /// </summary>
    private CorrectionJournalEntry? UndoableHere() =>
        MayConvert() && _focusSnapshot.CanReadText
        && Journal.Entries.LastOrDefault(entry => entry.Focus == _focusSnapshot.Id) is { IsUndo: false, Boundary: BoundaryKind.Space or BoundaryKind.None } newest
            ? newest
            : null;

    /// <summary>
    /// The text an entry left before the caret. It is asked for as a word that stands alone, unlike an undo's at once: the user
    /// may have typed anything since, and <c>итак</c> ends as <c>так</c> does.
    /// </summary>
    private static string TextLeftBy(CorrectionJournalEntry entry) => entry.Boundary == BoundaryKind.Space ? entry.Text + " " : entry.Text;

    /// <summary>Reads whether the newest entry of the focus stands right before the caret, and publishes a change of it (ticket 092).</summary>
    private async Task FindUndoableAsync()
    {
        if (!_followsJournal)
        {
            return;
        }

        CorrectionJournalEntry? found = null;
        if (UndoableHere() is { } entry)
        {
            VerifyResult result = await VerifyAsync(TextLeftBy(entry), standsAlone: true);
            if (result == VerifyResult.Unavailable)
            {
                ReadForTheJournalIn(_journalReadsAgain);
            }

            found = result == VerifyResult.Ok ? entry : null;
        }

        if (!ReferenceEquals(found, _undoable))
        {
            _undoable = found;
            PublishJournal();
        }
    }

    /// <summary>
    /// Undoes an entry from the journal's window (ADR-0028, ticket 092), under no closing: only the newest entry of the focus
    /// followed, once its text was read right before the caret, alone. As an undo does, it restores the as-typed text, its
    /// Space and the layout, removes the correction's label, counts for the rule of undos (ADR-0043; a manual conversion does
    /// not, decision of the user) and is journalled. What the buffer held no longer tells the text: the next token is unproved.
    /// </summary>
    private async Task UndoFromJournalAsync(CorrectionJournalEntry entry)
    {
        EndCycle();
        CloseUndoWindow();
        ForgetCorrectedWord();
        EndHint(ignored: false);
        if (!ReferenceEquals(UndoableHere(), entry))
        {
            return;
        }

        LayoutId before = _layouts.Current;
        LayoutId? restored = entry.TargetLayout is null ? null : entry.SourceLayout;
        string shown = TextLeftBy(entry);
        var plan = new ReplacementPlan(shown.Length, entry.AsTyped, entry.Boundary, restored, expectedText: shown);
        VerifyResult verification = await VerifyAsync(shown, standsAlone: true);
        if (verification != VerifyResult.Ok)
        {
            _diagnostics.Count(verification == VerifyResult.Mismatch ? NoActionReason.VerifyMismatch : NoActionReason.VerifyUnavailable);
            ReadForTheJournalIn(_selectionSettles);
            return;
        }

        long injectionStart = _time.GetTimestamp();
        InjectionResult injection = await _injector.ApplyAsync(plan, heldGate: null);
        _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
        switch (injection.Status)
        {
            case InjectionStatus.Applied:
                _diagnostics.Count(CorrectionOutcome.Undone);
                _buffer.ForgetText();
                _lastWord = null;
                bool switched = restored is LayoutId source && await SwitchAsync(source);
                if (restored is not null && !switched)
                {
                    _diagnostics.Count(CorrectionOutcome.SwitchUnconfirmed);
                }

                if (!entry.IsManual)
                {
                    CountUndo(entry);
                }

                if (entry.Label is { } label)
                {
                    _contextHistories.Remove(entry.Focus, label, entry.LabelsReplaced);
                }

                RecordInJournal(UndoOf(entry, before, restored, switched));
                return;

            case InjectionStatus.Partial:
                _diagnostics.Count(CorrectionOutcome.Partial);
                _buffer.ForgetCurrent();
                _lastWord = null;
                return;

            default:
                _diagnostics.Count(CorrectionOutcome.NotInserted);
                return;
        }
    }

    /// <summary>
    /// A typo hint pending (ticket 085): what is published, what its suggestion has for the token itself, the word it would name in a typo exception, the layout accepting it
    /// switches to, and the focus and keys of the token it belongs to. Holds typed content: in memory only.
    /// </summary>
    private sealed record PendingHint(TypoHint Hint, string TokenText, TypoWord Word, LayoutId? TargetLayout, FocusContextId Focus, Keystroke[] Keys);

    /// <summary>No selection: the ports of an engine created without the selection's (ticket 029), which answer nothing.</summary>
    private sealed class NoSelection : ISelectionReader, IClipboardBridge
    {
        internal static NoSelection Instance { get; } = new();

        public Task<string?> GetSelectionAsync(TimeSpan timeout) => Task.FromResult<string?>(null);

        public Task<string?> CopySelectionAsync(TimeSpan timeout) => Task.FromResult<string?>(null);
    }

    /// <summary>How far an open undo window is (ADR-0050).</summary>
    private enum UndoStep
    {
        /// <summary>No key since the correction.</summary>
        Open,

        /// <summary>The Backspace that deleted the correction's Space, or the one that undid it, is still down.</summary>
        BackspaceDown,

        /// <summary>That Backspace was released: the next one undoes the correction, or deletes the undone text.</summary>
        Pending,
    }

    /// <summary>
    /// An open undo window (ADR-0025): its number, the correction it may undo, the token buffer before the correction's
    /// boundary and whether it was a retroactive pair's. Once the correction is undone, the deletion window of the same
    /// correction (ADR-0051). Holds typed content: in memory only.
    /// </summary>
    private sealed record UndoWindow(long Number, CorrectionJournalEntry Correction, TokenBuffer.Saved Before, bool IsPair)
    {
        /// <summary>Whether it is a deletion window: its Backspace deletes the undone text.</summary>
        internal bool DeletesUndoneText { get; init; }

        /// <summary>The timer that closes it; set once it is open.</summary>
        internal ITimer? Timer { get; init; }

        internal UndoStep Step { get; set; }
    }

    /// <summary>
    /// A word addition the tray asked for (ADR-0073): the focus whose selection it reads, the timers that have it read and that
    /// end it, and whether a reading gave nothing.
    /// </summary>
    private sealed record TrayAddition(long Number, FocusContextId Focus, ITimer Settles, ITimer Expires)
    {
        internal bool WasRead { get; set; }
    }

    /// <summary>
    /// The last word (CONTEXT, ticket 028): the keys of the last finished token, the layout whose rendering of them is on
    /// screen, the text's language (null where it is unknown), and the password status of the focus it was typed in. Holds
    /// typed content: in memory only. It is unfinished where an undo made it the current token again (ADR-0050).
    /// </summary>
    private sealed record LastWord(Keystroke[] Keys, LayoutInfo Shown, string? Language, PasswordStatus PasswordStatus, bool IsUnfinished = false);

    /// <summary>
    /// A conversion cycle (CONTEXT, ticket 028): whether it converts the previous token, its focus and that focus's password
    /// status, the token's keys, its texts with the original last, which of them is on screen, and whether the last switch
    /// was confirmed.
    /// </summary>
    /// <summary>
    /// A selection's conversion cycle (CONTEXT: selection conversion, ticket 029): its texts with the selection last, which of
    /// them is on screen, and whether one was typed already (the selection is gone then).
    /// </summary>
    private sealed record SelectionCycle(List<SelectionTarget> Texts)
    {
        internal int OnScreen { get; set; }

        internal bool Typed { get; set; }
    }

    private sealed record ConversionCycle(bool OfPrevious, FocusContextId Focus, PasswordStatus PasswordStatus, Keystroke[] Keys, List<ManualTarget> Texts)
    {
        internal int OnScreen { get; set; }

        internal bool Switched { get; set; }
    }
}
