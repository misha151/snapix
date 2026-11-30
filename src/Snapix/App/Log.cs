namespace Snapix.App;

/// <summary>Короткий журнал для разбора проблем: %LOCALAPPDATA%\Snapix\snapix.log, держит последние ~200 КБ.</summary>
internal static class Log
{
    private static readonly string FilePath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Snapix", "snapix.log");

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var info = new FileInfo(FilePath);
            if (info.Exists && info.Length > 200_000)
                File.Move(FilePath, FilePath + ".old", overwrite: true);
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // журнал не должен ронять приложение
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
