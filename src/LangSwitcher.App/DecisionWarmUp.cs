using System.Runtime.CompilerServices;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App;

/// <summary>
/// Warms the decision path before the engine arms the gate (ticket 075's note, decision of the user, 2026-12-17): the first
/// decision of a process took 45–105 ms on <c>windows-latest</c> (ticket 006), past the gate's 150 ms watchdog with an
/// injection and a switch after it. A throwaway engine on the real lexicons, thresholds and installed layouts decides a few
/// held boundaries in memory: words of the enabled languages typed in another layout, so that the token buffer, the policy,
/// scoring and the correction flow up to the injection run once. It touches nothing outside: its keyboard, layouts, focus,
/// injector, verifier and user data are its own and keep nothing; it reports no diagnostics.
/// </summary>
internal static class DecisionWarmUp
{
    /// <summary>Common words typed in another layout, so that a candidate is eligible where the pack has the word.</summary>
    private static readonly (string Language, string Word)[] _words = [("en", "hello"), ("ru", "привет"), ("uk", "привіт")];

    private static readonly ScanCode _space = new(0x39, IsExtended: false);

    /// <summary>Runs the warm-up on the calling thread.</summary>
    /// <returns>Whether it ran to its end; a fault is counted (<see cref="AppDiagnostic.WarmUpFailed"/>), never thrown.</returns>
    internal static bool Run(
        ILexiconProvider lexicons,
        Thresholds thresholds,
        IReadOnlySet<string> enabledLanguages,
        IReadOnlyList<LayoutInfo> installed,
        EngineSettings settings,
        IDiagnosticsSink diagnostics)
    {
        try
        {
            var layouts = new WarmUpLayouts(installed);
            var keyboard = new WarmUpKeyboard(Tokens(installed, enabledLanguages), layouts);
            var engine = new Engine(
                keyboard,
                layouts,
                new WarmUpFocus(),
                new WarmUpInjector(),
                new WarmUpVerifier(),
                new WarmUpSelection(),
                new WarmUpSelection(),
                lexicons,
                new WarmUpUserData(),
                enabledLanguages,
                thresholds,
                NullDiagnostics.Instance,
                TimeProvider.System,
                settings);
            engine.Run();
            return true;
        }
        catch (Exception)
        {
            diagnostics.Count(AppDiagnostic.WarmUpFailed);
            return false;
        }
    }

    /// <summary>For each word whose language has an installed layout, its keys there, played while another layout is current.</summary>
    internal static List<(LayoutId Current, ScanCode[] Keys)> Tokens(IReadOnlyList<LayoutInfo> installed, IReadOnlySet<string> enabledLanguages)
    {
        List<(LayoutId, ScanCode[])> tokens = [];
        foreach ((string language, string word) in _words)
        {
            LayoutInfo? target = installed.FirstOrDefault(layout => layout.Language == language && enabledLanguages.Contains(language));
            LayoutInfo? current = installed.FirstOrDefault(layout => layout.Language != language);
            if (target is null || current is null)
            {
                continue;
            }

            ScanCode[] keys = [.. word.Select(letter => target.Map.Entries.FirstOrDefault(
                entry => entry.Modifiers == ModifierState.None && !entry.IsDeadKey && entry.Text == letter.ToString()).Code)];
            if (keys.All(key => key.MakeCode != 0))
            {
                tokens.Add((current.Id, keys));
            }
        }

        return tokens;
    }

    private sealed class WarmUpKeyboard(List<(LayoutId Current, ScanCode[] Keys)> tokens, WarmUpLayouts layouts) : IKeyboardSource
    {
        public IAsyncEnumerable<InputEvent> Events => Play();

        public void SetArming(GateArming arming)
        {
        }

        public void OpenGate(GateRelease release)
        {
        }

        public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings)
        {
        }

        private async IAsyncEnumerable<InputEvent> Play([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            long epoch = 0;
            foreach ((LayoutId current, ScanCode[] keys) in tokens)
            {
                layouts.Current = current;
                foreach (ScanCode key in keys)
                {
                    yield return new KeystrokeEvent(Key(key, KeyKind.Printable, KeyDirection.Down));
                    yield return new KeystrokeEvent(Key(key, KeyKind.Printable, KeyDirection.Up));
                }

                yield return new BoundaryHeld(Key(_space, KeyKind.Space, KeyDirection.Down), new GateEpoch(++epoch));
                yield return new KeystrokeEvent(Key(_space, KeyKind.Space, KeyDirection.Up));
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        private static Keystroke Key(ScanCode code, KeyKind kind, KeyDirection direction) =>
            new(code, kind, ModifierState.None, direction, Environment.TickCount64);
    }

    private sealed class WarmUpLayouts(IReadOnlyList<LayoutInfo> installed) : ILayoutService
    {
        public event EventHandler<LayoutChanged>? Changed
        {
            add { }
            remove { }
        }

        public IReadOnlyList<LayoutInfo> Installed { get; } = installed;

        public LayoutId Current { get; set; }

        public Task<bool> SwitchToAsync(LayoutId target, TimeSpan confirmTimeout) => Task.FromResult(false);
    }

    private sealed class WarmUpFocus : IFocusContextProvider
    {
        public event EventHandler<FocusSnapshot>? Changed
        {
            add { }
            remove { }
        }

        public FocusSnapshot Current { get; } =
            new(new FocusContextId("warm-up"), "warm-up", PasswordStatus.NotPassword, IsElevated: false, CanReadText: false, CanReadSelection: false);
    }

    private sealed class WarmUpInjector : ITextInjector
    {
        public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate) =>
            Task.FromResult(new InjectionResult(InjectionStatus.NotInserted, 0, 0));
    }

    private sealed class WarmUpVerifier : ITextVerifier
    {
        public Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout) => Task.FromResult(VerifyResult.Unavailable);

        public Task<VerifyResult> WordBeforeCaretIsAsync(string expected, TimeSpan timeout) => Task.FromResult(VerifyResult.Unavailable);

        public Task<VerifyResult> TextBeforeCaretIsAsync(string expected, TimeSpan timeout) => Task.FromResult(VerifyResult.Unavailable);
    }

    private sealed class WarmUpSelection : ISelectionReader, IClipboardBridge
    {
        public Task<string?> GetSelectionAsync(TimeSpan timeout) => Task.FromResult<string?>(null);

        public Task<string?> CopySelectionAsync(TimeSpan timeout) => Task.FromResult<string?>(null);
    }

    private sealed class WarmUpUserData : IUserStore
    {
        public bool ContainsWord(string language, ReadOnlySpan<char> word) => false;

        public bool HasException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage) => false;

        public void AddWord(string language, string word, UserLexiconSource source)
        {
        }

        public void AddException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage, ExceptionSource source)
        {
        }

        public bool HasTypoException(string language, ReadOnlySpan<char> word) => false;

        public void AddTypoException(string language, string word, TypoExceptionSource source)
        {
        }
    }
}
