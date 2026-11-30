using Snapix.UI;

namespace Snapix.Editing.Shapes;

/// <summary>Кружок с номером шага: 1, 2, 3…</summary>
internal sealed class NumberShape(ShapeStyle style, Point center, int number) : IShape
{
    private Point _center = center;

    public bool IsEmpty => false;

    public void Update(Point point) => _center = point;

    public Rectangle Bounds
    {
        get
        {
            var r = (int)(11f + style.Width * 2f) + 8;
            return new Rectangle(_center.X - r, _center.Y - r, r * 2, r * 2);
        }
    }

    public void Draw(Graphics g, Bitmap source)
    {
        var radius = 11f + style.Width * 2f;
        var circle = new RectangleF(_center.X - radius, _center.Y - radius, radius * 2, radius * 2);

        ShapeDraw.WithShadow(g, Math.Max(1f, radius * 0.1f), color =>
        {
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, circle);
        }, style.Color);

        using (var ring = new Pen(Color.White, Math.Max(1.5f, radius * 0.12f)))
            g.DrawEllipse(ring, circle);

        var textColor = style.Color.GetBrightness() > 0.75f ? Color.FromArgb(30, 30, 30) : Color.White;
        var font = Theme.Cached(radius * 1.05f, FontStyle.Bold);
        using var text = new SolidBrush(textColor);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(number.ToString(), font, text, circle, format);
    }
}
