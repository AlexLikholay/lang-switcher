using System.Globalization;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests.Golden;

/// <summary>
/// Runs a golden case (ticket 032) through the full engine on the fake platform: the layouts, focus, profile, settings,
/// fixture lexicon and user data of its setup; a keystroke script of what it types and its action; and reads the outcome
/// from the text surface, the layout service and the content-free counters. The notation is in <c>tests/golden/README.md</c>.
/// </summary>
internal static class GoldenRunner
{
    /// <summary>The watchdog's timeout: the <c>slow</c> setup makes the first lexicon look-up take this long.</summary>
    internal static readonly TimeSpan Watchdog = TimeSpan.FromMilliseconds(150);

    /// <summary>
    /// The thresholds of <c>thresholds=lowest</c>: every set at the smallest positive value, so that a text converts when it
    /// scores higher than the as-typed text and every other text.
    /// </summary>
    private static readonly ThresholdSet _lowestSet = new(double.Epsilon, double.Epsilon);

    private static readonly Thresholds Lowest =
        new(new ScoringWeights(1, 1, 1, 1, 1), _lowestSet, _lowestSet, _lowestSet, _lowestSet, pair: _lowestSet, typo: new TypoThresholdSets(_lowestSet, _lowestSet, _lowestSet), combined: new TypoThresholdSets(_lowestSet, _lowestSet, _lowestSet));

    /// <summary>The chord of the accept typo fix hotkey, which the <c>accept</c> action presses (ticket 085): Ctrl+H.</summary>
    private static readonly KeyChord _acceptTypoFix = new(ModifierState.Ctrl, new ScanCode(0x23, IsExtended: false));

    /// <summary>The layouts installed when the setup names none.</summary>
    private static readonly string[] _defaultInstalled = ["00000409", "00000419"];

    /// <summary>The process of the focus when the setup names none.</summary>
    private const string DefaultProcess = "editor.exe";

