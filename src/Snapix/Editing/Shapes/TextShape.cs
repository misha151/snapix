using System.Drawing.Drawing2D;
using Snapix.UI;

namespace Snapix.Editing.Shapes;

/// <summary>Надпись с тёмной обводкой — читается на любом фоне.</summary>
internal sealed class TextShape(ShapeStyle style, Point location, string text) : IShape
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(text);

    public void Update(Point point) { }

    public Rectangle Bounds =>
        new(location.X - 8, location.Y - 8,
            (int)(style.FontPx * Math.Max(1, text.Length)) + 16,
            (int)(style.FontPx * 1.6f * text.Split('\n').Length) + 16);

    public void Draw(Graphics g, Bitmap source)
    {
        if (IsEmpty) return;
        using var family = new FontFamily(Theme.UiFontFamily);
        using var path = new GraphicsPath();
        path.AddString(text, family, (int)FontStyle.Bold, style.FontPx, location, StringFormat.GenericTypographic);
        using var outline = new Pen(Color.FromArgb(170, 0, 0, 0), Math.Max(2f, style.FontPx / 6f)) { LineJoin = LineJoin.Round };
        g.DrawPath(outline, path);
        using var fill = new SolidBrush(style.Color);
        g.FillPath(fill, path);
    }
}
