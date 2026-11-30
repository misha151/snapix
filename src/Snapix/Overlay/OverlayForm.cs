using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Snapix.Actions;
using Snapix.App;
using Snapix.Capture;
using Snapix.Editing;
using Snapix.Editing.Shapes;
using Snapix.Platform;
using Snapix.UI;

namespace Snapix.Overlay;

/// <summary>
/// Замёрзший экран: выбор области (прилипает к окнам), пометки и панель действий.
/// Все координаты внутри — в пикселях кадра (= клиентские координаты формы).
/// </summary>
internal sealed class OverlayForm : Form
{
    private enum Mode { Idle, Creating, Editing, Moving, Resizing, Drawing }

    private readonly Snapshot _shot;
    private readonly Surface _dimmed;
    private readonly BufferedGraphicsContext _buffers;
    private readonly List<SnapTarget> _targets;
    private readonly CaptureInfo _info;
    private readonly IReadOnlyList<IShotAction> _actions;
    private readonly Settings _settings;
    private readonly Action _saveSettings;
    private readonly bool _forClaude;
    private readonly ShapeHistory _history = new();
    private readonly Toolbar _toolbar;
    private readonly Magnifier _magnifier = new();

    private Mode _mode = Mode.Idle;
    private Rectangle _sel;
    private Rectangle _selAtStart;
    private Point _start;
    private Point _mouse;
    private int _handle = -1;
    private SnapTarget? _hover;
    private IShape? _drawing;
    private ToolKind _tool = ToolKind.None;
    /// <summary>Чем рисовать, если выбрали цвет или толщину без инструмента.</summary>
    private ToolKind _lastTool = ToolKind.Pen;
    private Color _color;
    private int _widthLevel;
    private const int WM_PAINT = 0x000F;
    private Rectangle _lastMagnifier;
    private TextBox? _textBox;
    private ShapeStyle? _textStyle;
    private Point _textAt;
    private float _magScale = 1;
    private bool _busy;

    public OverlayForm(Snapshot shot, List<SnapTarget> targets, CaptureInfo info,
        IReadOnlyList<IShotAction> actions, Settings settings, Action saveSettings, bool forClaude)
    {
        _shot = shot;
        _targets = targets;
        _info = info;
        _actions = actions;
        _settings = settings;
        _saveSettings = saveSettings;
        _forClaude = forClaude;
        _color = Theme.Parse(settings.LastColor, Theme.Palette[0]);
        _widthLevel = Math.Clamp(settings.LastWidth, 0, ShapeStyle.Levels - 1);
        _toolbar = new Toolbar(actions);
        _dimmed = ScreenGrabber.Dim(shot.Surface);
        // Свой буфер на весь кадр: стандартный WinForms держит 225×96 и на больших областях
        // создаёт новый буфер в каждом кадре — отсюда были рывки.
        _buffers = new BufferedGraphicsContext { MaximumBuffer = new Size(shot.Bounds.Width + 1, shot.Bounds.Height + 1) };

        Text = "Snapix";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
        SetStyle(ControlStyles.OptimizedDoubleBuffer, false);
        Bounds = shot.Bounds;
        Cursor = Cursors.Cross;

        var cursor = System.Windows.Forms.Cursor.Position;
        _mouse = new Point(cursor.X - shot.Bounds.X, cursor.Y - shot.Bounds.Y);
        UpdateHover();
        UpdateMagnifier();
    }

    private string DefaultActionId => _forClaude ? "claude" : _settings.DefaultAction;
    private bool MagnifierShown => _settings.ShowMagnifier && _mode is Mode.Idle or Mode.Creating or Mode.Resizing;

