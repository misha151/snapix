using Snapix.Claude;
using Snapix.UI;

namespace Snapix.Actions;

/// <summary>Отправить скрин с подписью в очередь, которую слушает Claude Code.</summary>
internal sealed class ClaudeAction(ClaudeInbox inbox) : IShotAction
{
    public string Id => "claude";
    public string Title => "Отправить в Claude";
    public string Glyph => "";
    public Keys Shortcut => Keys.Control | Keys.Enter;

    public ActionResult Execute(ShotContext context)
    {
        using var form = new CaptionForm(context.Anchor, inbox.IsListening);
        if (form.ShowDialog(context.Owner) != DialogResult.OK)
            return ActionResult.Stay;

        try
        {
            var id = inbox.Send(context.Image, form.Caption, context.Info);
            if (inbox.IsListening)
                Toast.Show("Отправлено Claude", string.IsNullOrEmpty(form.Caption) ? $"Скрин {id}" : form.Caption);
            else
                Toast.Show("Скрин в очереди", "Claude сейчас не слушает — напишите ему «глянь последний скрин»", durationMs: 6000);
            return ActionResult.Close;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Toast.Show("Не удалось отправить", e.Message, error: true);
            return ActionResult.Stay;
        }
    }
}
