using System.Runtime.InteropServices;
using Snapix.Platform;

namespace Snapix.App;

/// <summary>
/// Глобальные горячие клавиши. Обычные сочетания — через RegisterHotKey.
/// PrtSc Windows почти не доставляет через RegisterHotKey, поэтому его ловит низкоуровневый
/// перехватчик клавиатуры (так же делает Rewind): нажатие с нужными модификаторами забираем себе,
/// остальные (например, Alt+PrtSc) пропускаем дальше.
/// </summary>
internal sealed class HotkeyService : NativeWindow, IDisposable
{
    private const int WM_HOOKED = Native.WM_APP + 1;

    private readonly Dictionary<int, Action> _handlers = [];
    private readonly Dictionary<Hotkey, int> _hooked = [];
    private readonly Native.LowLevelKeyboardProc _hookProc;
    private IntPtr _hook;
    private bool _printScreenDown;
    private int _winShiftSId;
    private bool _winShiftSDown;
    private int _nextId = 1;

    /// <summary>Win+Shift+S (обычно «Ножницы») — тоже Snapix. Windows не даёт зарегистрировать Win-сочетания, только перехват.</summary>
    public bool HookWinShiftS(Action handler)
    {
        if (!EnsureHook())
        {
            Log.Write($"hotkey Win+Shift+S: keyboard hook FAILED, error {Marshal.GetLastWin32Error()}");
            return false;
        }
        _winShiftSId = _nextId++;
        _handlers[_winShiftSId] = handler;
        Log.Write($"hotkey Win+Shift+S: hooked id {_winShiftSId}");
        return true;
    }

    public HotkeyService()
    {
        _hookProc = HookProc; // держим ссылку, иначе GC соберёт делегат и Windows вызовет мусор
        // HWND_MESSAGE: окно только для сообщений, его не видно и нет в Alt+Tab
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
    }

    /// <summary>false — сочетание уже занято другой программой.</summary>
    public bool Register(Hotkey hotkey, Action handler)
    {
        if (hotkey.IsEmpty)
            return true;
        var id = _nextId++;

        if (hotkey.Key == Keys.PrintScreen)
        {
            if (!EnsureHook())
            {
                Log.Write($"hotkey {hotkey.Serialize()}: keyboard hook FAILED, error {Marshal.GetLastWin32Error()}");
                return false;
            }
            _hooked[hotkey] = id;
            _handlers[id] = handler;
            Log.Write($"hotkey {hotkey.Serialize()}: hooked id {id}");
            return true;
        }

        if (!Native.RegisterHotKey(Handle, id, hotkey.NativeModifiers | Native.MOD_NOREPEAT, (uint)hotkey.Key))
        {
            Log.Write($"hotkey {hotkey.Serialize()}: FAILED, error {Marshal.GetLastPInvokeError()}");
            return false;
        }
        Log.Write($"hotkey {hotkey.Serialize()}: ok id {id}");
        _handlers[id] = handler;
        return true;
    }

    public void UnregisterAll()
    {
        foreach (var id in _handlers.Keys)
            Native.UnregisterHotKey(Handle, id);
        _handlers.Clear();
        _hooked.Clear();
        _winShiftSId = 0;
        if (_hook != IntPtr.Zero)
        {
            Native.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private bool EnsureHook()
    {
        if (_hook == IntPtr.Zero)
            _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _hookProc, Native.GetModuleHandle(null), 0);
        return _hook != IntPtr.Zero;
    }

    /// <summary>Вызывается Windows на каждое нажатие — только сверить и отдать дальше, без тяжёлой работы.</summary>
    private IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && _winShiftSId != 0 && Marshal.ReadInt32(lParam) == (int)Keys.S)
        {
            var pressed = (int)wParam is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN;
            var win = Native.IsDown((int)Keys.LWin) || Native.IsDown((int)Keys.RWin);
            var ours = win && Native.IsDown((int)Keys.ShiftKey)
                       && !Native.IsDown((int)Keys.ControlKey) && !Native.IsDown((int)Keys.Menu);
            if (ours || (!pressed && _winShiftSDown))
            {
                if (pressed && !_winShiftSDown)
                {
                    // Пустое нажатие между Win↓ и Win↑ — иначе после отпускания Win откроется «Пуск»
                    const byte VK_NONAME = 0xE8;
                    Native.keybd_event(VK_NONAME, 0, 0, 0);
                    Native.keybd_event(VK_NONAME, 0, 0x2, 0);
                    Native.PostMessageW(Handle, WM_HOOKED, _winShiftSId, IntPtr.Zero);
                }
                _winShiftSDown = pressed;
                return 1;
            }
        }

        if (code >= 0 && Marshal.ReadInt32(lParam) == (int)Keys.PrintScreen)
        {
            var message = (int)wParam;
            var pressed = message is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN;
            var mods = Keys.None;
            if (Native.IsDown((int)Keys.ControlKey)) mods |= Keys.Control;
            if (Native.IsDown((int)Keys.ShiftKey)) mods |= Keys.Shift;
            if (Native.IsDown((int)Keys.Menu)) mods |= Keys.Alt;

            if (_hooked.TryGetValue(new Hotkey(Keys.PrintScreen, mods), out var id))
            {
                if (pressed && !_printScreenDown)
                    Native.PostMessageW(Handle, WM_HOOKED, id, IntPtr.Zero); // открыть снимок уже вне перехватчика
                _printScreenDown = pressed;
                return 1; // своё сочетание — дальше не пускаем («Ножницы» и прочие не сработают)
            }
            if (!pressed) _printScreenDown = false;
        }
        return Native.CallNextHookEx(_hook, code, wParam, lParam);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg is Native.WM_HOTKEY or WM_HOOKED && _handlers.TryGetValue((int)m.WParam, out var handler))
        {
            handler();
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        UnregisterAll();
        DestroyHandle();
    }
}
