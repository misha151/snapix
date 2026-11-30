using Snapix.Editing.Shapes;

namespace Snapix.Editing;

internal enum ToolKind { None, Pen, Arrow, Rect, Marker, Text, Blur, Number }

/// <summary>
/// Инструмент панели. Create == null — инструмент создаётся оверлеем особым образом (текст).
/// Новый инструмент = новая запись здесь + класс пометки.
/// </summary>
internal sealed record ToolDescriptor(
    ToolKind Kind,
    string Title,
    Keys Key,
    Func<ShapeStyle, Point, ShapeHistory, IShape>? Create);

internal static class ToolRegistry
{
    public static readonly IReadOnlyList<ToolDescriptor> All =
    [
        new(ToolKind.Pen, "Карандаш", Keys.P, (s, p, _) => new PenShape(s, p)),
        new(ToolKind.Arrow, "Стрелка", Keys.A, (s, p, _) => new ArrowShape(s, p)),
        new(ToolKind.Rect, "Рамка", Keys.R, (s, p, _) => new RectShape(s, p)),
        new(ToolKind.Marker, "Маркер", Keys.M, (s, p, _) => new MarkerShape(s, p)),
        new(ToolKind.Text, "Текст", Keys.T, null),
        new(ToolKind.Blur, "Размытие", Keys.B, (s, p, _) => new BlurShape(s, p)),
        new(ToolKind.Number, "Номер", Keys.N, (s, p, h) => new NumberShape(s, p, h.CountOf<NumberShape>() + 1)),
    ];

    public static ToolDescriptor? Get(ToolKind kind) => All.FirstOrDefault(t => t.Kind == kind);
}
