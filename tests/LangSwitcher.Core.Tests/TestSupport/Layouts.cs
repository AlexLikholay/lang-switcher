using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// The installed layouts of the tests: layout-map snapshots of real Windows keyboards (ticket 010), copied next to the
/// tests, so that key sequences render as Windows renders them, on any OS. Each layout's id is its KLID.
/// </summary>
internal static class Layouts
{
    private static readonly string _directory = Path.Combine(AppContext.BaseDirectory, "layouts");

    /// <summary>US (<c>00000409</c>), language <c>en</c>.</summary>
    internal static LayoutInfo Us { get; } = Load("00000409");

    /// <summary>Russian (<c>00000419</c>), language <c>ru</c>.</summary>
    internal static LayoutInfo Russian { get; } = Load("00000419");

    /// <summary>Ukrainian (<c>00000422</c>), language <c>uk</c>. It has no apostrophe.</summary>
    internal static LayoutInfo Ukrainian { get; } = Load("00000422");

    /// <summary>Ukrainian (Enhanced) (<c>00020422</c>), language <c>uk</c>: the apostrophe is on the key left of 1, US's backtick.</summary>
    internal static LayoutInfo UkrainianEnhanced { get; } = Load("00020422");

    /// <summary>
    /// Russian (Typewriter) (<c>00010419</c>), language <c>ru</c>: the digits need Shift, and US's slash key types ё, so
    /// keys that type punctuation elsewhere are letters here.
    /// </summary>
    internal static LayoutInfo RussianTypewriter { get; } = Load("00010419");

    /// <summary>
    /// A layout built in the tests, no Windows keyboard: Russian (<c>00000419</c>), language <c>ru</c>, except that the
    /// keys of м, у and е type v, e and t. It types letters of two scripts, which no committed snapshot does (ticket 022):
    /// <c>приvet</c> is typed in it with the keys of US's <c>ghbvet</c>.
    /// </summary>
    internal static LayoutInfo RussianWithLatinLetters { get; } = new(
        new LayoutId("test:ru-latin"),
        "ru",
        new LayoutMap(Russian.Map.Entries.Select(entry => entry with { Text = Latin(entry.Text) })));

    /// <summary>
    /// A layout built in the tests, no Windows keyboard: US's map under another id, language <c>en</c>. It stands for a
    /// second English layout that types the letters as US does, such as US-International (<c>F0010409</c>), which some
    /// programs load into the session next to US (ticket 015).
    /// </summary>
    internal static LayoutInfo UsCopy { get; } = new(new LayoutId("test:en-us-copy"), "en", Us.Map);

    /// <summary>
    /// A layout built in the tests, no Windows keyboard: US's map under the language <c>ru</c>, as Windows lets a language
    /// have any keyboard (the US keyboard added to Russian). It types Latin letters, and its language's script is Cyrillic
    /// (ticket 025).
    /// </summary>
    internal static LayoutInfo UsUnderRussian { get; } = new(new LayoutId("test:ru-us"), "ru", Us.Map);

    /// <summary>
    /// A layout built in the tests, no Windows keyboard: US (<c>00000409</c>), language <c>en</c>, with its apostrophe a
    /// dead key, as on US-International. A token typed there with that key has no known text (ADR-0003).
    /// </summary>
    internal static LayoutInfo UsWithADeadApostrophe { get; } = new(
        new LayoutId("test:en-dead-apostrophe"),
        "en",
        new LayoutMap(Us.Map.Entries.Select(entry =>
            entry.Code == new ScanCode(0x28, IsExtended: false) && entry.Modifiers == ModifierState.None ? entry with { IsDeadKey = true } : entry)));

    /// <summary>Every layout of the tests by its id: the snapshots and the layouts built in the tests (ticket 032).</summary>
    internal static IReadOnlyDictionary<string, LayoutInfo> ById { get; } =
        new[] { Us, Russian, Ukrainian, UkrainianEnhanced, RussianTypewriter, RussianWithLatinLetters, UsCopy, UsUnderRussian, UsWithADeadApostrophe }
            .ToDictionary(layout => layout.Id.Value, StringComparer.Ordinal);

    private static LayoutInfo Load(string klid) => LayoutMapSnapshot.Load(_directory, klid).ToLayoutInfo();

    private static string Latin(string text) => text switch
    {
        "м" => "v",
        "М" => "V",
        "у" => "e",
        "У" => "E",
        "е" => "t",
        "Е" => "T",
        _ => text,
    };
}