    /// <summary>How long a case's engine may run before the runner gives up on it.</summary>
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Runs a case.</summary>
    /// <param name="golden">The case.</param>
    /// <param name="data">
    /// What the case decides with: the fixture lexicon in Core.Tests, the real packs in EvalHarness (ticket 050).
    /// </param>
    /// <returns>What it ended with.</returns>
    internal static GoldenOutcome Run(GoldenCase golden, GoldenData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Validate(golden);
        IReadOnlyDictionary<string, string> setup = golden.Setup;
        var diagnostics = new RecordingDiagnostics();
        LayoutInfo[] installed = [.. List(setup, "installed", _defaultInstalled).Select(Layout)];
        string process = setup.GetValueOrDefault("process", DefaultProcess);
        string focusKind = setup.GetValueOrDefault("focus", "text");

        bool selection = IsSelection(golden.Action);
        string surface = selection ? GoldenText.Decode(golden.Typed) : GoldenText.Decode(setup.GetValueOrDefault("surface", string.Empty));
        KeystrokeScript script = selection
            ? WithAction(new KeystrokeScript().Select(0, surface.Length), golden.Action)
            : WithAction(Typed(golden.Typed, golden.Layout, Focus(focusKind, process, "other field")), golden.Action);
        var platform = new FakePlatform(installed, new LayoutId(golden.Layout), script, surface);
        platform.Focus.Publish(Focus(focusKind, process, "field"));
        platform.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.AcceptTypoFix, _acceptTypoFix)]);
        if (setup.TryGetValue("autocorrect", out string? autocorrect))
        {
            string[] change = autocorrect.Split('>');
            platform.Surface.AutoCorrect = text => text.EndsWith(change[0], StringComparison.Ordinal) ? text[..^change[0].Length] + change[1] : text;
        }

        if (setup.TryGetValue("verifier", out string? verifier))
        {
            platform.Verifier.CanReadText = verifier == "unavailable" ? false : throw Unknown("verifier", verifier);
        }

        var engine = new Engine(
            setup.TryGetValue("armed", out string? armed)
                ? armed == "always" ? new AlwaysArmedKeyboard(platform.Keyboard) : throw Unknown("armed", armed)
                : platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            data.Lexicons(setup, platform),
            UserData(setup),
            new HashSet<string>(List(setup, "enabled", ["en", "ru", "uk"]), StringComparer.Ordinal),
            setup.GetValueOrDefault("thresholds", "committed") switch
            {
                "committed" => data.Committed,
                "lowest" => Lowest,
                string other => throw Unknown("thresholds", other),
            },
            diagnostics,
            platform.Time,
            new EngineSettings
            {
                RetroactivePairCorrection = !setup.TryGetValue("retro", out string? retro) || (retro == "on" || (retro == "off" ? false : throw Unknown("retro", retro))),
                UndosBeforeException = setup.TryGetValue("undos", out string? undos) ? int.Parse(undos, CultureInfo.InvariantCulture) : null,
                CorrectsUndoneTokens = setup.TryGetValue("undone", out string? undone) && (undone == "correct" ? true : throw Unknown("undone", undone)),
                DeletesUndoneText = setup.TryGetValue("third", out string? third) && (third == "deletes" ? true : throw Unknown("third", third)),
                Profiles = setup.TryGetValue("profile", out string? profile) ? Profiles(profile, process, diagnostics) : AppProfiles.BuiltIn,
                TypoMode = setup.TryGetValue("typo", out string? typo) ? TypoModeOf(typo) : EngineSettings.Default.TypoMode,
            });
        if (setup.ContainsKey("paused"))
        {
            engine.Pause();
        }

        RunUntilStopped(engine);

        return new GoldenOutcome(platform.Surface.Text, platform.Layouts.Current.Value, ReasonOf(diagnostics.Events));
    }

    /// <summary>The typo mode of the <c>typo</c> setup (ticket 082): <c>off</c>, <c>hotkey</c>, <c>hint</c> or <c>auto</c>.</summary>
    private static TypoMode TypoModeOf(string typo) => typo switch
    {
        "off" => TypoMode.Off,
        "hotkey" => TypoMode.Hotkey,
        "hint" => TypoMode.Hint,
        "auto" => TypoMode.Auto,
        _ => throw Unknown("typo", typo),
    };

    /// <summary>Checks that the runner knows a case's layouts, action and typed tokens, without running it.</summary>
    /// <param name="golden">The case.</param>
    /// <exception cref="FormatException">The case names something the runner does not know.</exception>
    internal static void Validate(GoldenCase golden)
    {
        foreach (string layout in List(golden.Setup, "installed", _defaultInstalled).Append(golden.Expected.Layout))
        {
            _ = Layout(layout, golden);
        }

        _ = WithAction(new KeystrokeScript(), golden.Action);
        if (!IsSelection(golden.Action))
        {
            _ = Typed(golden.Typed, golden.Layout, default);
        }
    }

    /// <summary>The message of a case that ended otherwise than it expects: its id and line, the expected and the actual outcome.</summary>
    /// <param name="golden">The case.</param>
    /// <param name="actual">What it ended with.</param>
    internal static string FailureMessage(GoldenCase golden, GoldenOutcome actual) =>
        $"""
        Golden case {golden.Id} ({golden.File}, line {golden.Line}):
          expected: {golden.Expected}
          actual:   {actual}
        """;

    /// <summary>
    /// The reason of a run: the last correction outcome or no action counted (a switch that was not confirmed is no
    /// outcome of its own: the text was corrected); <c>-</c> when none was counted.
    /// </summary>
    private static string ReasonOf(IEnumerable<Enum> events) =>
        events.LastOrDefault(e => e is NoActionReason || e is CorrectionOutcome and not CorrectionOutcome.SwitchUnconfirmed) switch
        {
            NoActionReason reason => $"NoAction({reason})",
            CorrectionOutcome outcome => outcome.ToString(),
            _ => "-",
        };

    /// <summary>The script of what a case types, from the layout current at its start (see the README's notation).</summary>
    /// <param name="typed">The typed column.</param>
    /// <param name="layout">The layout current at the start; its keys type the text until a token says otherwise.</param>
    /// <param name="other">The snapshot <c>{focus other}</c> publishes.</param>
    private static KeystrokeScript Typed(string typed, string layout, FocusSnapshot other)
    {
        var script = new KeystrokeScript();
        Layouts.ById.TryGetValue(layout, out LayoutInfo? keys);
        var text = new System.Text.StringBuilder();

        void Flush()
        {
            if (text.Length > 0)
            {
                _ = script.Type(GoldenText.Decode(text.ToString()), keys ?? throw new FormatException($"No layout types \"{text}\": give its keys with {{keys <layout>}}."));
                _ = text.Clear();
            }
        }

        for (int i = 0; i < typed.Length; i++)
        {
            if (typed[i] == '⌫')
            {
                Flush();
                _ = script.Press(KeyKind.Backspace);
            }
            else if (typed[i] == '{')
            {
                Flush();
                int end = typed.IndexOf('}', i);
                string[] token = (end < 0 ? throw new FormatException($"An unclosed token in \"{typed}\".") : typed[(i + 1)..end]).Split(' ');
                i = end;
                switch (token)
                {
                    case ["manual"]:
                        _ = DoubleRightCtrl(script);
                        break;
                    case ["click"]:
                        _ = script.Click();
                        break;
                    case ["foreign"]:
                        _ = script.ForeignInput();
                        break;
                    case ["focus", "other"]:
                        _ = script.Focus(other);
                        break;
                    case ["switch", string to]:
                        _ = script.SwitchLayout(new LayoutId(to));
                        keys = Layouts.ById.GetValueOrDefault(to, keys!);
                        break;
                    case ["keys", string of]:
                        keys = Layout(of);
                        break;
                    case ["wait", string milliseconds]:
                        _ = script.Wait(int.Parse(milliseconds, CultureInfo.InvariantCulture));
                        break;
                    default:
                        throw new FormatException($"Unknown token {{{string.Join(' ', token)}}}.");
                }
            }
            else
            {
                _ = text.Append(typed[i]);
            }
        }

        Flush();
        return script;
    }

    /// <summary>The script with a case's action after what it typed.</summary>
    private static KeystrokeScript WithAction(KeystrokeScript script, string action) => action switch
    {
        "space" => script.Press(KeyKind.Space),
        "enter" => script.Press(KeyKind.Enter),
        "tab" => script.Press(KeyKind.Tab),
        "undo" => script.Press(KeyKind.Space).Press(KeyKind.Backspace).Press(KeyKind.Backspace),
        "accept" => script.Press(KeyKind.Space).PressHotkey(Hotkey.AcceptTypoFix),
        "manual" or "selection" => DoubleRightCtrl(script),
        "none" => script,
        _ when action.Split('×') is ["manual" or "selection", string count] && int.TryParse(count, CultureInfo.InvariantCulture, out int presses) && presses > 0 =>
            Enumerable.Range(0, presses).Aggregate(script, (playing, _) => DoubleRightCtrl(playing)),
        _ => throw new FormatException($"Unknown action \"{action}\"."),
    };

    /// <summary>
    /// Whether an action converts a selection: the typed column is then the surface's text, selected whole, and each
    /// double Right Ctrl converts it.
    /// </summary>
    private static bool IsSelection(string action) => action == "selection" || action.StartsWith("selection×", StringComparison.Ordinal);

    private static KeystrokeScript DoubleRightCtrl(KeystrokeScript script) => script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl);

    /// <summary>The focus of a case: a classified field of the kind given, in the process given.</summary>
    private static FocusSnapshot Focus(string kind, string process, string name) => new(
        new FocusContextId(name),
        process,
        kind switch
        {
            "text" or "unreadable" or "elevated" => PasswordStatus.NotPassword,
            "password" => PasswordStatus.Password,
            "unknown" => PasswordStatus.Unknown,
            _ => throw Unknown("focus", kind),
        },
        IsElevated: kind == "elevated",
        CanReadText: kind != "unreadable",
        CanReadSelection: true);

    /// <summary>The built-in profiles with one user override for the focus's process: <c>field:value</c>.</summary>
    private static AppProfiles Profiles(string profile, string process, IDiagnosticsSink diagnostics)
    {
        string[] field = profile.Split(':');
        return field.Length == 2
            ? AppProfiles.WithUserOverrides($$"""{ "format": 1, "profiles": [{ "processes": ["{{process}}"], "{{field[0]}}": "{{field[1]}}" }] }""", diagnostics)
            : throw Unknown("profile", profile);
    }

    /// <summary>The user data of the setup: <c>userword=ru:кот</c>, <c>exception=00000409:ghbdtn:en>ru</c>.</summary>
    private static TestUserData UserData(IReadOnlyDictionary<string, string> setup)
    {
        var userData = new TestUserData();
        foreach ((string language, string word) in List(setup, "userword", []).Select(LanguageAndText))
        {
            _ = userData.WithWord(language, word);
        }

        foreach (string exception in List(setup, "exception", []))
        {
            string[] parts = exception.Split(':');
            string[] direction = parts.Length == 3 ? parts[2].Split('>') : throw Unknown("exception", exception);
            _ = userData.WithException(Typing.Keys(Layout(parts[0]), parts[1]), direction[0], direction[1]);
        }

        return userData;
    }

    internal static (string Language, string Text) LanguageAndText(string entry) =>
        entry.Split(':') is [string language, string text] ? (language, text) : throw new FormatException($"\"{entry}\" is no <language>:<text>.");

    /// <summary>The listed short words of the <c>short</c> setup (ADR-0049): <c>&lt;language&gt;:&lt;word&gt;:&lt;from&gt;+&lt;from&gt;,…</c>.</summary>
    internal static IEnumerable<(string Language, string Word, string[] From)> ShortWords(IReadOnlyDictionary<string, string> setup) =>
        Listed(setup, "short");

    /// <summary>The sentence-start words of the <c>start</c> setup (ADR-0056), in the form of <c>short</c>.</summary>
    internal static IEnumerable<(string Language, string Word, string[] From)> SentenceStartWords(IReadOnlyDictionary<string, string> setup) =>
        Listed(setup, "start");

    private static IEnumerable<(string Language, string Word, string[] From)> Listed(IReadOnlyDictionary<string, string> setup, string key) =>
        List(setup, key, []).Select(entry => entry.Split(':') is [string language, string word, string from]
            ? (language, word, from.Split('+'))
            : throw new FormatException($"\"{entry}\" is no <language>:<word>:<from>+<from>."));

    internal static string[] List(IReadOnlyDictionary<string, string> setup, string key, string[] defaults) =>
        setup.TryGetValue(key, out string? value) ? value.Split(',') : defaults;

    private static LayoutInfo Layout(string id) =>
        Layouts.ById.TryGetValue(id, out LayoutInfo? layout) ? layout : throw new FormatException($"Unknown layout {id}.");

    /// <summary>A layout a case names; the current or expected layout may be one that is not installed, and known nowhere.</summary>
    private static string Layout(string id, GoldenCase golden) =>
        Layouts.ById.ContainsKey(id) || id == golden.Layout ? id : throw new FormatException($"Unknown layout {id}.");

    /// <summary>Runs an engine on a thread of its own until its keyboard source's events end.</summary>
    /// <exception cref="TimeoutException">The engine did not stop in time.</exception>
    private static void RunUntilStopped(Engine engine)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                engine.Run();
            }
