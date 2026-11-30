using System.Text.Encodings.Web;
using System.Text.Json;

namespace Snapix.App;

/// <summary>Настройки пользователя: %APPDATA%\Snapix\settings.json.</summary>
internal sealed class Settings
{
    /// <summary>null — спросить папку при первом сохранении.</summary>
    public string? SaveFolder { get; set; }
    public string FileNamePattern { get; set; } = "'Snapix' yyyy-MM-dd HH-mm-ss";
    public string CaptureHotkey { get; set; } = "PrintScreen";
    public string ClaudeHotkey { get; set; } = "Ctrl+PrintScreen";
    public string DefaultAction { get; set; } = "copy";
    public bool TakeOverPrintScreen { get; set; } = true;
    public bool TakeOverWinShiftS { get; set; } = true;
    public bool ShowMagnifier { get; set; }
    public bool Autostart { get; set; }
    public string LastColor { get; set; } = "#FF4D4F";
    public int LastWidth { get; set; } = 1;
}

internal static class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Snapix");

    private static string FilePath => Path.Combine(Folder, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new Settings();
        }
        catch
        {
            // битый файл — начинаем с настроек по умолчанию
        }
        return new Settings();
    }

    public static void Save(Settings settings)
    {
        Directory.CreateDirectory(Folder);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Json));
        File.Move(tmp, FilePath, overwrite: true);
    }
}
