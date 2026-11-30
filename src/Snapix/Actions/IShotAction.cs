using Snapix.Capture;

namespace Snapix.Actions;

internal enum ActionResult { Close, Stay }

/// <summary>Готовый скрин. Image принадлежит вызывающему: сохранить у себя — только копию.</summary>
internal sealed record ShotContext(
    Bitmap Image,
    Rectangle ScreenBounds,
    CaptureInfo Info,
    IWin32Window Owner,
    Point Anchor);

/// <summary>Что сделать со скрином. Новое действие = новый класс + строка в TrayApp.</summary>
internal interface IShotAction
{
    string Id { get; }
    string Title { get; }

    /// <summary>Значок из шрифта Segoe Fluent Icons / MDL2.</summary>
    string Glyph { get; }

    /// <summary>Сочетание внутри оверлея (Keys.None — нет).</summary>
    Keys Shortcut { get; }

    ActionResult Execute(ShotContext context);
}