    // ───────────── жизненный цикл ─────────────

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = _shot.Bounds;
        var focused = Native.ForceForeground(Handle);
        if (!focused) App.Log.Write("overlay: could not take focus from the foreground app");
        Activate();
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        // Оверлей лежит сразу на всех мониторах: не даём WinForms менять его размер при смене DPI
        if (m.Msg == Native.WM_DPICHANGED)
        {
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == WM_PAINT)
            _paintRects = UpdateRects();
        base.WndProc(ref m);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _settings.LastColor = Theme.ToHex(_color);
        _settings.LastWidth = _widthLevel;
        _saveSettings();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _buffers.Dispose();
            _dimmed.Dispose();
            _shot.Dispose();
        }
        base.Dispose(disposing);
    }

    // ───────────── геометрия ─────────────

    private Point ToScreen(Point p) => new(p.X + _shot.Bounds.X, p.Y + _shot.Bounds.Y);

    private Rectangle ToScreen(Rectangle r) => new(ToScreen(r.Location), r.Size);

    private float ScaleAt(Point client) => Native.ScaleAt(ToScreen(client));

    private Rectangle MonitorAt(Point client)
    {
        var bounds = Screen.FromPoint(ToScreen(client)).Bounds;
        bounds.Offset(-_shot.Bounds.X, -_shot.Bounds.Y);
        return bounds;
    }

    private static Point Center(Rectangle r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    private Rectangle ClampToFrame(Rectangle r) => Rectangle.Intersect(r, new Rectangle(Point.Empty, _shot.Image.Size));

    private ShapeStyle Style() => ShapeStyle.Create(_color, _widthLevel, ScaleAt(Center(_sel)));

    private static Point[] HandlePoints(Rectangle r)
    {
        int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        return
        [
            new(r.Left, r.Top), new(cx, r.Top), new(r.Right, r.Top), new(r.Right, cy),
            new(r.Right, r.Bottom), new(cx, r.Bottom), new(r.Left, r.Bottom), new(r.Left, cy),
        ];
    }

    private int HandleAt(Point p)
    {
        if (_tool != ToolKind.None || _sel.IsEmpty) return -1;
        var reach = 8 * ScaleAt(p);
        var points = HandlePoints(_sel);
        for (var i = 0; i < points.Length; i++)
            if (Math.Abs(points[i].X - p.X) <= reach && Math.Abs(points[i].Y - p.Y) <= reach)
                return i;
        return -1;
    }

    private Rectangle Resized(Rectangle r, int handle, int dx, int dy)
    {
        int l = r.Left, t = r.Top, ri = r.Right, b = r.Bottom;
        if (handle is 0 or 6 or 7) l += dx;
        if (handle is 2 or 3 or 4) ri += dx;
        if (handle is 0 or 1 or 2) t += dy;
        if (handle is 4 or 5 or 6) b += dy;
        return ClampToFrame(ShapeDraw.Normalize(new Point(l, t), new Point(ri, b)));
    }

    // ───────────── перерисовка ─────────────

    private Rectangle HintRect()
    {
        if (_mode != Mode.Idle) return Rectangle.Empty;
        var monitor = MonitorAt(_mouse);
        var s = ScaleAt(_mouse);
        var w = (int)(460 * s);
        var h = (int)(34 * s);
        return new Rectangle(monitor.X + (monitor.Width - w) / 2, monitor.Y + (int)(24 * s), w, h);
    }

    private Rectangle _prevSel;
    private Rectangle _prevToolbar;
    private Rectangle _prevHint;
    private Rectangle _prevShape;
    private Rectangle[]? _paintRects;

    /// <summary>Где рисуется подпись «W × H» — над выделением или внутри у угла.</summary>
    private Rectangle LabelZone(Rectangle r)
    {
        var s = ScaleAt(Center(r));
        return new Rectangle(r.X - 4, r.Y - (int)(40 * s), (int)(200 * s), (int)(84 * s));
    }

    /// <summary>
    /// Перерисовать только то, что изменилось. Внутри выделения пиксели скрина при сдвиге и растягивании
    /// остаются теми же, поэтому меняются лишь полосы между старой и новой рамкой, обводка, подпись, панель
    /// и место вокруг рисуемой пометки. full — пометки изменились по всему выделению (отмена, текст, номер).
    /// </summary>
    private void Repaint(bool full = false)
    {
        var s = ScaleAt(_mouse);
        var ring = (int)(12 * s);
        using var dirty = new Region(Rectangle.Empty);

        using (var lit = new Region(_prevSel))
        {
            lit.Xor(_sel);
            dirty.Union(lit);
        }
        foreach (var r in (Rectangle[])[_prevSel, _sel])
        {
            if (r.IsEmpty) continue;
            using var band = new Region(Rectangle.Inflate(r, ring, ring));
            if (r.Width > ring * 2 && r.Height > ring * 2)
                band.Exclude(Rectangle.Inflate(r, -ring, -ring));
            dirty.Union(band);
            dirty.Union(LabelZone(r));
        }
        if (full && !_sel.IsEmpty)
            dirty.Union(Rectangle.Inflate(_sel, ring, ring));

        var shape = _drawing?.Bounds ?? Rectangle.Empty;
        dirty.Union(_prevShape);
        dirty.Union(shape);
        var toolbar = _toolbar.Chrome;
        dirty.Union(_prevToolbar);
        dirty.Union(toolbar);
        var hint = Rectangle.Inflate(HintRect(), 4, 4);
        dirty.Union(_prevHint);
        dirty.Union(hint);
        var magnifier = MagnifierShown ? Rectangle.Inflate(_magnifier.Bounds, 4, 4) : Rectangle.Empty;
        dirty.Union(_lastMagnifier);
        dirty.Union(magnifier);

        _prevSel = _sel;
        _prevShape = shape;
        _prevToolbar = toolbar;
        _prevHint = hint;
        _lastMagnifier = magnifier;
        Invalidate(dirty);
    }

    /// <summary>Сдвинулась только лупа.</summary>
    private void RepaintMagnifier()
    {
        var now = MagnifierShown ? Rectangle.Inflate(_magnifier.Bounds, 4, 4) : Rectangle.Empty;
        var dirty = Rectangle.Union(_lastMagnifier, now);
        _lastMagnifier = now;
        if (!dirty.IsEmpty)
            Invalidate(dirty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var clip = e.ClipRectangle;
        if (clip.IsEmpty) return;
        // Рисуем только прямоугольники реально изменившейся области, а не её общую рамку:
        // при растягивании выделения это узкие полосы вместо всего экрана.
        var rects = _paintRects is { Length: > 0 and <= 48 } ? _paintRects : [clip];
        _paintRects = null;
        foreach (var raw in rects)
        {
            var r = Rectangle.Intersect(raw, clip);
            if (r.IsEmpty) continue;
            using var buffer = _buffers.Allocate(e.Graphics, r);
            buffer.Graphics.SetClip(r);
            // буфер размером с r, его (0,0) = r.Location; GDI+ сдвинут сам, BitBlt сдвигаем вручную
            PaintScene(buffer.Graphics, r, r.Location);
            buffer.Render(e.Graphics);
        }
    }

    /// <summary>Из какого набора прямоугольников состоит область перерисовки (до BeginPaint).</summary>
    private Rectangle[]? UpdateRects()
    {
        var hrgn = Native.CreateRectRgn(0, 0, 0, 0);
        try
        {
            if (Native.GetUpdateRgn(Handle, hrgn, false) <= 1) return null; // ERROR / NULLREGION
            using var region = Region.FromHrgn(hrgn);
            using var identity = new Matrix();
            return region.GetRegionScans(identity).Select(Rectangle.Round).ToArray();
        }
        finally
        {
            Native.DeleteObject(hrgn);
        }
    }

    private void PaintScene(Graphics g, Rectangle clip, Point bufferOrigin)
    {

        // Фон — прямым BitBlt из DIB-секций: на кадре 5760×2160 это миллисекунды, GDI+ тут давал ~20 fps.
        // До выделения весь экран затемнён; светлая область — только то, что выделяют.
        var bright = _mode == Mode.Idle ? Rectangle.Empty : _sel;
        var lit = Rectangle.Intersect(bright, clip);
        var hdc = g.GetHdc();
        try
        {
            _dimmed.BlitTo(hdc, clip, bufferOrigin);
            if (!lit.IsEmpty)
                _shot.Surface.BlitTo(hdc, lit, bufferOrigin);
        }
        finally
        {
            g.ReleaseHdc(hdc);
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // Каждый элемент рисуем, только если он задевает текущий прямоугольник перерисовки
        if (_mode != Mode.Idle && !_sel.IsEmpty)
        {
            var inner = Rectangle.Intersect(_sel, clip);
            if (!inner.IsEmpty)
            {
                var state = g.Save();
                g.SetClip(inner);
                foreach (var shape in _history.Items)
                    if (shape.Bounds.IntersectsWith(inner))
                        shape.Draw(g, _shot.Image);
                if (_drawing is not null && _drawing.Bounds.IntersectsWith(inner))
                    _drawing.Draw(g, _shot.Image);
                g.Restore(state);
            }
            // пока тянут — только светлая область и размер, обводка появляется у готового выделения
            var ring = (int)(12 * ScaleAt(Center(_sel)));
            var outer = Rectangle.Inflate(_sel, ring, ring);
            var hollow = Rectangle.Inflate(_sel, -ring, -ring);
            if ((clip.IntersectsWith(outer) && !hollow.Contains(clip)) || clip.IntersectsWith(LabelZone(_sel)))
                DrawFrame(g, _sel, border: _mode != Mode.Creating, handles: _mode != Mode.Creating && _tool == ToolKind.None);
        }

        if (_mode == Mode.Idle && clip.IntersectsWith(HintRect()))
            DrawHint(g);
        if (_mode is not (Mode.Idle or Mode.Creating) && clip.IntersectsWith(_toolbar.Chrome))
            _toolbar.Draw(g, new ToolbarState(_tool, _color, _widthLevel, _history.CanUndo, _history.CanRedo, DefaultActionId));
        if (MagnifierShown && clip.IntersectsWith(_magnifier.Bounds))
            _magnifier.Draw(g, _shot.Image, _mouse, _shot.Bounds.Location, _magScale);
    }

    private void DrawFrame(Graphics g, Rectangle r, bool border, bool handles)
    {
        var s = ScaleAt(Center(r));
        if (border)
        {
            using var pen = new Pen(Theme.Accent, 1);
            g.SmoothingMode = SmoothingMode.None;
            g.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
            g.SmoothingMode = SmoothingMode.AntiAlias;
        }

        if (handles)
        {
            var size = 7 * s;
            using var fill = new SolidBrush(Color.White);
            using var handlePen = new Pen(Theme.Accent, Math.Max(1f, s));
            foreach (var p in HandlePoints(r))
            {
                var hr = new RectangleF(p.X - size / 2, p.Y - size / 2, size, size);
                g.FillRectangle(fill, hr);
                g.DrawRectangle(handlePen, hr.X, hr.Y, hr.Width, hr.Height);
            }
        }

        var label = $"{r.Width} × {r.Height}";
        var font = Theme.Cached(12 * s);
        var size2 = g.MeasureString(label, font);
        var lw = size2.Width + 12 * s;
        var lh = size2.Height + 4 * s;
        var lx = (float)r.X;
        var ly = r.Y - lh - 6 * s;
        if (ly < MonitorAt(r.Location).Top + 2) ly = r.Y + 6 * s;
        if (ly == r.Y + 6 * s) lx = r.X + 6 * s;
        var lr = new RectangleF(lx, ly, lw, lh);
        using var path = Theme.Round(lr, 4 * s);
        using var bg = new SolidBrush(Color.FromArgb(225, Theme.Bg));
        using var text = new SolidBrush(Theme.Text);
        g.FillPath(bg, path);
        g.DrawString(label, font, text, lx + 6 * s, ly + 2 * s);
    }

    private void DrawHint(Graphics g)
    {
        var r = HintRect();
        var s = ScaleAt(_mouse);
        var hint = _forClaude
            ? "Снимок для Claude: выделите область · клик — окно · Esc — выход"
            : "Выделите область · клик — окно целиком · Esc — выход";
        using var path = Theme.Round(r, r.Height / 2f);
        using var bg = new SolidBrush(Color.FromArgb(235, Theme.Panel));
        using var border = new Pen(Theme.Border);
        var font = Theme.Cached(13 * s);
        using var text = new SolidBrush(Theme.Text);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.FillPath(bg, path);
        g.DrawPath(border, path);
        g.DrawString(hint, font, text, r, format);
    }

    // ───────────── мышь ─────────────

    private void UpdateHover() => _hover = _targets.FirstOrDefault(t => t.Rect.Contains(_mouse));

    private void UpdateMagnifier()
    {
        _magScale = ScaleAt(_mouse);
        _magnifier.Place(_mouse, MonitorAt(_mouse), _magScale);
    }

    private void LayoutToolbar()
    {
        if (_sel.IsEmpty)
        {
            _toolbar.Hide();
            return;
        }
        var center = Center(_sel);
        _toolbar.Layout(_sel, MonitorAt(center), ScaleAt(center));
    }

    private bool OnToolbarArea(Point p) => _toolbar.Visible && _toolbar.Bounds.Contains(p);

    private void UpdateCursor(Point p)
    {
        if (OnToolbarArea(p))
        {
            Cursor = _toolbar.HitTest(p) is null ? Cursors.Default : Cursors.Hand;
            return;
        }
        Cursor = HandleAt(p) switch
        {
            0 or 4 => Cursors.SizeNWSE,
            2 or 6 => Cursors.SizeNESW,
            1 or 5 => Cursors.SizeNS,
            3 or 7 => Cursors.SizeWE,
            _ when _sel.Contains(p) => _tool switch
            {
                ToolKind.None => Cursors.SizeAll,
                ToolKind.Text => Cursors.IBeam,
                _ => Cursors.Cross,
            },
            _ => _history.CanUndo ? Cursors.Default : Cursors.Cross,
        };
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (_busy) return;
        _mouse = e.Location;

        if (_textBox is not null)
        {
            CommitText();
            return;
        }
        if (e.Button == MouseButtons.Right)
        {
            OnRightClick();
            return;
        }
        if (e.Button != MouseButtons.Left) return;

        switch (_mode)
        {
            case Mode.Idle:
                _start = e.Location;
                _sel = Rectangle.Empty;
                _mode = Mode.Creating;
                break;

            case Mode.Editing:
                // любой клик по панели (и между кнопками) — только панели, скрин не двигается
                if (OnToolbarArea(e.Location))
                {
                    if (_toolbar.HitTest(e.Location) is { } item)
                        OnToolbar(item);
                    return;
                }
                if (_tool != ToolKind.None && _sel.Contains(e.Location))
                {
                    StartTool(e.Location);
                    return;
                }
                var handle = HandleAt(e.Location);
                if (handle >= 0)
                {
                    _mode = Mode.Resizing;
                    _handle = handle;
                    _start = e.Location;
                    _selAtStart = _sel;
                    break;
                }
                if (_sel.Contains(e.Location))
                {
                    _mode = Mode.Moving;
                    _start = e.Location;
                    _selAtStart = _sel;
                    break;
                }
                if (!_history.CanUndo)
                {
                    _start = e.Location;
                    _sel = Rectangle.Empty;
                    _toolbar.Hide();
                    _mode = Mode.Creating;
                }
                break;
        }
        UpdateMagnifier();
        Repaint();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_busy) return;
        _mouse = e.Location;
        var dx = e.X - _start.X;
        var dy = e.Y - _start.Y;

        switch (_mode)
        {
            case Mode.Idle:
                UpdateHover();
                UpdateMagnifier();
                if (HintRect() == _lastHint)
                {
                    RepaintMagnifier();
                    return;
                }
                _lastHint = HintRect();
                break;

            case Mode.Creating:
                _sel = ClampToFrame(ShapeDraw.Normalize(_start, e.Location));
                UpdateMagnifier();
                break;

            case Mode.Moving:
                var moved = _selAtStart;
                moved.Offset(dx, dy);
                moved.X = Math.Clamp(moved.X, 0, Math.Max(0, ClientSize.Width - moved.Width));
                moved.Y = Math.Clamp(moved.Y, 0, Math.Max(0, ClientSize.Height - moved.Height));
                _sel = moved;
                LayoutToolbar();
                break;

            case Mode.Resizing:
                var resized = Resized(_selAtStart, _handle, dx, dy);
                if (resized.Width >= 1 && resized.Height >= 1) _sel = resized;
                LayoutToolbar();
                UpdateMagnifier();
                break;

            case Mode.Drawing:
                _drawing?.Update(e.Location);
                break;

            case Mode.Editing:
                var hit = _toolbar.HitTest(e.Location);
                UpdateCursor(e.Location);
                if (!ReferenceEquals(hit, _toolbar.Hover))
                {
                    _toolbar.Hover = hit;
                    Invalidate(_toolbar.Chrome);
                }
                return;
        }
        Repaint();
    }

    private Rectangle _lastHint;

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_busy || e.Button != MouseButtons.Left) return;
        _mouse = e.Location;

        switch (_mode)
        {
            case Mode.Creating:
                if (ShapeDraw.Distance(_start, e.Location) < 4)
                    _sel = ClampToFrame(_hover?.Rect ?? MonitorAt(e.Location));
                if (_sel.Width < 2 || _sel.Height < 2)
                {
                    _sel = Rectangle.Empty;
                    _mode = Mode.Idle;
                    break;
                }
                _mode = Mode.Editing;
                _hover = null;
                LayoutToolbar();
                UpdateCursor(e.Location);
                // подпись для Claude — только по кнопке «Отправить в Claude» или Enter, не сразу
                break;

            case Mode.Moving:
            case Mode.Resizing:
                _mode = Mode.Editing;
                break;

            case Mode.Drawing:
                if (_drawing is { IsEmpty: false })
                    _history.Add(_drawing);
                _drawing = null;
                _mode = Mode.Editing;
                break;
        }
        Repaint();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (_mode == Mode.Editing && _tool == ToolKind.None && _sel.Contains(e.Location) && !OnToolbarArea(e.Location))
            RunAction(DefaultActionId);
    }

    private void OnRightClick()
    {
        if (_mode == Mode.Editing && _tool != ToolKind.None)
            _tool = ToolKind.None;
        else if (_mode == Mode.Editing)
            ResetSelection();
        else
            Close();
        Repaint();
    }

    private void ResetSelection()
    {
        _sel = Rectangle.Empty;
        _toolbar.Hide();
        _toolbar.Hover = null;
        _tool = ToolKind.None;
        while (_history.CanUndo) _history.Undo();
        _mode = Mode.Idle;
        Cursor = Cursors.Cross;
        UpdateHover();
        UpdateMagnifier();
    }

    private void OnToolbar(ToolbarItem item)
    {
        switch (item.Kind)
        {
            case ItemKind.Tool:
                SelectTool(_tool == item.Tool ? ToolKind.None : item.Tool);
                break;
            case ItemKind.Color:
                _color = item.Color;
                EnsureDrawingTool();
                break;
            case ItemKind.Width:
                _widthLevel = (_widthLevel + 1) % ShapeStyle.Levels;
                EnsureDrawingTool();
                break;
            case ItemKind.Undo:
                _history.Undo();
                Repaint(full: true);
                return;
            case ItemKind.Redo:
                _history.Redo();
                Repaint(full: true);
                return;
            case ItemKind.Action when item.Action is not null:
                RunAction(item.Action.Id);
                return;
            case ItemKind.Close:
                Close();
                return;
        }
        Repaint();
    }

    private void SelectTool(ToolKind tool)
    {
        _tool = tool;
        if (tool != ToolKind.None) _lastTool = tool;
        UpdateCursor(_mouse);
    }

    /// <summary>Выбрали цвет или толщину — значит, хотят рисовать: берём последний инструмент (сначала карандаш).</summary>
    private void EnsureDrawingTool()
    {
        if (_tool == ToolKind.None) SelectTool(_lastTool);
    }

    private void StartTool(Point p)
    {
        if (_tool == ToolKind.Text)
        {
            OpenTextBox(p);
            return;
        }
        var shape = ToolRegistry.Get(_tool)?.Create?.Invoke(Style(), p, _history);
        if (shape is null) return;
        if (_tool == ToolKind.Number)
        {
            _history.Add(shape);
            Invalidate(shape.Bounds);
            return;
        }
        _prevShape = Rectangle.Empty;
        _drawing = shape;
        _mode = Mode.Drawing;
    }

    // ───────────── текст ─────────────

    private void OpenTextBox(Point p)
    {
        _textStyle = Style();
        _textAt = p;
        var font = new Font(Theme.UiFontFamily, _textStyle.FontPx, FontStyle.Bold, GraphicsUnit.Pixel);
        _textBox = new TextBox
        {
            Multiline = true,
            AcceptsReturn = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Bg,
            ForeColor = _color,
            Font = font,
            Location = new Point(p.X, p.Y),
        };
        _textBox.TextChanged += (_, _) => FitTextBox();
        Controls.Add(_textBox);
        FitTextBox();
        _textBox.Focus();
    }

    private void FitTextBox()
    {
        if (_textBox is null) return;
        var text = string.IsNullOrEmpty(_textBox.Text) ? "Текст" : _textBox.Text;
        var size = TextRenderer.MeasureText(text + "  ", _textBox.Font);
        _textBox.Size = new Size(Math.Max(size.Width + 8, 60), size.Height + 6);
    }

    private void CommitText()
    {
        if (_textBox is null || _textStyle is null) return;
        var text = _textBox.Text.TrimEnd();
        if (!string.IsNullOrWhiteSpace(text))
            _history.Add(new TextShape(_textStyle, new Point(_textAt.X + 1, _textAt.Y + 1), text));
        CloseTextBox();
    }

    private void CloseTextBox()
    {
        if (_textBox is null) return;
        var box = _textBox;
        _textBox = null;
        Controls.Remove(box);
        box.Font.Dispose();
        box.Dispose();
        Focus();
        Repaint(full: true);
    }

    // ───────────── клавиатура ─────────────

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_busy) return base.ProcessCmdKey(ref msg, keyData);

        if (_textBox is not null)
        {
            if (keyData == Keys.Escape) { CloseTextBox(); return true; }
            if (keyData == Keys.Enter) { CommitText(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        switch (keyData)
        {
            case Keys.Escape:
                if (_tool != ToolKind.None) { _tool = ToolKind.None; Repaint(); }
                else Close();
                return true;
            case Keys.Enter:
                RunAction(DefaultActionId);
                return true;
            case Keys.Control | Keys.Z:
                _history.Undo(); Repaint(full: true);
                return true;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z:
                _history.Redo(); Repaint(full: true);
                return true;
            case Keys.Control | Keys.A:
                _sel = ClampToFrame(MonitorAt(_mouse));
                _mode = Mode.Editing;
                _hover = null;
                LayoutToolbar();
                Repaint();
                return true;
        }

        foreach (var action in _actions)
        {
            if (action.Shortcut != Keys.None && action.Shortcut == keyData)
            {
                RunAction(action.Id);
                return true;
            }
        }

        if (_mode != Mode.Editing) return base.ProcessCmdKey(ref msg, keyData);

        if (keyData == Keys.W)
        {
            _widthLevel = (_widthLevel + 1) % ShapeStyle.Levels;
            EnsureDrawingTool();
            Repaint();
            return true;
        }
        if (keyData is >= Keys.D1 and <= Keys.D6)
        {
            _color = Theme.Palette[keyData - Keys.D1];
            EnsureDrawingTool();
            Repaint();
            return true;
        }
        foreach (var tool in ToolRegistry.All)
        {
            if (tool.Key == keyData)
            {
                SelectTool(_tool == tool.Kind ? ToolKind.None : tool.Kind);
                Repaint();
                return true;
            }
        }

        var step = keyData.HasFlag(Keys.Shift) ? 10 : 1;
        var (mx, my) = (keyData & Keys.KeyCode) switch
        {
            Keys.Left => (-step, 0),
            Keys.Right => (step, 0),
            Keys.Up => (0, -step),
            Keys.Down => (0, step),
            _ => (0, 0),
        };
        if (mx != 0 || my != 0)
        {
            var moved = _sel;
            moved.Offset(mx, my);
            moved.X = Math.Clamp(moved.X, 0, Math.Max(0, ClientSize.Width - moved.Width));
            moved.Y = Math.Clamp(moved.Y, 0, Math.Max(0, ClientSize.Height - moved.Height));
            _sel = moved;
            LayoutToolbar();
            Repaint();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ───────────── действия ─────────────

    private void RunAction(string id)
    {
        var action = _actions.FirstOrDefault(a => a.Id == id);
        if (action is null || _sel.IsEmpty || _busy) return;
        CommitText();

        _busy = true;
        ActionResult result;
        try
        {
            using var image = Render();
            var context = new ShotContext(image, ToScreen(_sel), _info, this, ToScreen(AnchorPoint()));
            result = action.Execute(context);
        }
        finally
        {
            _busy = false;
        }

        if (result == ActionResult.Close)
        {
            Close();
            return;
        }
        Activate();
        Repaint();
    }

    /// <summary>Куда ставить окно подписи: под панелью или под выделением.</summary>
    private Point AnchorPoint()
    {
        var r = _toolbar.Visible ? _toolbar.Bounds : _sel;
        return new Point(r.X + r.Width / 2, r.Bottom + (int)(10 * ScaleAt(Center(r))));
    }

    /// <summary>Выделенная область вместе с пометками.</summary>
    private Bitmap Render()
    {
        var image = new Bitmap(_sel.Width, _sel.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(image);
        g.DrawImage(_shot.Image, new Rectangle(Point.Empty, _sel.Size), _sel, GraphicsUnit.Pixel);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.TranslateTransform(-_sel.X, -_sel.Y);
        foreach (var shape in _history.Items)
            shape.Draw(g, _shot.Image);
        return image;
    }
}
