using Snapix.Platform;

namespace Snapix.App;

/// <summary>Сочетание клавиш: хранится строкой вида "Ctrl+PrintScreen".</summary>
internal readonly record struct Hotkey(Keys Key, Keys Modifiers)
{
    public static readonly Hotkey None = new(Keys.None, Keys.None);

    public bool IsEmpty => Key == Keys.None;

    public uint NativeModifiers =>
        (Modifiers.HasFlag(Keys.Control) ? Native.MOD_CONTROL : 0) |
        (Modifiers.HasFlag(Keys.Shift) ? Native.MOD_SHIFT : 0) |
        (Modifiers.HasFlag(Keys.Alt) ? Native.MOD_ALT : 0);

    public override string ToString() => IsEmpty ? "—" : Join(KeyTitle(Key));

    public string Serialize() => IsEmpty ? "" : Join(Key == Keys.PrintScreen ? "PrintScreen" : Key.ToString());

    public static Hotkey Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return None;
        var mods = Keys.None;
        var key = Keys.None;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": mods |= Keys.Control; break;
                case "shift": mods |= Keys.Shift; break;
                case "alt": mods |= Keys.Alt; break;
                default:
                    if (Enum.TryParse<Keys>(part, true, out var k))
                        key = k;
                    break;
            }
        }
        return key == Keys.None ? None : new Hotkey(key, mods);
    }

    private string Join(string key)
    {
        var parts = new List<string>(4);
        if (Modifiers.HasFlag(Keys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(Keys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(Keys.Alt)) parts.Add("Alt");
        parts.Add(key);
        return string.Join("+", parts);
    }

    private static string KeyTitle(Keys key) => key switch
    {
        Keys.PrintScreen => "PrtSc",
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
        Keys.Oemtilde => "`",
        Keys.Next => "PageDown",
        Keys.Prior => "PageUp",
        _ => key.ToString(),
    };
}
