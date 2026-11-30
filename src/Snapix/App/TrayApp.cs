using System.Diagnostics;
using Snapix.Actions;
using Snapix.Capture;
using Snapix.Claude;
using Snapix.Overlay;
using Snapix.Pin;
using Snapix.Platform;
using Snapix.UI;

namespace Snapix.App;

/// <summary>Сердце приложения: значок в трее, горячие клавиши, запуск снимка, связь с Claude.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly Settings _settings;
    private readonly HotkeyService _hotkeys = new();
    private readonly ClaudeInbox _inbox = new();
    private readonly NotifyIcon _tray;
    private readonly Control _ui = new();
    private readonly IReadOnlyList<IShotAction> _actions;
    private readonly List<PinForm> _pins = [];
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 4000 };
    private readonly Icon _iconIdle = AppIcon.Create(32);
    private readonly Icon _iconListening = AppIcon.Create(32, listening: true);
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _captureItem;
    private readonly ToolStripMenuItem _claudeItem;
    private OverlayForm? _overlay;
    private bool _listening;
    private bool _hotkeysBusy;
    private bool _settingsOpen;

    public TrayApp()
    {
        _ui.CreateControl();
        _settings = SettingsStore.Load();
        _actions =
        [
            new CopyAction(),
            new SaveAction(_settings, SaveSettings),
            new PinAction(Pin),
            new ClaudeAction(_inbox),
        ];

        var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false };
        _captureItem = new ToolStripMenuItem("Снимок области", null, (_, _) => CaptureLater(false));
        _claudeItem = new ToolStripMenuItem("Снимок для Claude", null, (_, _) => CaptureLater(true));
        _statusItem = new ToolStripMenuItem("Claude не слушает") { Enabled = false };
        menu.Items.AddRange(
        [
            _captureItem,
            _claudeItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Открыть папку снимков", null, (_, _) => OpenFolder(_settings.SaveFolder)),
            new ToolStripMenuItem("Открыть очередь Claude", null, (_, _) => OpenFolder(_inbox.Folder)),
            _statusItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Настройки", null, (_, _) => OpenSettings()),
            new ToolStripMenuItem("Удалить Snapix…", null, (_, _) => Uninstall()),
            new ToolStripMenuItem("Выход", null, (_, _) => ExitThread()),
        ]);

        _tray = new NotifyIcon
        {
            Icon = _iconIdle,
            Text = "Snapix",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) CaptureLater(false);
        };

        _inbox.Replied += reply => _ui.BeginInvoke(() => ShowReply(reply));
        _statusTimer.Tick += (_, _) =>
        {
            RefreshStatus();
            RetryBusyHotkeys();
        };
        _statusTimer.Start();

        ApplySettings(firstRun: true);
        RefreshStatus();
    }

    private void SaveSettings() => SettingsStore.Save(_settings);

    private void ApplySettings(bool firstRun = false)
    {
        try
        {
            SystemTweaks.SetSnippingOnPrintScreen(!_settings.TakeOverPrintScreen);
            SystemTweaks.SetAutostart(_settings.Autostart);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Toast.Show("Не удалось изменить настройки Windows", e.Message, error: true);
        }

        var busy = RegisterHotkeys();
        if (busy.Count > 0)
            Toast.Show("Клавиша занята", $"{string.Join(", ", busy)} уже использует другая программа (например, Rewind). " +
                "Освободите её там — Snapix подхватит сам — или поменяйте в настройках Snapix.",
                OpenSettings, durationMs: 9000, error: true);
        else if (firstRun)
            Toast.Show("Snapix запущен",
                $"{Hotkey.Parse(_settings.CaptureHotkey)} — снимок, {Hotkey.Parse(_settings.ClaudeHotkey)} — снимок для Claude",
                durationMs: 3000);

        if (!firstRun) SaveSettings();
    }

    /// <summary>Регистрирует клавиши; возвращает занятые другими программами.</summary>
    private List<string> RegisterHotkeys()
    {
        _hotkeys.UnregisterAll();
        var capture = Hotkey.Parse(_settings.CaptureHotkey);
        var claude = Hotkey.Parse(_settings.ClaudeHotkey);
        var busy = new List<string>();
        if (!_hotkeys.Register(capture, () => Capture(false))) busy.Add(capture.ToString());
        if (!_hotkeys.Register(claude, () => Capture(true))) busy.Add(claude.ToString());
        if (_settings.TakeOverWinShiftS && !_hotkeys.HookWinShiftS(() => Capture(false))) busy.Add("Win+Shift+S");

        _captureItem.ShortcutKeyDisplayString = capture.IsEmpty ? "" : capture.ToString();
        _claudeItem.ShortcutKeyDisplayString = claude.IsEmpty ? "" : claude.ToString();
        _hotkeysBusy = busy.Count > 0;
        return busy;
    }

    /// <summary>Клавишу освободили в другой программе — забираем её без перезапуска.</summary>
    private void RetryBusyHotkeys()
    {
        if (!_hotkeysBusy || _settingsOpen) return;
        if (RegisterHotkeys().Count == 0)
            Toast.Show("Клавиши свободны", $"{Hotkey.Parse(_settings.CaptureHotkey)} теперь открывает Snapix", durationMs: 2500);
    }

    /// <summary>Из меню трея: дать меню закрыться, чтобы оно не попало на снимок.</summary>
    private void CaptureLater(bool forClaude)
    {
        var timer = new System.Windows.Forms.Timer { Interval = 180 };
        timer.Tick += (_, _) =>
        {
            timer.Dispose();
            Capture(forClaude);
        };
        timer.Start();
    }

    private void Capture(bool forClaude)
    {
        if (_overlay is not null)
        {
            _overlay.Activate();
            return;
        }
        var info = WindowFinder.Foreground();
        var shot = ScreenGrabber.Grab();
        var targets = WindowFinder.Targets(shot.Bounds);
        _overlay = new OverlayForm(shot, targets, info, _actions, _settings, SaveSettings, forClaude);
        _overlay.FormClosed += (_, _) =>
        {
            var closed = _overlay;
            _overlay = null;
            closed?.Dispose();
            _ui.BeginInvoke(MemoryTrim.Run);
        };
        _overlay.Show();
    }

    private void Pin(Bitmap image, Rectangle bounds)
    {
        var pin = new PinForm(image, bounds);
        pin.FormClosed += (_, _) =>
        {
            _pins.Remove(pin);
            pin.Dispose();
        };
        _pins.Add(pin);
        pin.Show();
    }

    private void OpenSettings()
    {
        if (_settingsOpen) return;
        _settingsOpen = true;
        _hotkeys.UnregisterAll();
        bool ok;
        using (var form = new SettingsForm(_settings, _actions))
            ok = form.ShowDialog() == DialogResult.OK;
        _settingsOpen = false;
        ApplySettings();
        if (ok) Toast.Show("Настройки сохранены", "", durationMs: 1500);
    }

    private void RefreshStatus()
    {
        var listening = _inbox.IsListening;
        if (listening == _listening && _tray.Text.Length > 0) return;
        _listening = listening;
        _tray.Icon = listening ? _iconListening : _iconIdle;
        _tray.Text = listening ? "Snapix · Claude на связи" : "Snapix";
        _statusItem.Text = listening ? "● Claude на связи" : "Claude не слушает";
    }

    private void ShowReply(ShotReply reply)
    {
        var title = reply.Status switch
        {
            "working" => "Claude: взял в работу",
            "question" => "Claude спрашивает",
            _ => "Claude: готово",
        };
        Toast.Show(title, reply.Text, durationMs: 9000);
    }

    private static void OpenFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            Toast.Show("Папка не выбрана", "Укажите её в настройках или сохраните первый снимок");
            return;
        }
        Process.Start("explorer.exe", $"\"{folder}\"");
    }

    private void Uninstall()
    {
        if (_overlay is not null || _settingsOpen) return;
        if (!Uninstaller.Confirm(out var folder)) return;

        _statusTimer.Stop();
        _hotkeys.UnregisterAll();
        _inbox.Dispose(); // перестать следить за очередью до её удаления
        foreach (var pin in _pins.ToArray()) pin.Close();
        Uninstaller.Clean(folder);
        ExitThread();
    }

    protected override void ExitThreadCore()
    {
        _tray.Visible = false;
        // Snapix закрыт — PrtSc снова открывает «Ножницы» (Win+Shift+S отпускается сам вместе с перехватчиком)
        if (_settings.TakeOverPrintScreen)
        {
            try { SystemTweaks.SetSnippingOnPrintScreen(true); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        }
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _statusTimer.Dispose();
            _hotkeys.Dispose();
            _inbox.Dispose();
            _tray.Dispose();
            _overlay?.Dispose();
            foreach (var pin in _pins.ToArray()) pin.Dispose();
            _iconIdle.Dispose();
            _iconListening.Dispose();
            _ui.Dispose();
        }
        base.Dispose(disposing);
    }
}
