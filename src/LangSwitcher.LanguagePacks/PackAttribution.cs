using System.Text;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The attribution text of a pack (CONTEXT: pack attribution; ticket 046), which the builder writes next to the pack and About shows (ticket 096): every source of the
/// manifest's licence ledger, in its order, as "name, version (licence)" and its attribution on the next line, a blank line
/// between sources. No labels, so About can show it under its own, in any UI language; Unix line endings on every OS.
/// </summary>
public static class PackAttribution
{
    /// <summary>The attribution text of a pack's manifest.</summary>
    /// <param name="manifest">The pack's manifest.</param>
    /// <returns>The text.</returns>
    public static string Text(PackManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        StringBuilder text = new();
        foreach (PackSource source in manifest.Sources)
        {
            if (text.Length > 0)
            {
                text.Append('\n');
            }

            text.Append(source.Name).Append(", ").Append(source.Version).Append(" (").Append(source.License).Append(")\n")
                .Append(source.Attribution).Append('\n');
        }

        return text.ToString();
    }
}
