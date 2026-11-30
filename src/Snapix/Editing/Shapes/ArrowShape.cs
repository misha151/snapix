using System.Drawing.Drawing2D;

namespace Snapix.Editing.Shapes;

internal sealed class ArrowShape(ShapeStyle style, Point start) : IShape
{
    private readonly Point _start = start;
    private Point _end = start;

    public bool IsEmpty => ShapeDraw.Distance(_start, _end) < 6;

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
        float dx = _end.X - _start.X, dy = _end.Y - _start.Y;
        var length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 1) return;

        var w = style.Width;
        var head = Math.Min(length * 0.6f, w * 3.2f + 12f);
        float ux = dx / length, uy = dy / length;
        var basePoint = new PointF(_end.X - ux * head, _end.Y - uy * head);
        var half = head * 0.5f;
        PointF[] tip =
        [
            _end,
            new(basePoint.X - uy * half, basePoint.Y + ux * half),
            new(basePoint.X + uy * half, basePoint.Y - ux * half),
        ];
        var shaftEnd = new PointF(_end.X - ux * head * 0.7f, _end.Y - uy * head * 0.7f);

        ShapeDraw.WithShadow(g, Math.Max(1f, w * 0.35f), color =>
        {
            using var pen = new Pen(color, w) { StartCap = LineCap.Round, EndCap = LineCap.Flat };
            g.DrawLine(pen, _start, shaftEnd);
            using var brush = new SolidBrush(color);
            g.FillPolygon(brush, tip);
        }, style.Color);
    }
}
