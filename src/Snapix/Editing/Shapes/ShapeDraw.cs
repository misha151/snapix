namespace Snapix.Editing.Shapes;

/// <summary>Общие приёмы рисования пометок.</summary>
internal static class ShapeDraw
{
    /// <summary>Мягкая тень: пометка читается и на светлом, и на тёмном фоне.</summary>
    public static readonly Color Shadow = Color.FromArgb(70, 0, 0, 0);

    public static void WithShadow(Graphics g, float offset, Action<Color> draw, Color color)
    {
        var state = g.Save();
        g.TranslateTransform(offset, offset);
        draw(Shadow);
        g.Restore(state);
        draw(color);
    }

    public static Rectangle Normalize(Point a, Point b) =>
        Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    public static double Distance(Point a, Point b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
