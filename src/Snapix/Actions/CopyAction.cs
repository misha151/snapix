using Snapix.UI;

namespace Snapix.Actions;

internal sealed class CopyAction : IShotAction
{
    public string Id => "copy";
    public string Title => "Копировать";
    public string Glyph => "";
    public Keys Shortcut => Keys.Control | Keys.C;

    public ActionResult Execute(ShotContext context)
    {
        if (ImageClipboard.Copy(context.Image))
        {
            Toast.Show("Скопировано", $"{context.Image.Width} × {context.Image.Height}", durationMs: 1400);
            return ActionResult.Close;
        }
        Toast.Show("Не удалось скопировать", "Буфер обмена занят другой программой", error: true);
        return ActionResult.Stay;
    }
}
