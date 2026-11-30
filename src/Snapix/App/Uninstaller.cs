using System.Diagnostics;

namespace Snapix.App;

/// <summary>
/// Удаление из меню трея: возвращает «Ножницы» на PrtSc, убирает автозапуск, стирает настройки, журнал
/// и очередь Claude, а папку программы удаляет отдельным процессом уже после выхода (exe нельзя удалить,
/// пока он запущен). Сохранённые пользователем скрины не трогаются.
/// </summary>
internal static class Uninstaller
{
    /// <summary>Спросить и подготовить удаление. false — пользователь передумал.</summary>
    public static bool Confirm(out string folderToDelete)
    {
        folderToDelete = "";
        var exeDir = Path.GetDirectoryName(Environment.ProcessPath) ?? "";
        var answer = MessageBox.Show(
            "Удалить Snapix?\n\n" +
            "• PrtSc и Win+Shift+S снова будут открывать «Ножницы»\n" +
            "• автозапуск выключится\n" +
            "• удалятся программа, настройки и очередь скринов для Claude\n\n" +
            "Сохранённые вами скрины останутся на месте.",
            "Удаление Snapix", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
            return false;

        folderToDelete = exeDir;

        // Запуск из папки сборки (…\dist рядом с src\Snapix) — можно убрать и исходники, но только по отдельному «Да»
        var project = Directory.GetParent(exeDir)?.FullName;
        if (project is not null
            && Path.GetFileName(exeDir).Equals("dist", StringComparison.OrdinalIgnoreCase)
            && File.Exists(Path.Combine(project, "src", "Snapix", "Snapix.csproj")))
        {
            var source = MessageBox.Show(
                $"Удалить заодно и исходный код ({project})?\n\n«Нет» — удалится только программа ({exeDir}).",
                "Удаление Snapix", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (source == DialogResult.Yes)
                folderToDelete = project;
        }
        return true;
    }

    /// <summary>Убрать следы в Windows и данные. Вызывать, когда очередь Claude уже не отслеживается.</summary>
    public static void Clean(string folderToDelete)
    {
        try
        {
            SystemTweaks.SetSnippingOnPrintScreen(true);
            SystemTweaks.SetAutostart(false);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // не критично: в README есть ручной способ
        }

        DeleteQuietly(SettingsStore.Folder);
        DeleteQuietly(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Snapix"));

        if (string.IsNullOrEmpty(folderToDelete) || !Directory.Exists(folderToDelete))
            return;
        // Ждём ~2 с, пока Snapix закроется, и удаляем папку. Окна консоли не видно.
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"{folderToDelete}\"",
            CreateNoWindow = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetTempPath(),
        });
    }

    private static void DeleteQuietly(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
