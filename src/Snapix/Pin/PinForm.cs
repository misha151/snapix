using System.Drawing.Drawing2D;
using Snapix.Actions;
using Snapix.Platform;
using Snapix.UI;

namespace Snapix.Pin;

/// <summary>
/// Скрин поверх всех окон. Тянуть — двигать, колесо — масштаб, Ctrl+колесо — прозрачность,
/// двойной клик или Esc — закрыть, правый клик — меню.
/// </summary>
internal sealed class PinForm : Form
{
    private readonly Bitmap _image;
    private float _zoom = 1;
    private Point _dragFrom;
    private bool _dragging;

    public PinForm(Bitmap image, Rectangle screenBounds)
    {
        _image = image;
        Text = "Snapix — закреплено";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Bounds = new Rectangle(screenBounds.Location, image.Size);
        Cursor = Cursors.SizeAll;

        var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer() };
        menu.Items.Add("Копировать", null, (_, _) => ImageClipboard.Copy(_image));
        menu.Items.Add("Масштаб 100%", null, (_, _) => SetZoom(1, new Point(Width / 2, Height / 2)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Закрыть", null, (_, _) => Close());
        foreach (ToolStripItem item in menu.Items)
            item.ForeColor = Theme.Text;
        ContextMenuStrip = menu;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_TOOLWINDOW;
            cp.ClassStyle |= Native.CS_DROPSHADOW;
            return cp;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Theme.ApplyChrome(this, small: true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.InterpolationMode = _zoom < 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_image, ClientRectangle);
        using var border = new Pen(Theme.Accent);
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _dragging = true;
        _dragFrom = e.Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
            Location = new Point(Left + e.X - _dragFrom.X, Top + e.Y - _dragFrom.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragging = false;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left) Close();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var up = e.Delta > 0;
        if (ModifierKeys.HasFlag(Keys.Control))
        {
            Opacity = Math.Clamp(Opacity + (up ? 0.1 : -0.1), 0.2, 1);
            return;
        }
        SetZoom(Math.Clamp(_zoom * (up ? 1.15f : 1 / 1.15f), 0.2f, 5f), e.Location);
    }

    private void SetZoom(float zoom, Point around)
    {
        var fx = around.X / (float)Math.Max(1, Width);
        var fy = around.Y / (float)Math.Max(1, Height);
        _zoom = zoom;
        var size = new Size(Math.Max(24, (int)(_image.Width * zoom)), Math.Max(24, (int)(_image.Height * zoom)));
        var screenPoint = PointToScreen(around);
        Bounds = new Rectangle(
            screenPoint.X - (int)(size.Width * fx),
            screenPoint.Y - (int)(size.Height * fy),
            size.Width, size.Height);
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape:
                Close();
                return true;
            case Keys.Control | Keys.C:
                ImageClipboard.Copy(_image);
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _image.Dispose();
            ContextMenuStrip?.Dispose();
        }
        base.Dispose(disposing);
    }
}
