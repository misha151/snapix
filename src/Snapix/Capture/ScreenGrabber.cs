using System.Drawing.Imaging;
using Snapix.Platform;

namespace Snapix.Capture;

/// <summary>
/// Картинка в памяти GDI (DIB-секция), выбранная в свой DC. Выводится на экран через BitBlt —
/// в разы быстрее GDI+ на больших кадрах. Image — обёртка GDI+ над той же памятью, без копии.
/// </summary>
internal sealed class Surface : IDisposable
{
    private IntPtr _bitmap;
    private IntPtr _old;

    public IntPtr Dc { get; private set; }
    public IntPtr Bits { get; }
    public int Width { get; }
    public int Height { get; }
    public Bitmap Image { get; }

    public Surface(int width, int height)
    {
        Width = width;
        Height = height;
        var info = new Native.BITMAPINFOHEADER
        {
            biSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.BITMAPINFOHEADER>(),
            biWidth = width,
            biHeight = -height, // строки сверху вниз, как у Bitmap
            biPlanes = 1,
            biBitCount = 32,
        };
        var screen = Native.GetDC(IntPtr.Zero);
        try
        {
            Dc = Native.CreateCompatibleDC(screen);
            _bitmap = Native.CreateDIBSection(screen, ref info, 0, out var bits, IntPtr.Zero, 0);
            if (_bitmap == IntPtr.Zero)
                throw new OutOfMemoryException("Не хватило памяти под снимок экрана");
            Bits = bits;
        }
        finally
        {
            Native.ReleaseDC(IntPtr.Zero, screen);
        }
        _old = Native.SelectObject(Dc, _bitmap);
        Image = new Bitmap(width, height, width * 4, PixelFormat.Format32bppRgb, Bits);
    }

    /// <summary>
    /// Скопировать прямоугольник поверхности в чужой DC. targetOrigin — какая точка кадра лежит в (0,0) DC:
    /// у буфера отрисовки это начало перерисовываемой области (смещение GDI+ на HDC не переносится).
    /// </summary>
    public void BlitTo(IntPtr target, Rectangle r, Point targetOrigin) =>
        Native.BitBlt(target, r.X - targetOrigin.X, r.Y - targetOrigin.Y, r.Width, r.Height, Dc, r.X, r.Y, Native.SRCCOPY);

    public void Dispose()
    {
        Image.Dispose();
        if (Dc != IntPtr.Zero)
        {
            Native.SelectObject(Dc, _old);
            Native.DeleteDC(Dc);
            Dc = IntPtr.Zero;
        }
        if (_bitmap != IntPtr.Zero)
        {
            Native.DeleteObject(_bitmap);
            _bitmap = IntPtr.Zero;
        }
    }
}

/// <summary>Кадр всего виртуального экрана (все мониторы) и его положение на рабочем столе.</summary>
internal sealed class Snapshot(Surface surface, Rectangle bounds) : IDisposable
{
    public Surface Surface { get; } = surface;

    /// <summary>Кадр для GDI+ (лупа, размытие, итоговая картинка).</summary>
    public Bitmap Image => Surface.Image;

    /// <summary>Положение кадра в экранных координатах; (0,0) кадра = Bounds.Location.</summary>
    public Rectangle Bounds { get; } = bounds;

    public void Dispose() => Surface.Dispose();
}

internal static class ScreenGrabber
{
    public static Snapshot Grab()
    {
        var bounds = SystemInformation.VirtualScreen;
        var surface = new Surface(bounds.Width, bounds.Height);
        var screen = Native.GetDC(IntPtr.Zero);
        try
        {
            Native.BitBlt(surface.Dc, 0, 0, bounds.Width, bounds.Height, screen, bounds.X, bounds.Y, Native.SRCCOPY);
        }
        finally
        {
            Native.ReleaseDC(IntPtr.Zero, screen);
        }
        Native.GdiFlush();
        return new Snapshot(surface, bounds);
    }

    /// <summary>Затемнённая копия кадра (≈ 50% яркости) — фон оверлея. Считается напрямую по пикселям.</summary>
    public static unsafe Surface Dim(Surface source)
    {
        var dimmed = new Surface(source.Width, source.Height);
        var src = (uint*)source.Bits;
        var dst = (uint*)dimmed.Bits;
        Parallel.For(0, source.Height, y =>
        {
            var row = (long)y * source.Width;
            var s = src + row;
            var d = dst + row;
            for (var x = 0; x < source.Width; x++)
            {
                // каждый канал ÷2 и чуть холодный оттенок — как полупрозрачная тёмная плёнка
                var p = (s[x] >> 1) & 0x7F7F7Fu;
                d[x] = p + 0x030304u;
            }
        });
        return dimmed;
    }
}
