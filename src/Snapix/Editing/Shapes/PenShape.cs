using System.Drawing.Drawing2D;

namespace Snapix.Editing.Shapes;

/// <summary>Карандаш: сплошная линия от руки.</summary>
internal sealed class PenShape : IShape
{
    private readonly ShapeStyle _style;
    private readonly List<Point> _points;

    public PenShape(ShapeStyle style, Point start)
    {
        _style = style;
        _points = [start];
    }

    public bool IsEmpty => false;

    public Rectangle Bounds
    {
        get
        {
            int l = int.MaxValue, t = int.MaxValue, r = int.MinValue, b = int.MinValue;
            foreach (var p in _points)
            {
                l = Math.Min(l, p.X); t = Math.Min(t, p.Y); r = Math.Max(r, p.X); b = Math.Max(b, p.Y);
            }
            var pad = (int)(_style.Width * 2 + 12);
            return Rectangle.FromLTRB(l - pad, t - pad, r + pad, b + pad);
        }
    }

    public void Update(Point point)
    {
        if (ShapeDraw.Distance(_points[^1], point) >= 1.5)
            _points.Add(point);
    }

    public void Draw(Graphics g, Bitmap source)
    {
        using var pen = new Pen(_style.Color, _style.Width)
        {
            LineJoin = LineJoin.Round,
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        if (_points.Count == 1)
        {
            // просто клик — точка
            var d = _style.Width;
            using var dot = new SolidBrush(_style.Color);
            g.FillEllipse(dot, _points[0].X - d / 2, _points[0].Y - d / 2, d, d);
            return;
        }
        g.DrawLines(pen, _points.ToArray());
    }
}
