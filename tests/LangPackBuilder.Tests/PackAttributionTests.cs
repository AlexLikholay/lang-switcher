using LangSwitcher.LanguagePacks;

namespace LangPackBuilder.Tests;

/// <summary>
/// Ticket 046: the attribution text of a pack, for About (096), made from its manifest's licence ledger: every source
/// in the ledger's order with its version, licence and attribution. No labels, so 096 can show it in any UI language.
/// </summary>
public sealed class PackAttributionTests
{
    private static readonly PackManifest _manifest = new(
        "uk",
        "Cyrillic",
        "абв",
        "'",
        0,
        new Dictionary<char, char>(),
        [
            new PackSource("Hunspell uk_UA", "6.7.5", "MPL-1.1", "Ukrainian Hunspell dictionary, MPL 1.1."),
            new PackSource("OpenSubtitles 2018 frequency list (uk)", "2018", "CC-BY-SA-4.0", "FrequencyWords by Hermit Dave, CC BY-SA 4.0."),
        ],
        ["CC-BY-SA-4.0", "MPL-1.1"]);

    [Fact]
    public void TheText_ListsEverySource_InTheLedgersOrder_WithVersionLicenceAndAttribution()
    {
        Assert.Equal(
            """
            Hunspell uk_UA, 6.7.5 (MPL-1.1)
            Ukrainian Hunspell dictionary, MPL 1.1.

            OpenSubtitles 2018 frequency list (uk), 2018 (CC-BY-SA-4.0)
            FrequencyWords by Hermit Dave, CC BY-SA 4.0.

            """.ReplaceLineEndings("\n"),
            PackAttribution.Text(_manifest));
    }

    [Fact]
    public void TheText_UsesUnixLineEndings_OnEveryOs() =>
        Assert.DoesNotContain('\r', PackAttribution.Text(_manifest));
}
