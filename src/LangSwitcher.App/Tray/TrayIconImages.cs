using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace LangSwitcher.App.Tray;

/// <summary>
/// The picture of each <see cref="TrayIconLook"/> for the tray's XAML (ticket 091): an icon with a frame for every taskbar
/// scale, drawn the first time the look is shown and kept, as a flash shows the same two again and again.
/// </summary>
internal sealed class TrayIconImages : IValueConverter
{
    /// <summary>A small icon's size at 100, 125, 150, 175, 200, 250 and 300 %.</summary>
    internal static IReadOnlyList<int> Sizes { get; } = [16, 20, 24, 28, 32, 40, 48];

    private readonly Dictionary<TrayIconLook, WindowIcon> _icons = [];

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not TrayIconLook look)
        {
            return null;
        }

        if (!_icons.TryGetValue(look, out WindowIcon? icon))
        {
            using var stream = new MemoryStream(IconFile(look));
            icon = new WindowIcon(stream);
            _icons.Add(look, icon);
        }

        return icon;
    }

    /// <inheritdoc/>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();

    /// <summary>A look's icon as an ICO file, each frame a PNG.</summary>
    internal static byte[] IconFile(TrayIconLook look)
    {
        List<byte[]> frames = [];
        foreach (int size in Sizes)
        {
            using RenderTargetBitmap bitmap = TrayIconDrawing.Draw(look, size);
            using var png = new MemoryStream();
            bitmap.Save(png, new PngBitmapEncoderOptions());
            frames.Add(png.ToArray());
        }

        // ICONDIR, an ICONDIRENTRY for each frame, then the frames.
        const int DirectorySize = 6;
        const int EntrySize = 16;
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)frames.Count);
        int offset = DirectorySize + (EntrySize * frames.Count);
        for (int i = 0; i < frames.Count; i++)
        {
            writer.Write((byte)Sizes[i]);
            writer.Write((byte)Sizes[i]);
            writer.Write((ushort)0); // no palette
            writer.Write((ushort)1); // planes
            writer.Write((ushort)32); // bits per pixel
            writer.Write(frames[i].Length);
            writer.Write(offset);
            offset += frames[i].Length;
        }

        foreach (byte[] frame in frames)
        {
            writer.Write(frame);
        }

        writer.Flush();
        return file.ToArray();
    }
}
