namespace Snapix.Editing;

/// <summary>Одна пометка на скрине. Координаты — в пикселях кадра.</summary>
internal interface IShape
{
    /// <summary>Пометка слишком мала, чтобы её оставлять (случайный клик).</summary>
    bool IsEmpty { get; }

    /// <summary>Курсор сдвинулся, пока пометку рисуют.</summary>
    void Update(Point point);

    /// <summary>Где пометка рисуется (с запасом на толщину и тень) — чтобы перерисовывать только это место.</summary>
    Rectangle Bounds { get; }

    /// <summary>source — исходный кадр (нужен размытию).</summary>
    void Draw(Graphics g, Bitmap source);
}

/// <summary>Цвет и толщина, выбранные на панели.</summary>
internal sealed record ShapeStyle(Color Color, float Width, float FontPx)
{
    private static readonly float[] Widths = [2.5f, 4f, 7f];
    private static readonly float[] FontSizes = [16f, 22f, 32f];

    public const int Levels = 3;

    public static ShapeStyle Create(Color color, int level, float scale) =>
        new(color, Widths[Math.Clamp(level, 0, Levels - 1)] * scale, FontSizes[Math.Clamp(level, 0, Levels - 1)] * scale);
}
