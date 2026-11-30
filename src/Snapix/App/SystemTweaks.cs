using Microsoft.Win32;

namespace Snapix.App;

/// <summary>Настройки Windows, которые меняет Snapix (только HKCU, всё обратимо).</summary>
internal static class SystemTweaks
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string KeyboardKey = @"Control Panel\Keyboard";
    private const string SnippingValue = "PrintScreenKeyForSnippingEnabled";

    public static void SetAutostart(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled && Environment.ProcessPath is { } exe)
            key.SetValue("Snapix", $"\"{exe}\"");
        else
            key.DeleteValue("Snapix", throwOnMissingValue: false);
    }

    /// <summary>Выключает или возвращает открытие «Ножниц» по клавише PrtSc.</summary>
    public static void SetSnippingOnPrintScreen(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyboardKey);
        if (key.GetValue(SnippingValue) is int current && current == (enabled ? 1 : 0))
            return;
        key.SetValue(SnippingValue, enabled ? 1 : 0, RegistryValueKind.DWord);
    }
}
