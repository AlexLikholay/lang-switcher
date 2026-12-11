using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 026): the keyboard source the tracer host gives its engine. It passes everything to the hook's
/// keyboard source and keeps the arming the engine published last, so that the host can tell whether the gate is armed.
/// </summary>
/// <param name="inner">The hook's keyboard source.</param>
internal sealed class TracerKeyboard(IKeyboardSource inner) : IKeyboardSource
{
    private readonly IKeyboardSource _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private volatile bool _isArmed;

    /// <summary>Whether the arming the engine published last lets the gate hold a boundary; read on any thread.</summary>
    internal bool IsArmed => _isArmed;

    /// <inheritdoc/>
    public IAsyncEnumerable<InputEvent> Events => _inner.Events;

    /// <inheritdoc/>
    public void SetArming(GateArming arming)
    {
        _inner.SetArming(arming);
        _isArmed = arming.IsArmed;
    }

    /// <inheritdoc/>
    public void OpenGate(GateRelease release) => _inner.OpenGate(release);

    /// <inheritdoc/>
    public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => _inner.SetHotkeys(bindings);
}
