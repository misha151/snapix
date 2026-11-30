using System.Drawing.Drawing2D;

namespace Snapix.Editing.Shapes;

internal sealed class RectShape(ShapeStyle style, Point start) : IShape
{
    private readonly Point _start = start;
    private Point _end = start;

    public bool IsEmpty
    {
        get
        {
            var r = ShapeDraw.Normalize(_start, _end);
            return r.Width < 4 || r.Height < 4;
        }
    }

    public void Update(Point point) => _end = point;

    public Rectangle Bounds
    {
        get
        {
            var pad = (int)(style.Width * 5 + 16);
            return Rectangle.Inflate(ShapeDraw.Normalize(_start, _end), pad, pad);
        }
    }

    public void Draw(Graphics g, Bitmap source)
    {
        var r = ShapeDraw.Normalize(_start, _end);
        if (r.Width < 1 || r.Height < 1) return;
        ShapeDraw.WithShadow(g, Math.Max(1f, style.Width * 0.35f), color =>
        {
            using var pen = new Pen(color, style.Width) { LineJoin = LineJoin.Round };
            g.DrawRectangle(pen, r);
        }, style.Color);
    }
}
