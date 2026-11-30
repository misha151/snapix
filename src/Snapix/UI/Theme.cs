using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Snapix.Platform;

namespace Snapix.UI;

/// <summary>Цвета, шрифты и общие приёмы отрисовки.</summary>
internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(0x16, 0x17, 0x1B);
    public static readonly Color Panel = Color.FromArgb(0x20, 0x22, 0x28);
    public static readonly Color PanelHi = Color.FromArgb(0x2D, 0x30, 0x38);
    public static readonly Color Border = Color.FromArgb(0x3A, 0x3D, 0x47);
    public static readonly Color Text = Color.FromArgb(0xEC, 0xED, 0xF1);
    public static readonly Color Muted = Color.FromArgb(0x9A, 0x9D, 0xA8);
    public static readonly Color Accent = Color.FromArgb(0x7C, 0x5C, 0xFF);
    public static readonly Color AccentHi = Color.FromArgb(0x97, 0x7E, 0xFF);
    public static readonly Color Danger = Color.FromArgb(0xFF, 0x5C, 0x5C);

    /// <summary>Цвета пометок на скрине.</summary>
    public static readonly IReadOnlyList<Color> Palette =
    [
        Color.FromArgb(0xFF, 0x4D, 0x4F),
        Color.FromArgb(0xFF, 0xA9, 0x40),
        Color.FromArgb(0xFA, 0xDB, 0x14),
        Color.FromArgb(0x52, 0xC4, 0x1A),
        Color.FromArgb(0x40, 0xA9, 0xFF),
        Color.FromArgb(0xFF, 0xFF, 0xFF),
    ];

    private static readonly Lazy<string> UiFamily = new(() =>
        HasFont("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI");

    private static readonly Lazy<string> IconFamily = new(() =>
        HasFont("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets");

    /// <summary>Обычный текст — полужирным: тонкий Segoe UI на тёмном фоне читается плохо.</summary>
    private static readonly Lazy<string> TextFamily = new(() =>
        HasFont("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold"
        : HasFont("Segoe UI Semibold") ? "Segoe UI Semibold"
        : UiFamily.Value);

    public static string UiFontFamily => UiFamily.Value;
    public static string GlyphFontFamily => IconFamily.Value;

    /// <summary>Regular → полужирное начертание; Bold → жирный.</summary>
    public static Font UiFont(float px, FontStyle style = FontStyle.Regular) =>
        new(style == FontStyle.Regular ? TextFamily.Value : UiFontFamily, px, style, GraphicsUnit.Pixel);

    private static readonly Dictionary<(float, FontStyle, bool), Font> FontCache = [];

    /// <summary>Общий шрифт для отрисовки в каждом кадре — не создавать и не освобождать.</summary>
    public static Font Cached(float px, FontStyle style = FontStyle.Regular) =>
        CachedFont(px, style, glyph: false);

    public static Font CachedGlyph(float px) => CachedFont(px, FontStyle.Regular, glyph: true);

    private static Font CachedFont(float px, FontStyle style, bool glyph)
    {
        var key = (MathF.Round(px * 2) / 2, style, glyph);
        if (!FontCache.TryGetValue(key, out var font))
        {
            font = glyph ? GlyphFont(key.Item1) : UiFont(key.Item1, style);
            FontCache[key] = font;
        }
        return font;
    }

    /// <summary>Шрифт для обычных окон (подпись, настройки): в пунктах, чтобы WinForms правильно масштабировал его
    /// при переходе окна между мониторами с разным DPI. Пиксельные шрифты там ужимаются.</summary>
    public static Font UiFontPt(float pt, FontStyle style = FontStyle.Regular) =>
        new(style == FontStyle.Regular ? TextFamily.Value : UiFontFamily, pt, style, GraphicsUnit.Point);

    public static Font GlyphFont(float px) => new(GlyphFontFamily, px, FontStyle.Regular, GraphicsUnit.Pixel);

    private static bool HasFont(string name)
    {
        using var fonts = new InstalledFontCollection();
        return fonts.Families.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Скругления Windows 11 и тёмный заголовок окна.</summary>
    public static void ApplyChrome(Form form, bool small = false)
    {
        var corner = small ? Native.DWMWCP_ROUNDSMALL : Native.DWMWCP_ROUND;
        Native.DwmSetInt(form.Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
        var dark = 1;
        Native.DwmSetInt(form.Handle, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    public static Color Parse(string? hex, Color fallback)
    {
        try
        {
            return string.IsNullOrWhiteSpace(hex) ? fallback : ColorTranslator.FromHtml(hex);
        }
        catch
        {
            return fallback;
        }
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
