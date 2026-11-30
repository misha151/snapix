using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Snapix.Actions;
using Snapix.Editing;
using Snapix.UI;

namespace Snapix.Overlay;

internal enum ItemKind { Tool, Color, Width, Undo, Redo, Action, Close }

internal sealed class ToolbarItem(ItemKind kind, string tip)
{
    public ItemKind Kind { get; } = kind;
    public string Tip { get; } = tip;
    public ToolKind Tool { get; init; }
    public Color Color { get; init; }
    public IShotAction? Action { get; init; }
    public Rectangle Bounds { get; set; }
}

/// <summary>Что сейчас выбрано — чтобы панель подсветила нужные кнопки.</summary>
internal readonly record struct ToolbarState(
    ToolKind Tool, Color Color, int WidthLevel, bool CanUndo, bool CanRedo, string DefaultActionId);

/// <summary>Панель у выделения: инструменты, цвета, толщина, отмена, действия.</summary>
internal sealed class Toolbar
{
    private readonly List<ToolbarItem> _items = [];
    private Rectangle _monitor;
    private float _scale = 1;

    public Rectangle Bounds { get; private set; }
    public ToolbarItem? Hover { get; set; }
    public bool Visible => !Bounds.IsEmpty;

    /// <summary>Панель вместе с местом под подсказку — для перерисовки.</summary>
    public Rectangle Chrome
    {
        get
        {
            if (!Visible) return Rectangle.Empty;
            var r = Bounds;
            r.Inflate((int)(40 * _scale), (int)(40 * _scale));
            return r;
        }
    }

    public Toolbar(IReadOnlyList<IShotAction> actions)
    {
        foreach (var tool in ToolRegistry.All)
            _items.Add(new ToolbarItem(ItemKind.Tool, $"{tool.Title} ({tool.Key})") { Tool = tool.Kind });
        foreach (var color in Theme.Palette)
            _items.Add(new ToolbarItem(ItemKind.Color, "Цвет") { Color = color });
        _items.Add(new ToolbarItem(ItemKind.Width, "Толщина (W)"));
        _items.Add(new ToolbarItem(ItemKind.Undo, "Отменить (Ctrl+Z)"));
        _items.Add(new ToolbarItem(ItemKind.Redo, "Повторить (Ctrl+Y)"));
        foreach (var action in actions)
            _items.Add(new ToolbarItem(ItemKind.Action, $"{action.Title} ({ShortcutText(action.Shortcut)})") { Action = action });
        _items.Add(new ToolbarItem(ItemKind.Close, "Закрыть (Esc)"));
    }

    public void Hide() => Bounds = Rectangle.Empty;

    public void Layout(Rectangle selection, Rectangle monitor, float scale)
    {
        _monitor = monitor;
        _scale = scale;
        var button = (int)(32 * scale);
        var swatch = (int)(22 * scale);
        var gap = (int)(2 * scale);
        var group = (int)(10 * scale);
        var pad = (int)(5 * scale);

        var x = pad;
        ItemKind? last = null;
        foreach (var item in _items)
        {
            if (last is not null && GroupOf(item.Kind) != GroupOf(last.Value))
                x += group - gap;
            var w = item.Kind == ItemKind.Color ? swatch : button;
            item.Bounds = new Rectangle(x, pad, w, button);
            x += w + gap;
            last = item.Kind;
        }
        var size = new Size(x - gap + pad, button + pad * 2);

        var margin = (int)(8 * scale);
        var px = selection.Right - size.Width;
        var py = selection.Bottom + margin;
        if (py + size.Height > monitor.Bottom - margin)
            py = selection.Top - margin - size.Height;
        if (py < monitor.Top + margin)
            py = selection.Bottom - size.Height - margin;
        px = Math.Clamp(px, monitor.Left + margin, Math.Max(monitor.Left + margin, monitor.Right - size.Width - margin));
        py = Math.Clamp(py, monitor.Top + margin, Math.Max(monitor.Top + margin, monitor.Bottom - size.Height - margin));

        Bounds = new Rectangle(new Point(px, py), size);
        foreach (var item in _items)
        {
            var r = item.Bounds;
            r.Offset(px, py);
            item.Bounds = r;
        }
    }

    public ToolbarItem? HitTest(Point p) =>
        Visible && Bounds.Contains(p) ? _items.FirstOrDefault(i => i.Bounds.Contains(p)) : null;

