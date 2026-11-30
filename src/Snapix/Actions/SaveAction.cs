using System.Diagnostics;
using System.Drawing.Imaging;
using Snapix.App;
using Snapix.UI;

namespace Snapix.Actions;

internal sealed class SaveAction(Settings settings, Action saveSettings) : IShotAction
{
    public string Id => "save";
    public string Title => "Сохранить";
    public string Glyph => "";
    public Keys Shortcut => Keys.Control | Keys.S;

    public ActionResult Execute(ShotContext context)
    {
        var folder = EnsureFolder(context.Owner);
        if (folder is null)
            return ActionResult.Stay;

        try
        {
            var path = UniquePath(folder, FileName());
            context.Image.Save(path, ImageFormat.Png);
            Toast.Show("Сохранено", Path.GetFileName(path),
                onClick: () => Process.Start("explorer.exe", $"/select,\"{path}\""));
            return ActionResult.Close;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
        {
            Toast.Show("Не удалось сохранить", e.Message, error: true);
            return ActionResult.Stay;
        }
    }

    private string? EnsureFolder(IWin32Window owner)
    {
        if (!string.IsNullOrWhiteSpace(settings.SaveFolder) && Directory.Exists(settings.SaveFolder))
            return settings.SaveFolder;

        using var dialog = new FolderBrowserDialog
        {
            Description = "Куда сохранять снимки Snapix",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };
        if (dialog.ShowDialog(owner) != DialogResult.OK)
            return null;
        settings.SaveFolder = dialog.SelectedPath;
        saveSettings();
        return dialog.SelectedPath;
    }

    private string FileName()
    {
        try
        {
            var name = DateTime.Now.ToString(settings.FileNamePattern);
            foreach (var bad in Path.GetInvalidFileNameChars())
                name = name.Replace(bad, '-');
            return string.IsNullOrWhiteSpace(name) ? "Snapix" : name;
        }
        catch (FormatException)
        {
            return DateTime.Now.ToString("'Snapix' yyyy-MM-dd HH-mm-ss");
        }
    }

    private static string UniquePath(string folder, string name)
    {
        var path = Path.Combine(folder, name + ".png");
        for (var i = 2; File.Exists(path); i++)
            path = Path.Combine(folder, $"{name} ({i}).png");
        return path;
    }
}
