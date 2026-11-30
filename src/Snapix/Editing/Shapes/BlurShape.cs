using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Snapix.Editing.Shapes;

/// <summary>Пикселизация области: скрыть пароль, ник, личные данные.</summary>
internal sealed class BlurShape(ShapeStyle style, Point start) : IShape
{
    private readonly Point _start = start;
    private Point _end = start;
    private Bitmap? _cache;
    private Rectangle _cacheRect;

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
        var r = Rectangle.Intersect(ShapeDraw.Normalize(_start, _end), new Rectangle(Point.Empty, source.Size));
        if (r.Width < 1 || r.Height < 1) return;

        if (_cache is null || _cacheRect != r)
        {
            _cache?.Dispose();
            var cell = Math.Max(8, (int)(style.Width * 3));
            _cache = new Bitmap(Math.Max(1, r.Width / cell), Math.Max(1, r.Height / cell), PixelFormat.Format32bppRgb);
            using var small = Graphics.FromImage(_cache);
            small.InterpolationMode = InterpolationMode.HighQualityBilinear;
            small.DrawImage(source, new Rectangle(Point.Empty, _cache.Size), r, GraphicsUnit.Pixel);
            _cacheRect = r;
        }

        var state = g.Save();
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_cache, r);
        g.Restore(state);
    }
}
