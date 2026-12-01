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
    /// <summary>Запуск вместе с Windows; по умолчанию включён, выключается галкой в настройках.</summary>
    public bool Autostart { get; set; } = true;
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
    private static string BackupPath => FilePath + ".bak";

    /// <summary>Битый основной файл (например, нули после выключения ПК) — берём прошлую копию.</summary>
    public static Settings Load() => TryLoad(FilePath) ?? TryLoad(BackupPath) ?? new Settings();

    private static Settings? TryLoad(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Json);
        }
        catch
        {
            // битый файл — пробуем следующий
        }
        return null;
    }

    public static void Save(Settings settings)
    {
        Directory.CreateDirectory(Folder);
        var tmp = FilePath + ".tmp";
        // Сброс на диск до подмены: иначе при выключении ПК остаётся файл из нулей (2026-12-01).
        using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write))
        {
            JsonSerializer.Serialize(stream, settings, Json);
            stream.Flush(flushToDisk: true);
        }
        if (TryLoad(FilePath) is not null)
            File.Copy(FilePath, BackupPath, overwrite: true);
        File.Move(tmp, FilePath, overwrite: true);
    }
}
