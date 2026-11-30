using System.Drawing.Drawing2D;
using Snapix.Editing;
using Snapix.UI;

namespace Snapix.Overlay;

/// <summary>Значки инструментов рисуются линиями — чёткие на любом DPI и не зависят от шрифтов.</summary>
internal static class ToolIcons
{
    public static void Draw(Graphics g, ToolKind kind, RectangleF r, Color color)
    {
        var s = r.Width / 20f;
        using var pen = new Pen(color, 1.7f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var brush = new SolidBrush(color);
        PointF P(float x, float y) => new(r.X + x * s, r.Y + y * s);

        switch (kind)
        {
            case ToolKind.Pen:
                g.DrawLine(pen, P(5, 15), P(13.5f, 6.5f));
                g.DrawLine(pen, P(13.5f, 6.5f), P(15.5f, 8.5f));
                g.DrawLine(pen, P(15.5f, 8.5f), P(7, 17));
                g.DrawLine(pen, P(7, 17), P(4.2f, 17.8f));
                g.DrawLine(pen, P(4.2f, 17.8f), P(5, 15));
                break;
            case ToolKind.Arrow:
                g.DrawLine(pen, P(4, 16), P(14.5f, 5.5f));
                g.FillPolygon(brush, [P(16.5f, 3.5f), P(9.5f, 5f), P(15f, 10.5f)]);
                break;
            case ToolKind.Rect:
                using (var path = Theme.Round(new RectangleF(P(3.5f, 5).X, P(3.5f, 5).Y, 13 * s, 10 * s), 1.5f * s))
                    g.DrawPath(pen, path);
                break;
            case ToolKind.Marker:
                using (var wide = new Pen(Color.FromArgb(150, color), 5f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(wide, P(4, 15), P(16, 6));
                break;
            case ToolKind.Text:
                g.DrawLine(pen, P(4.5f, 4.5f), P(15.5f, 4.5f));
                g.DrawLine(pen, P(10, 4.5f), P(10, 16));
                g.DrawLine(pen, P(7.5f, 16), P(12.5f, 16));
                break;
            case ToolKind.Blur:
                for (var y = 0; y < 3; y++)
                for (var x = 0; x < 3; x++)
                {
                    var alpha = (x + y) % 2 == 0 ? 255 : 110;
                    using var cell = new SolidBrush(Color.FromArgb(alpha, color));
                    g.FillRectangle(cell, r.X + (4 + x * 4.3f) * s, r.Y + (4 + y * 4.3f) * s, 3.6f * s, 3.6f * s);
                }
                break;
            case ToolKind.Number:
                g.DrawEllipse(pen, r.X + 3.5f * s, r.Y + 3.5f * s, 13 * s, 13 * s);
                g.DrawLine(pen, P(8.6f, 8), P(10.6f, 6.6f));
                g.DrawLine(pen, P(10.6f, 6.6f), P(10.6f, 13.4f));
                break;
        }
    }
}
