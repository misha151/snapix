using System.Drawing.Drawing2D;

namespace Snapix.UI;

/// <summary>Значок Snapix: фиолетовая плитка с рамкой видоискателя. Рисуется кодом — без файлов ресурсов.</summary>
internal static class AppIcon
{
    public static Bitmap Render(int size, bool listening = false)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        var s = size / 32f;

        using (var tile = Theme.Round(new RectangleF(1 * s, 1 * s, 30 * s, 30 * s), 8 * s))
        using (var fill = new LinearGradientBrush(new PointF(0, 0), new PointF(size, size), Theme.AccentHi, Color.FromArgb(0x5B, 0x3D, 0xE8)))
            g.FillPath(fill, tile);

        using var pen = new Pen(Color.White, 2.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        const float a = 8, b = 24, l = 5.5f;
        g.DrawLines(pen, [new PointF(a * s, (a + l) * s), new PointF(a * s, a * s), new PointF((a + l) * s, a * s)]);
        g.DrawLines(pen, [new PointF((b - l) * s, a * s), new PointF(b * s, a * s), new PointF(b * s, (a + l) * s)]);
        g.DrawLines(pen, [new PointF(b * s, (b - l) * s), new PointF(b * s, b * s), new PointF((b - l) * s, b * s)]);
        g.DrawLines(pen, [new PointF((a + l) * s, b * s), new PointF(a * s, b * s), new PointF(a * s, (b - l) * s)]);

        using (var dot = new SolidBrush(Color.White))
            g.FillEllipse(dot, 13.5f * s, 13.5f * s, 5 * s, 5 * s);

        if (listening)
        {
            using var green = new SolidBrush(Color.FromArgb(0x52, 0xC4, 0x1A));
            using var ring = new Pen(Color.FromArgb(0x16, 0x17, 0x1B), 2 * s);
            var r = new RectangleF(21 * s, 21 * s, 10 * s, 10 * s);
            g.FillEllipse(green, r);
            g.DrawEllipse(ring, r);
        }
        return bmp;
    }

    public static Icon Create(int size, bool listening = false)
    {
        using var bmp = Render(size, listening);
        var handle = bmp.GetHicon();
        using var temp = Icon.FromHandle(handle);
        var icon = (Icon)temp.Clone();
        DestroyIcon(handle);
        return icon;
    }

    /// <summary>Многоразмерный .ico (PNG внутри) — для значка exe. Вызывается ключом --export-icon при сборке.</summary>
    public static void SaveIco(string path, params int[] sizes)
    {
        var images = sizes.Select(size =>
        {
            using var bmp = Render(size);
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return (size, data: ms.ToArray());
        }).ToList();

        using var file = File.Create(path);
        using var w = new BinaryWriter(file);
        w.Write((short)0);
        w.Write((short)1);
        w.Write((short)images.Count);
        var offset = 6 + 16 * images.Count;
        foreach (var (size, data) in images)
        {
            w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((short)1);
            w.Write((short)32);
            w.Write(data.Length);
            w.Write(offset);
            offset += data.Length;
        }
        foreach (var (_, data) in images)
            w.Write(data);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
