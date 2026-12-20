using System.Buffers.Binary;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using LangSwitcher.App.Tray;
using LangSwitcher.Core;

namespace LangSwitcher.App.Tests.Tray;

/// <summary>
/// The tray's pictures (ticket 091): every state and language tells apart at every size, the ink reads on its tile whatever
/// the taskbar, and the icon file has a frame for each taskbar scale. Legibility itself is judged by eye (the ticket's manual
/// check).
/// </summary>
public sealed class TrayIconImagesTests(TrayUiFixture ui)
{
    /// <summary>WCAG's contrast for text.</summary>
    private const double MinContrast = 4.5;

    private static IEnumerable<TrayIconLook> Looks =>
        Enum.GetValues<EngineState>().Select(state => new TrayIconLook(state, "EN", IsFlashing: false))
            .Append(new TrayIconLook(EngineState.Active, "EN", IsFlashing: true))
            .Append(new TrayIconLook(EngineState.Active, "EN", IsFlashing: false, HasHint: true));

    [Fact]
    public async Task EveryStateTheFlashAndTheHint_HasItsOwnPicture_AtEverySize()
    {
        string[][] pictures = await ui.OnUiThread(() => TrayIconImages.Sizes.Select(size => Looks.Select(look => Pixels(look, size)).ToArray()).ToArray());

        Assert.All(pictures, ofSize => Assert.Equal(ofSize.Length, ofSize.Distinct(StringComparer.Ordinal).Count()));
    }

    [Fact]
    public async Task AHint_IsToldByItsMark_NotByItsColourAlone()
    {
        // Under the flash every tile is green: what is left to tell the hint by is its mark.
        string[][] pictures = await ui.OnUiThread(() => TrayIconImages.Sizes
            .Select(size => new[] { false, true }.Select(hasHint => Pixels(new TrayIconLook(EngineState.Active, "EN", IsFlashing: true, hasHint), size)).ToArray()).ToArray());

        Assert.All(pictures, ofSize => Assert.NotEqual(ofSize[0], ofSize[1]));
    }

    [Fact]
    public async Task AHint_LooksAlike_InEachStateThatGivesOne()
    {
        string[] pictures = await ui.OnUiThread(() => new[] { EngineState.Active, EngineState.Degraded }
            .Select(state => Pixels(new TrayIconLook(state, "EN", IsFlashing: false, HasHint: true), 16)).ToArray());

        Assert.Equal(pictures[0], pictures[1]);
    }

    [Fact]
    public async Task EveryLanguage_HasItsOwnPicture()
    {
        string[] pictures = await ui.OnUiThread(() => new[] { "EN", "RU", "UK", "?", string.Empty }.Select(label => Pixels(new TrayIconLook(EngineState.Active, label, false), 16)).ToArray());

        Assert.Equal(pictures.Length, pictures.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TheInk_ReadsOnEveryTile() =>
        Assert.All(Looks, look =>
        {
            TrayIconPalette palette = TrayIconPalette.Of(look);
            Assert.True(Contrast(palette.Tile, palette.Ink) >= MinContrast, $"{look}: contrast {Contrast(palette.Tile, palette.Ink):0.0}.");
        });

    [Fact]
    public async Task TheIconFile_HasAPngFrameForEachTaskbarScale()
    {
        byte[] file = await ui.OnUiThread(() => TrayIconImages.IconFile(new TrayIconLook(EngineState.Degraded, "RU", false)));

        Assert.Equal([0, 0, 1, 0, (byte)TrayIconImages.Sizes.Count, 0], file[..6]);
        for (int i = 0; i < TrayIconImages.Sizes.Count; i++)
        {
            ReadOnlySpan<byte> entry = file.AsSpan(6 + (16 * i), 16);
            int length = BinaryPrimitives.ReadInt32LittleEndian(entry[8..]);
            int offset = BinaryPrimitives.ReadInt32LittleEndian(entry[12..]);
            ReadOnlySpan<byte> png = file.AsSpan(offset, length);
            Assert.Equal(TrayIconImages.Sizes[i], entry[0]);
            Assert.True(png[1..].StartsWith("PNG"u8));
            Assert.Equal(TrayIconImages.Sizes[i], BinaryPrimitives.ReadInt32BigEndian(png[16..]));
        }
    }

    [Fact]
    public async Task ALook_IsDrawnOnce()
    {
        bool same = await ui.OnUiThread(() =>
        {
            var images = new TrayIconImages();
            var look = new TrayIconLook(EngineState.Paused, "UK", false);
            return ReferenceEquals(Convert(images, look), Convert(images, look));
        });

        Assert.True(same);
    }

    private static object? Convert(TrayIconImages images, TrayIconLook look) => images.Convert(look, typeof(object), null, System.Globalization.CultureInfo.InvariantCulture);

    private static unsafe string Pixels(TrayIconLook look, int size)
    {
        using RenderTargetBitmap bitmap = TrayIconDrawing.Draw(look, size);
        byte[] pixels = new byte[size * size * 4];
        fixed (byte* first = pixels)
        {
            bitmap.CopyPixels(new PixelRect(0, 0, size, size), (nint)first, pixels.Length, size * 4);
        }

        return System.Convert.ToHexString(pixels);
    }

    private static double Contrast(Color one, Color other)
    {
        double a = Luminance(one);
        double b = Luminance(other);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color) => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(byte channel)
    {
        double value = channel / 255.0;
        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