    public void Draw(Graphics g, ToolbarState state)
    {
        if (!Visible) return;
        var s = _scale;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using (var bg = Theme.Round(Bounds, 10 * s))
        using (var fill = new SolidBrush(Color.FromArgb(246, Theme.Panel)))
        using (var border = new Pen(Theme.Border))
        {
            g.FillPath(fill, bg);
            g.DrawPath(border, bg);
        }

        var glyphFont = Theme.CachedGlyph(16 * s);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        foreach (var item in _items)
        {
            var r = item.Bounds;
            var hovered = ReferenceEquals(item, Hover);
            var active = item.Kind == ItemKind.Tool && item.Tool == state.Tool;
            var enabled = item.Kind switch
            {
                ItemKind.Undo => state.CanUndo,
                ItemKind.Redo => state.CanRedo,
                _ => true,
            };

            if (item.Kind != ItemKind.Color && (hovered && enabled || active))
            {
                using var hl = Theme.Round(RectangleF.Inflate(r, -1, -1), 7 * s);
                using var hlFill = new SolidBrush(active ? Theme.Accent : Theme.PanelHi);
                g.FillPath(hlFill, hl);
            }

            var fg = !enabled ? Color.FromArgb(90, Theme.Muted) : active ? Color.White : Theme.Text;
            var iconRect = new RectangleF(r.X + (r.Width - 20 * s) / 2, r.Y + (r.Height - 20 * s) / 2, 20 * s, 20 * s);

            switch (item.Kind)
            {
                case ItemKind.Tool:
                    ToolIcons.Draw(g, item.Tool, iconRect, fg);
                    break;
                case ItemKind.Color:
                    var d = (hovered ? 16 : 14) * s;
                    var circle = new RectangleF(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
                    using (var cb = new SolidBrush(item.Color))
                        g.FillEllipse(cb, circle);
                    if (item.Color.ToArgb() == state.Color.ToArgb())
                    {
                        using var ring = new Pen(Color.White, 2 * s);
                        g.DrawEllipse(ring, RectangleF.Inflate(circle, 3 * s, 3 * s));
                    }
                    break;
                case ItemKind.Width:
                    var dot = (4 + state.WidthLevel * 3.5f) * s;
                    using (var wb = new SolidBrush(fg))
                        g.FillEllipse(wb, r.X + (r.Width - dot) / 2, r.Y + (r.Height - dot) / 2, dot, dot);
                    break;
                case ItemKind.Undo:
                    DrawGlyph(g, "", glyphFont, fg, r, center);
                    break;
                case ItemKind.Redo:
                    DrawGlyph(g, "", glyphFont, fg, r, center);
                    break;
                case ItemKind.Action when item.Action is { } action:
                    var isClaude = action.Id == "claude";
                    DrawGlyph(g, action.Glyph, glyphFont, isClaude && !hovered ? Theme.AccentHi : fg, r, center);
                    if (action.Id == state.DefaultActionId)
                    {
                        using var mark = new SolidBrush(Theme.Accent);
                        g.FillEllipse(mark, r.X + r.Width / 2f - 2 * s, r.Bottom - 6 * s, 4 * s, 4 * s);
                    }
                    break;
                case ItemKind.Close:
                    DrawGlyph(g, "", glyphFont, hovered ? Theme.Danger : fg, r, center);
                    break;
            }
        }

        if (Hover is { } tipItem)
            DrawTip(g, tipItem);
    }

    private void DrawTip(Graphics g, ToolbarItem item)
    {
        var s = _scale;
        var font = Theme.Cached(12 * s);
        var size = g.MeasureString(item.Tip, font);
        var w = size.Width + 16 * s;
        var h = size.Height + 8 * s;
        var x = Math.Clamp(item.Bounds.X + item.Bounds.Width / 2f - w / 2, _monitor.Left + 4, _monitor.Right - w - 4);
        var y = Bounds.Top - h - 6 * s;
        if (y < _monitor.Top + 4) y = Bounds.Bottom + 6 * s;
        var r = new RectangleF(x, y, w, h);
        using var path = Theme.Round(r, 5 * s);
        using var fill = new SolidBrush(Theme.Bg);
        using var border = new Pen(Theme.Border);
        using var text = new SolidBrush(Theme.Text);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
        g.DrawString(item.Tip, font, text, x + 8 * s, y + 4 * s);
    }

    private static void DrawGlyph(Graphics g, string glyph, Font font, Color color, Rectangle r, StringFormat format)
    {
        using var brush = new SolidBrush(color);
        g.DrawString(glyph, font, brush, r, format);
    }

    private static int GroupOf(ItemKind kind) => kind switch
    {
        ItemKind.Tool => 0,
        ItemKind.Color or ItemKind.Width => 1,
        ItemKind.Undo or ItemKind.Redo => 2,
        ItemKind.Action => 3,
        _ => 4,
    };

    private static string ShortcutText(Keys keys)
    {
        if (keys == Keys.None) return "";
        var parts = new List<string>();
        if (keys.HasFlag(Keys.Control)) parts.Add("Ctrl");
        if (keys.HasFlag(Keys.Shift)) parts.Add("Shift");
        if (keys.HasFlag(Keys.Alt)) parts.Add("Alt");
        var key = keys & Keys.KeyCode;
        parts.Add(key == Keys.Enter ? "Enter" : key.ToString());
        return string.Join("+", parts);
    }
}
