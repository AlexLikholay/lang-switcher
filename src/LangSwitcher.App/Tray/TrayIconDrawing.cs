using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using LangSwitcher.Core;

namespace LangSwitcher.App.Tray;

/// <summary>
/// Draws a tray icon (ticket 091): a tile of the state's colour, the language's label on it and, in every state but
/// <c>Active</c>, the state's mark under the label, so that no state is told by its colour alone: two bars paused, a bar
/// excluded, dots a password field, a cross an elevated window, two dashes degraded. A pending typo hint has the wavy line of
/// a spelling checker in their place (ticket 087). Drawn at each size anew, on a grid of
/// 16 units, its edges on whole pixels.
/// </summary>
internal static class TrayIconDrawing
{
    private const double Grid = 16;

    /// <summary>Two units of the tile stay free on either side of the label (the user's remark on the first icons, 2026-12-19).</summary>
    private const double LabelWidth = 12;

    private static readonly Vector _dpi = new(96, 96);
    private static readonly Typeface _typeface = new("Segoe UI", FontStyle.Normal, FontWeight.Bold);

    /// <summary>The icon of a look as a bitmap of a size in pixels.</summary>
    internal static RenderTargetBitmap Draw(TrayIconLook look, int size)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(size, size), _dpi);
        using DrawingContext context = bitmap.CreateDrawingContext();
        TrayIconPalette palette = TrayIconPalette.Of(look);
        var ink = new ImmutableSolidColorBrush(palette.Ink);
        double unit = size / Grid;
        context.DrawRectangle(new ImmutableSolidColorBrush(palette.Tile), null, new RoundedRect(new Rect(0, 0, size, size), 3 * unit));
        DrawLabel(context, look, ink, size, unit);
        DrawMark(context, look, ink, size / 2.0, unit);
        return bitmap;
    }

    private static void DrawLabel(DrawingContext context, TrayIconLook look, IBrush ink, int size, double unit)
    {
        if (look.Label.Length == 0)
        {
            return;
        }

        var text = new FormattedText(look.Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _typeface, 10 * unit, ink);
        if (text.BuildGeometry(default) is not { Bounds: { Width: > 0, Height: > 0 } bounds } letters)
        {
            return;
        }

        bool isMarked = look.HasHint || look.State != EngineState.Active;
        double height = (isMarked ? 7 : 8) * unit;
        double scaleY = height / bounds.Height;
        double scaleX = Math.Min(LabelWidth * unit / bounds.Width, scaleY);
        double left = (size - (bounds.Width * scaleX)) / 2;
        double top = Math.Round(isMarked ? 2 * unit : (size - height) / 2);
        letters.Transform = new MatrixTransform(
            Matrix.CreateTranslation(-bounds.X, -bounds.Y) * Matrix.CreateScale(scaleX, scaleY) * Matrix.CreateTranslation(left, top));
        context.DrawGeometry(ink, null, letters);
    }

    private static void DrawMark(DrawingContext context, TrayIconLook look, IImmutableSolidColorBrush ink, double centre, double unit)
    {
        double top = Math.Round(11 * unit);
        double height = Math.Round(3.5 * unit);
        double stroke = Math.Max(1, Math.Round(1.6 * unit));
        double middle = top + Math.Round((height - stroke) / 2);
        if (look.HasHint)
        {
            DrawWave(context, new ImmutablePen(ink, stroke), centre, top + (height / 2), unit);
            return;
        }

        switch (look.State)
        {
            case EngineState.Paused:
                context.FillRectangle(ink, new Rect(Math.Round(centre - unit) - stroke, top, stroke, height));
                context.FillRectangle(ink, new Rect(Math.Round(centre + unit), top, stroke, height));
                break;
            case EngineState.Excluded:
                context.FillRectangle(ink, new Rect(Math.Round(centre - (4 * unit)), middle, Math.Round(8 * unit), stroke));
                break;
            case EngineState.PasswordField:
                for (int dot = -1; dot <= 1; dot++)
                {
                    context.DrawEllipse(ink, null, new Point(centre + (dot * 4 * unit), top + (height / 2)), 1.3 * unit, 1.3 * unit);
                }

                break;
            case EngineState.Unsupported:
                var pen = new ImmutablePen(ink, 1.4 * unit);
                double half = height / 2;
                context.DrawLine(pen, new Point(centre - half, top), new Point(centre + half, top + height));
                context.DrawLine(pen, new Point(centre + half, top), new Point(centre - half, top + height));
                break;
            case EngineState.Degraded:
                context.FillRectangle(ink, new Rect(Math.Round(centre - (4.5 * unit)), middle, Math.Round(3 * unit), stroke));
                context.FillRectangle(ink, new Rect(Math.Round(centre + (1.5 * unit)), middle, Math.Round(3 * unit), stroke));
                break;
            default:
                break;
        }
    }

    private static void DrawWave(DrawingContext context, ImmutablePen pen, double centre, double middle, double unit)
    {
        const int Strokes = 4;
        double step = 3 * unit;
        double rise = 1.2 * unit;
        double left = centre - (Strokes * step / 2);
        for (int i = 0; i < Strokes; i++)
        {
            double from = i % 2 == 0 ? rise : -rise;
            context.DrawLine(pen, new Point(left + (i * step), middle + from), new Point(left + ((i + 1) * step), middle - from));
        }
    }
}
