namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The layouts of ticket 010 plus US-International (it has dead keys), captured once per test class the way
/// LayoutMapDump captures them: loaded for the capture if they are not installed, unloaded afterwards.
/// </summary>
public sealed class CapturedLayouts
{
    private readonly Dictionary<string, CapturedLayout> _byKlid =
        LayoutMapCapture.Capture(Klids).ToDictionary(layout => layout.Layout.Id.Value, StringComparer.Ordinal);

    public static IReadOnlyList<string> Klids { get; } = ["00000409", "00000419", "00000422", "00020422", "00010419", "00020409"];

    public static TheoryData<string> KlidData => [.. Klids];

    internal CapturedLayout this[string klid] => _byKlid[klid];
}
