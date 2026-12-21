using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The engine's state (ARCHITECTURE §4.2, ticket 031; decisions of 2026-12-04), from what the engine follows: whether the
/// user paused it, the focus snapshot and its app profile, and whether an enabled language has no pack. Where several
/// states apply, the first wins: <c>Paused</c>, <c>Unsupported</c>, <c>Excluded</c>, <c>PasswordField</c>, <c>Degraded</c>,
/// <c>Active</c>. The engine thread alone touches it.
/// </summary>
/// <param name="degraded">Whether a language enabled in the settings has no pack.</param>
internal sealed class EngineStateMachine(bool degraded)
{
    private bool _paused;
    private bool _degraded = degraded;

    /// <summary>What the focus followed calls for, the pause aside.</summary>
    private EngineState _focusState = degraded ? EngineState.Degraded : EngineState.Active;

    /// <summary>The state.</summary>
    internal EngineState State => _paused ? EngineState.Paused : _focusState;

    /// <summary>Whether the engine corrects automatically, and arms the gate for it: <c>Active</c> and <c>Degraded</c> only.</summary>
    internal bool CorrectsAutomatically => State is EngineState.Active or EngineState.Degraded;

    /// <summary>
    /// Whether keys may be buffered in the focus followed: not in an excluded application or an elevated window, paused or
    /// not. The token buffer keeps nothing in a password field or a focus that is not classified anyway.
    /// </summary>
    internal bool FocusMayBuffer => _focusState is not (EngineState.Excluded or EngineState.Unsupported);

    /// <summary>
    /// Whether the focus followed allows manual conversion, paused or not (decision of 2026-12-04): a classified focus that
    /// is no password field, in no excluded application or elevated window.
    /// </summary>
    internal bool FocusAllowsManualConversion { get; private set; }

    /// <summary>
    /// A language enabled in the settings turned out to have no pack (the engine looks when it starts, on its thread): where
    /// the focus called for <c>Active</c>, it calls for <c>Degraded</c> from now on.
    /// </summary>
    /// <returns>Whether the state changed.</returns>
    internal bool Degrade() => Change(() =>
    {
        _degraded = true;
        if (_focusState == EngineState.Active)
        {
            _focusState = EngineState.Degraded;
        }
    });

    /// <summary>
    /// Every enabled language has a pack again (ticket 093: the settings changed): where the focus called for <c>Degraded</c>,
    /// it calls for <c>Active</c> from now on.
    /// </summary>
    /// <returns>Whether the state changed.</returns>
    internal bool Restore() => Change(() =>
    {
        _degraded = false;
        if (_focusState == EngineState.Degraded)
        {
            _focusState = EngineState.Active;
        }
    });

    /// <summary>The user pauses the engine.</summary>
    /// <returns>Whether the state changed.</returns>
    internal bool Pause() => Change(() => _paused = true);

    /// <summary>The user resumes the engine: the state is the focus's again.</summary>
    /// <returns>Whether the state changed.</returns>
    internal bool Resume() => Change(() => _paused = false);

    /// <summary>Follows a focus snapshot, with the app profile of its application.</summary>
    /// <param name="focus">The snapshot.</param>
    /// <param name="profile">Its application's profile.</param>
    /// <returns>Whether the state changed.</returns>
    internal bool Follow(FocusSnapshot focus, AppProfile profile) => Change(() =>
    {
        _focusState = focus.IsElevated ? EngineState.Unsupported
            : profile.IsDisabled ? EngineState.Excluded
            : focus.PasswordStatus == PasswordStatus.Password ? EngineState.PasswordField
            : _degraded ? EngineState.Degraded
            : EngineState.Active;
        FocusAllowsManualConversion = focus.Id != default && _focusState is EngineState.Active or EngineState.Degraded;
    });

    private bool Change(Action change)
    {
        EngineState before = State;
        change();
        return State != before;
    }
}
