using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary><c>Render(K, L)</c> (CONTEXT: render): the text a key sequence types in a layout.</summary>
internal static class Rendering
{
    /// <summary>The text the keys type in a layout, one entry of its map per key.</summary>
    /// <param name="keys">The key sequence.</param>
    /// <param name="map">The layout's map.</param>
    /// <returns>
    /// The text; <see langword="null"/> when a key types nothing in that layout or is a dead key there, since the text is
    /// then unknown (ADR-0003: tokens with dead keys are not converted in v1).
    /// </returns>
    internal static string? Render(ReadOnlySpan<Keystroke> keys, LayoutMap map)
    {
        var text = new StringBuilder(keys.Length);
        foreach (Keystroke key in keys)
        {
            if (map.Lookup(key.Code, key.Modifiers) is not { IsDeadKey: false } entry)
            {
                return null;
            }

            text.Append(entry.Text);
        }

        return text.ToString();
    }
}
