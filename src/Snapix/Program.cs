using Snapix.App;

namespace Snapix;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--export-icon", var iconPath])
        {
            UI.AppIcon.SaveIco(iconPath, 16, 20, 24, 32, 48, 64, 256);
            return;
        }

        using var mutex = new Mutex(true, "Snapix.SingleInstance", out var firstInstance);
        if (!firstInstance)
            return;

        Application.ThreadException += (_, e) => App.Log.Write($"error: {e.Exception}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => App.Log.Write($"fatal: {e.ExceptionObject}");
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        Application.Run(new TrayApp());
    }
}
