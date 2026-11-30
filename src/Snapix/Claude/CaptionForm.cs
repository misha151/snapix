using Snapix.UI;

namespace Snapix.Claude;

/// <summary>Короткая подпись к скрину для Claude. Enter — отправить, Esc — вернуться к скрину.</summary>
internal sealed class CaptionForm : Form
{
    private readonly TextBox _caption;
    private readonly Point _anchor;

    public string Caption => _caption.Text.Trim();

    public CaptionForm(Point anchor, bool listening)
    {
        _anchor = anchor;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        BackColor = Theme.Panel;
        ForeColor = Theme.Text;
        ClientSize = new Size(440, 196);
        Font = Theme.UiFontPt(10);

        var title = new Label
        {
            Text = "Отправить в Claude",
            Font = Theme.UiFontPt(11.5f, FontStyle.Bold),
            Location = new Point(16, 14),
            AutoSize = true,
        };
        var status = new Label
        {
            Text = listening ? "● на связи" : "● не слушает",
            ForeColor = listening ? Color.FromArgb(0x52, 0xC4, 0x1A) : Theme.Muted,
            Location = new Point(224, 18),
            Size = new Size(200, 20),
            TextAlign = ContentAlignment.TopRight,
        };
        _caption = new TextBox
        {
            Multiline = true,
            Location = new Point(16, 46),
            Size = new Size(408, 72),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Theme.Bg,
            ForeColor = Theme.Text,
            PlaceholderText = "Что не так или что сделать (необязательно)",
            ScrollBars = ScrollBars.Vertical,
        };
        _caption.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                DialogResult = DialogResult.OK;
            }
        };
        var hint = new Label
        {
            Text = "Enter — отправить · Shift+Enter — новая строка · Esc — назад",
            ForeColor = Theme.Muted,
            Font = Theme.UiFontPt(9),
            Location = new Point(16, 126),
            AutoSize = true,
        };
        var send = new Button
        {
            Text = "Отправить",
            DialogResult = DialogResult.OK,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Accent,
            ForeColor = Color.White,
            Location = new Point(304, 152),
            Size = new Size(120, 32),
        };
        send.FlatAppearance.BorderSize = 0;
        var back = new Button
        {
            Text = "Назад",
            DialogResult = DialogResult.Cancel,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.PanelHi,
            ForeColor = Theme.Text,
            Location = new Point(196, 152),
            Size = new Size(100, 32),
        };
        back.FlatAppearance.BorderSize = 0;

        Controls.AddRange([title, status, _caption, hint, send, back]);
        AcceptButton = send;
        CancelButton = back;
        ResumeLayout(false);
        PerformLayout();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= Platform.Native.CS_DROPSHADOW;
            return cp;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Theme.ApplyChrome(this);
        var area = Screen.FromPoint(_anchor).WorkingArea;
        var x = Math.Clamp(_anchor.X - Width / 2, area.Left + 8, area.Right - Width - 8);
        var y = Math.Clamp(_anchor.Y, area.Top + 8, area.Bottom - Height - 8);
        Location = new Point(x, y);
        _caption.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }
}
