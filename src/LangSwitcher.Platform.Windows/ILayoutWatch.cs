using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// How the input gate learns of layout changes (ticket 073): it asks at each physical key-down and on the hook thread's
/// tick, so that a change is reported among the keys where the hook first saw it.
/// </summary>
internal interface ILayoutWatch
{
    /// <summary>
    /// Reads the layout of the input with the keyboard focus and tells what changed since the last check, if anything.
    /// Called on the hook thread only, inside hook callbacks too: it must be quick and never block.
    /// </summary>
    LayoutChanged? Check();
}
