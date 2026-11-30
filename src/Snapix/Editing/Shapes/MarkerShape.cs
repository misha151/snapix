using System.Drawing.Drawing2D;

namespace Snapix.Editing.Shapes;

/// <summary>Полупрозрачный маркер от руки. Линия рисуется одним штрихом — без «двойной» заливки на пересечениях.</summary>
internal sealed class MarkerShape : IShape
{
    private readonly ShapeStyle _style;
    private readonly List<Point> _points;

    public MarkerShape(ShapeStyle style, Point start)
    {
        _style = style;
        _points = [start];
    }

    public bool IsEmpty => _points.Count < 2;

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
        if (ShapeDraw.Distance(_points[^1], point) >= 2)
            _points.Add(point);
    }

    public void Draw(Graphics g, Bitmap source)
    {
        if (_points.Count < 2) return;
        var color = Color.FromArgb(110, _style.Color);
        using var pen = new Pen(color, _style.Width * 3 + 8)
        {
            LineJoin = LineJoin.Round,
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        g.DrawLines(pen, _points.ToArray());
    }
}
