using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 021; ticket 090 replaces it with the focus provider of ticket 070): the focus as the tracer host
/// takes it. The focused input of a process on the allowlist is taken to be a classified field that is no password
/// field, as the host has armed the gate there since ticket 015; every other focus is not classified, so the engine
/// buffers nothing for it (ADR-0010). One focus context per process: switching between two windows of the same process
/// is no focus change here.
/// </summary>
/// <remarks>
/// Thread-safe: the host follows the foreground on the foreground watcher's thread, one call at a time, and the engine
/// reads <see cref="Current"/> on its own thread.
/// </remarks>
internal sealed class TracerFocus : IFocusContextProvider
{
    private readonly Lock _lock = new();
    private FocusSnapshot _current;

    /// <inheritdoc/>
    public event EventHandler<FocusSnapshot>? Changed;

    /// <inheritdoc/>
    public FocusSnapshot Current
    {
        get
        {
            lock (_lock)
            {
                return _current;
            }
        }
    }

    /// <summary>Follows the foreground process: reports the focus it stands for, when that changed.</summary>
    /// <param name="processName">The image file name of the foreground window's process; <see langword="null"/> when unknown.</param>
    /// <param name="allowed">Whether the process is on the allowlist.</param>
    internal void Follow(string? processName, bool allowed)
    {
        FocusSnapshot snapshot = allowed && processName is not null
            ? new FocusSnapshot(
                new FocusContextId($"tracer:{processName}"),
                processName,
                PasswordStatus.NotPassword,
                IsElevated: false,
                CanReadText: false,
                CanReadSelection: false)
            : default;
        lock (_lock)
        {
            if (snapshot == _current)
            {
                return;
            }

            _current = snapshot;
        }

        Changed?.Invoke(this, snapshot);
    }
}
