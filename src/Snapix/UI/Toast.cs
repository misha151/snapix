using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Snapix.Platform;

namespace Snapix.UI;

/// <summary>Всплывашка в правом нижнем углу. Не забирает фокус у игры или программы.</summary>
internal sealed class Toast : Form
{
    private static Toast? _current;

    private readonly System.Windows.Forms.Timer _timer = new();
    private string _title = "";
    private string _text = "";
    private bool _error;
    private Action? _onClick;
    private bool _fading;

    public static void Show(string title, string text, Action? onClick = null, int durationMs = 3500, bool error = false)
    {
        _current ??= new Toast();
        _current.Present(title, text, onClick, durationMs, error);
    }

    private Toast()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Panel;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        _timer.Tick += (_, _) => Tick();
        Click += (_, _) =>
        {
            var action = _onClick;
            HideNow();
            action?.Invoke();
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST;
            cp.ClassStyle |= Native.CS_DROPSHADOW;
            return cp;
        }
    }

    private float UiScale => DeviceDpi / 96f;

    private void Present(string title, string text, Action? onClick, int durationMs, bool error)
    {
        _title = title;
        _text = text;
        _onClick = onClick;
        _error = error;
        _fading = false;
        Opacity = 1;

        var area = Screen.PrimaryScreen?.WorkingArea ?? SystemInformation.WorkingArea;
        var s = UiScale;
        var width = (int)(340 * s);
        using var titleFont = Theme.UiFont(14 * s, FontStyle.Bold);
        using var textFont = Theme.UiFont(13 * s);
        var textHeight = string.IsNullOrEmpty(text) ? 0 :
            TextRenderer.MeasureText(text, textFont, new Size(width - (int)(32 * s), 1000), TextFormatFlags.WordBreak).Height;
        var height = (int)(14 * s) + titleFont.Height + (textHeight > 0 ? (int)(4 * s) + Math.Min(textHeight, (int)(80 * s)) : 0) + (int)(14 * s);
        Bounds = new Rectangle(area.Right - width - (int)(16 * s), area.Bottom - height - (int)(16 * s), width, height);

        if (!Visible)
            Show();
        else
            Invalidate();
        Theme.ApplyChrome(this);

        _timer.Stop();
        _timer.Interval = durationMs;
        _timer.Start();
    }

    private void Tick()
    {
        if (!_fading)
        {
            _fading = true;
            _timer.Interval = 30;
            return;
        }
        Opacity -= 0.12;
        if (Opacity <= 0.05)
            HideNow();
    }

    private void HideNow()
    {
        _timer.Stop();
        Hide();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var s = UiScale;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Theme.Panel);

        using (var bar = new SolidBrush(_error ? Theme.Danger : Theme.Accent))
        using (var path = Theme.Round(new RectangleF(8 * s, 12 * s, 4 * s, Height - 24 * s), 2 * s))
            g.FillPath(bar, path);
        using (var border = new Pen(Theme.Border))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        using var titleFont = Theme.UiFont(14 * s, FontStyle.Bold);
        using var textFont = Theme.UiFont(13 * s);
        var left = (int)(22 * s);
        var top = (int)(12 * s);
        TextRenderer.DrawText(g, _title, titleFont, new Point(left, top), Theme.Text, TextFormatFlags.NoPrefix);
        if (!string.IsNullOrEmpty(_text))
        {
            var rect = new Rectangle(left, top + titleFont.Height + (int)(4 * s), Width - left - (int)(14 * s), Height);
            TextRenderer.DrawText(g, _text, textFont, rect, Theme.Muted,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
