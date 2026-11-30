using Snapix.App;

namespace Snapix.UI;

/// <summary>Поле «нажмите сочетание». Backspace или Delete — очистить.</summary>
internal sealed class HotkeyBox : TextBox
{
    private Hotkey _value;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]

    public Hotkey Value
    {
        get => _value;
        set
        {
            _value = value;
            Text = value.IsEmpty ? "не задано" : value.ToString();
        }
    }

    public HotkeyBox()
    {
        ReadOnly = true;
        ShortcutsEnabled = false;
        Cursor = Cursors.Hand;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
    }

    protected override bool IsInputKey(Keys keyData) => true;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;
        var key = e.KeyCode;
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)
        {
            if (e.Modifiers != Keys.None)
                Text = string.Join("+", Mods(e.Modifiers)) + "+…";
            return;
        }
        if (e.Modifiers == Keys.None && key is Keys.Back or Keys.Delete or Keys.Escape)
        {
            Value = key == Keys.Escape ? _value : Hotkey.None;
            return;
        }
        Value = new Hotkey(key, e.Modifiers);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        // PrtSc приходит в WinForms только как «отпущена»
        if (e.KeyCode == Keys.PrintScreen)
            Value = new Hotkey(Keys.PrintScreen, e.Modifiers);
        else if (_value.IsEmpty || Text.EndsWith('…'))
            Value = _value;
        e.Handled = true;
    }

    private static IEnumerable<string> Mods(Keys m)
    {
        if (m.HasFlag(Keys.Control)) yield return "Ctrl";
        if (m.HasFlag(Keys.Shift)) yield return "Shift";
        if (m.HasFlag(Keys.Alt)) yield return "Alt";
    }
}
