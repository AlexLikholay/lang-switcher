using LangSwitcher.Platform.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake platform (CONTEXT, ADR-0020, ticket 020), wired: one fake clock, one text surface, and every platform port
/// on them. The keyboard source plays the script, and publishes its focus snapshots through <see cref="Focus"/>; nothing
/// is armed, delayed or refused, and the focus is not classified, until a test says so.
/// </summary>
public sealed class FakePlatform
{
    /// <summary>Creates the platform.</summary>
    /// <param name="installed">The installed layouts, e.g. from layout-map snapshots.</param>
    /// <param name="current">The layout active at first.</param>
    /// <param name="script">What the user does.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">Two installed layouts share an id.</exception>
    public FakePlatform(IReadOnlyList<LayoutInfo> installed, LayoutId current, KeystrokeScript script)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(script);
        Time = new FakeTimeProvider();
        Surface = new FakeTextSurface();
        Layouts = new FakeLayoutService(installed, current, Time);
        Focus = new FakeFocusContextProvider();
        Keyboard = new FakeKeyboardSource(script, Surface, Layouts, Focus, Time);
        Injector = new FakeTextInjector(Keyboard);
        Verifier = new FakeTextVerifier(Surface, Time);
        Selection = new FakeSelectionReader(Surface, Time);
        Clipboard = new FakeClipboardBridge(Surface, Time);
    }

    /// <summary>The fake clock of every part.</summary>
    public FakeTimeProvider Time { get; }

    /// <summary>The target's text input.</summary>
    public FakeTextSurface Surface { get; }

    /// <summary>The layouts.</summary>
    public FakeLayoutService Layouts { get; }

    /// <summary>The keyboard source, which plays the script.</summary>
    public FakeKeyboardSource Keyboard { get; }

    /// <summary>The injector, through the keyboard source's gate.</summary>
    public FakeTextInjector Injector { get; }

    /// <summary>The verifier of the surface's text.</summary>
    public FakeTextVerifier Verifier { get; }

    /// <summary>The reader of the surface's selection.</summary>
    public FakeSelectionReader Selection { get; }

    /// <summary>The clipboard bridge to the surface's selection.</summary>
    public FakeClipboardBridge Clipboard { get; }

    /// <summary>The focus context: not classified until a test or the script publishes a snapshot.</summary>
    public FakeFocusContextProvider Focus { get; }
}