#pragma warning disable CA1031 // The engine's failure is rethrown on the caller's thread.
            catch (Exception e)
#pragma warning restore CA1031
            {
                failure = e;
            }
        })
        {
            IsBackground = true,
            Name = "Engine (golden case)",
        };
        thread.Start();
        if (!thread.Join(_stopTimeout))
        {
            throw new TimeoutException($"The engine did not stop within {_stopTimeout}.");
        }

        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>The error of a setup value the runner does not know.</summary>
    internal static FormatException Unknown(string key, string value) => new($"Unknown value \"{value}\" of the setup key {key}.");
}

/// <summary>
/// What golden cases decide with (ticket 050): the suite's thresholds, and the lexicons of a case's setup (the keys
/// <c>packs</c>, <c>word</c>, <c>slow</c> and <c>fault</c>) on its platform.
/// </summary>
/// <param name="Committed">
/// The thresholds of <c>thresholds=committed</c>, the default: the fixture thresholds in Core.Tests
/// (tests/golden/thresholds.json, ticket 052), the thresholds of the run on the real packs in EvalHarness.
/// </param>
/// <param name="Lexicons">The lexicons of a case, from its setup, on its platform (whose clock <c>slow</c> moves).</param>
internal sealed record GoldenData(Thresholds Committed, Func<IReadOnlyDictionary<string, string>, FakePlatform, ILexiconProvider> Lexicons);
