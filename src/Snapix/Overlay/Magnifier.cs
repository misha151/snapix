using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Snapix.UI;

namespace Snapix.Overlay;

/// <summary>Лупа у курсора: пиксели крупно, координаты и цвет под курсором.</summary>
internal sealed class Magnifier
{
    private const int Cells = 15;

    public Rectangle Bounds { get; private set; }

    public void Place(Point cursor, Rectangle monitor, float scale)
    {
        var zoom = (int)(Cells * 9 * scale);
        var info = (int)(38 * scale);
        var gap = (int)(22 * scale);
        var size = new Size(zoom, zoom + info);
        var x = cursor.X + gap;
        var y = cursor.Y + gap;
        if (x + size.Width > monitor.Right) x = cursor.X - gap - size.Width;
        if (y + size.Height > monitor.Bottom) y = cursor.Y - gap - size.Height;
        Bounds = new Rectangle(new Point(x, y), size);
    }

    public void Draw(Graphics g, Bitmap source, Point cursor, Point screenOrigin, float scale)
    {
        var b = Bounds;
        var zoom = b.Width;
        var radius = 8 * scale;
        var state = g.Save();

        using (var bg = Theme.Round(b, radius))
        using (var fill = new SolidBrush(Theme.Panel))
            g.FillPath(fill, bg);

        // пиксели
        using (var clip = Theme.Round(new RectangleF(b.X, b.Y, zoom, zoom), radius))
        {
            g.SetClip(clip);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;
            var half = Cells / 2;
            g.DrawImage(source, new Rectangle(b.X, b.Y, zoom, zoom),
                new Rectangle(cursor.X - half, cursor.Y - half, Cells, Cells), GraphicsUnit.Pixel);
            g.CompositingMode = CompositingMode.SourceOver;
            g.PixelOffsetMode = PixelOffsetMode.Default;

            var cell = zoom / (float)Cells;
            using var grid = new Pen(Color.FromArgb(28, 255, 255, 255));
            for (var i = 1; i < Cells; i++)
            {
                g.DrawLine(grid, b.X + i * cell, b.Y, b.X + i * cell, b.Y + zoom);
                g.DrawLine(grid, b.X, b.Y + i * cell, b.X + zoom, b.Y + i * cell);
            }
            using var centerPen = new Pen(Color.White, Math.Max(1f, scale));
            using var centerDark = new Pen(Color.Black, Math.Max(1f, scale));
            var c = new RectangleF(b.X + half * cell, b.Y + half * cell, cell, cell);
            g.DrawRectangle(centerDark, c.X - 1, c.Y - 1, c.Width + 2, c.Height + 2);
            g.DrawRectangle(centerPen, c.X, c.Y, c.Width, c.Height);
            g.ResetClip();
        }

        // подпись: координаты и цвет
        var inside = new Rectangle(Point.Empty, source.Size).Contains(cursor);
        var pixel = inside ? source.GetPixel(cursor.X, cursor.Y) : Color.Black;
        var hex = Theme.ToHex(pixel);
        var infoTop = b.Y + zoom;
        var swatch = new RectangleF(b.X + 10 * scale, infoTop + 11 * scale, 16 * scale, 16 * scale);
        using (var sw = new SolidBrush(pixel))
        using (var swPath = Theme.Round(swatch, 3 * scale))
        using (var swBorder = new Pen(Theme.Border))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillPath(sw, swPath);
            g.DrawPath(swBorder, swPath);
        }
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var font = Theme.Cached(12 * scale);
        using var text = new SolidBrush(Theme.Text);
        using var muted = new SolidBrush(Theme.Muted);
        g.DrawString(hex, font, text, swatch.Right + 6 * scale, infoTop + 4 * scale);
        g.DrawString($"{cursor.X + screenOrigin.X}, {cursor.Y + screenOrigin.Y}", font, muted, swatch.Right + 6 * scale, infoTop + 19 * scale);

        using (var border = Theme.Round(b, radius))
        using (var pen = new Pen(Theme.Border))
            g.DrawPath(pen, border);
        g.Restore(state);
    }
}
