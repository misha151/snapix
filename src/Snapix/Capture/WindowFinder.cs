using System.Diagnostics;
using System.Runtime.InteropServices;
using Snapix.Platform;

namespace Snapix.Capture;

/// <summary>Что было на экране в момент снимка — уходит Claude вместе со скрином.</summary>
internal sealed record CaptureInfo(string WindowTitle, string ProcessName, DateTime At);

/// <summary>Окно или монитор, к которому прилипает выделение. Rect — в координатах кадра.</summary>
internal sealed record SnapTarget(Rectangle Rect, string Title);

internal static class WindowFinder
{
    private static readonly HashSet<string> SkippedClasses =
        ["Progman", "WorkerW", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow"];

    public static CaptureInfo Foreground()
    {
        var hWnd = Native.GetForegroundWindow();
        var title = hWnd == IntPtr.Zero ? "" : Native.WindowText(hWnd);
        var process = "";
        if (hWnd != IntPtr.Zero)
        {
            Native.GetWindowThreadProcessId(hWnd, out var pid);
            try
            {
                using var p = Process.GetProcessById((int)pid);
                process = p.ProcessName + ".exe";
            }
            catch
            {
                // процесс уже закрылся или недоступен — не важно
            }
        }
        return new CaptureInfo(title, process, DateTime.Now);
    }

    /// <summary>Видимые окна сверху вниз по Z-порядку, затем мониторы.</summary>
    public static List<SnapTarget> Targets(Rectangle frame)
    {
        var result = new List<SnapTarget>();
        var self = Environment.ProcessId;
        Native.EnumWindows((hWnd, _) =>
        {
            if (!Native.IsWindowVisible(hWnd) || Native.IsIconic(hWnd))
                return true;
            if (Native.DwmGetInt(hWnd, Native.DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;
            Native.GetWindowThreadProcessId(hWnd, out var pid);
            if (pid == self || SkippedClasses.Contains(Native.ClassName(hWnd)))
                return true;
            if (Native.DwmGetRect(hWnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out var r, Marshal.SizeOf<Native.RECT>()) != 0)
                return true;
            var rect = r.ToRectangle();
            rect.Offset(-frame.X, -frame.Y);
            rect.Intersect(new Rectangle(Point.Empty, frame.Size));
            if (rect.Width >= 8 && rect.Height >= 8)
                result.Add(new SnapTarget(rect, Native.WindowText(hWnd)));
            return true;
        }, IntPtr.Zero);

        foreach (var screen in Screen.AllScreens)
        {
            var rect = screen.Bounds;
            rect.Offset(-frame.X, -frame.Y);
            result.Add(new SnapTarget(rect, screen.DeviceName));
        }
        return result;
    }
}
