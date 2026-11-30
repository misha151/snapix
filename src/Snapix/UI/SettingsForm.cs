using Snapix.Actions;
using Snapix.App;

namespace Snapix.UI;

/// <summary>Окно настроек. Меняет переданный Settings только по кнопке «Сохранить».</summary>
internal sealed class SettingsForm : Form
{
    private readonly Settings _settings;
    private readonly IReadOnlyList<IShotAction> _actions;
    private readonly TextBox _folder;
    private readonly TextBox _pattern;
    private readonly HotkeyBox _captureKey;
    private readonly HotkeyBox _claudeKey;
    private readonly ComboBox _defaultAction;
    private readonly CheckBox _printScreen;
    private readonly CheckBox _winShiftS;
    private readonly CheckBox _magnifier;
    private readonly CheckBox _autostart;

    public SettingsForm(Settings settings, IReadOnlyList<IShotAction> actions)
    {
        _settings = settings;
        _actions = actions;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Snapix — настройки";
        Icon = AppIcon.Create(32);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.UiFontPt(10);
        ClientSize = new Size(520, 552);

        var y = 18;
        Section("Сохранение", ref y);
        Caption("Папка для снимков", y);
        _folder = new TextBox
        {
            ReadOnly = true,
            Location = new Point(20, y + 22),
            Size = new Size(368, 28),
            Text = settings.SaveFolder ?? "",
            PlaceholderText = "спросить при первом сохранении",
        };
        var browse = MakeButton("Выбрать…", new Point(396, y + 21), new Size(104, 30), primary: false);
        browse.Click += (_, _) => Browse();
        Controls.Add(_folder);
        Controls.Add(browse);
        y += 62;

        Caption("Имя файла (формат даты .NET, текст — в кавычках)", y);
        _pattern = new TextBox { Location = new Point(20, y + 22), Size = new Size(480, 28), Text = settings.FileNamePattern };
        Controls.Add(_pattern);
        y += 72;

        Section("Горячие клавиши", ref y);
        Caption("Снимок области", y);
        _captureKey = new HotkeyBox { Location = new Point(20, y + 22), Size = new Size(230, 28), Value = Hotkey.Parse(settings.CaptureHotkey) };
        Controls.Add(_captureKey);
        var claudeCaption = new Label { Text = "Снимок для Claude", Location = new Point(270, y), AutoSize = true, ForeColor = Theme.Muted };
        Controls.Add(claudeCaption);
        _claudeKey = new HotkeyBox { Location = new Point(270, y + 22), Size = new Size(230, 28), Value = Hotkey.Parse(settings.ClaudeHotkey) };
        Controls.Add(_claudeKey);
        y += 62;

        Caption("Enter или двойной клик по выделению", y);
        _defaultAction = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(20, y + 22),
            Size = new Size(230, 28),
            FlatStyle = FlatStyle.Flat,
        };
        foreach (var action in actions)
            _defaultAction.Items.Add(action.Title);
        _defaultAction.SelectedIndex = Math.Max(0, actions.ToList().FindIndex(a => a.Id == settings.DefaultAction));
        Controls.Add(_defaultAction);
        y += 72;

        Section("Поведение", ref y);
        _printScreen = Check("PrtSc открывает Snapix, а не «Ножницы» Windows", settings.TakeOverPrintScreen, ref y);
        _winShiftS = Check("Win+Shift+S тоже открывает Snapix", settings.TakeOverWinShiftS, ref y);
        _magnifier = Check("Лупа с координатами и цветом при выделении", settings.ShowMagnifier, ref y);
        _autostart = Check("Запускать вместе с Windows", settings.Autostart, ref y);

        var save = MakeButton("Сохранить", new Point(290, ClientSize.Height - 54), new Size(104, 34), primary: true);
        save.Click += (_, _) => Save();
        var cancel = MakeButton("Отмена", new Point(400, ClientSize.Height - 54), new Size(100, 34), primary: false);
        cancel.DialogResult = DialogResult.Cancel;
        Controls.Add(save);
        Controls.Add(cancel);
        AcceptButton = save;
        CancelButton = cancel;

        ResumeLayout(false);
        PerformLayout();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ApplyChrome(this);
    }

    private void Section(string title, ref int y)
    {
        Controls.Add(new Label
        {
            Text = title,
            Font = Theme.UiFontPt(11.5f, FontStyle.Bold),
            Location = new Point(18, y),
            AutoSize = true,
        });
        y += 32;
    }

    private void Caption(string text, int y) =>
        Controls.Add(new Label { Text = text, Location = new Point(20, y), AutoSize = true, ForeColor = Theme.Muted });

    private CheckBox Check(string text, bool value, ref int y)
    {
        var box = new CheckBox { Text = text, Checked = value, Location = new Point(20, y), AutoSize = true };
        Controls.Add(box);
        y += 30;
        return box;
    }

    private static Button MakeButton(string text, Point location, Size size, bool primary)
    {
        var button = new Button
        {
            Text = text,
            Location = location,
            Size = size,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Theme.Accent : Theme.PanelHi,
            ForeColor = primary ? Color.White : Theme.Text,
            Cursor = Cursors.Hand,
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private void Browse()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Куда сохранять снимки Snapix",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
            InitialDirectory = Directory.Exists(_folder.Text) ? _folder.Text : "",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _folder.Text = dialog.SelectedPath;
    }

    private void Save()
    {
        if (!_captureKey.Value.IsEmpty && _captureKey.Value == _claudeKey.Value)
        {
            MessageBox.Show(this, "У двух снимков одинаковые клавиши — поменяйте одну.", "Snapix",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            _ = DateTime.Now.ToString(_pattern.Text);
        }
        catch (FormatException)
        {
            MessageBox.Show(this, "Не получается разобрать формат имени файла.", "Snapix",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _settings.SaveFolder = string.IsNullOrWhiteSpace(_folder.Text) ? null : _folder.Text;
        _settings.FileNamePattern = string.IsNullOrWhiteSpace(_pattern.Text) ? new Settings().FileNamePattern : _pattern.Text;
        _settings.CaptureHotkey = _captureKey.Value.Serialize();
        _settings.ClaudeHotkey = _claudeKey.Value.Serialize();
        _settings.DefaultAction = _actions[Math.Max(0, _defaultAction.SelectedIndex)].Id;
        _settings.TakeOverPrintScreen = _printScreen.Checked;
        _settings.TakeOverWinShiftS = _winShiftS.Checked;
        _settings.ShowMagnifier = _magnifier.Checked;
        _settings.Autostart = _autostart.Checked;
        DialogResult = DialogResult.OK;
    }
}
