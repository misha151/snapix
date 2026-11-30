namespace Snapix.Actions;

/// <summary>Закрепить скрин поверх окон. pin получает копию картинки и её место на экране.</summary>
internal sealed class PinAction(Action<Bitmap, Rectangle> pin) : IShotAction
{
    public string Id => "pin";
    public string Title => "Закрепить поверх окон";
    public string Glyph => "";
    public Keys Shortcut => Keys.Control | Keys.P;

    public ActionResult Execute(ShotContext context)
    {
        pin((Bitmap)context.Image.Clone(), context.ScreenBounds);
        return ActionResult.Close;
    }
}
