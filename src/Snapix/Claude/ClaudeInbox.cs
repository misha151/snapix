using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Encodings.Web;
using System.Text.Json;
using Snapix.Capture;

namespace Snapix.Claude;

/// <summary>Скрин в очереди: &lt;id&gt;.json рядом с &lt;id&gt;.png.</summary>
internal sealed class ShotMeta
{
    public string Id { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public string Caption { get; set; } = "";
    public string Window { get; set; } = "";
    public string Process { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public string Image { get; set; } = "";
    public string Status { get; set; } = "new";
}

/// <summary>Ответ Claude: &lt;id&gt;.reply.json, пишет bridge/snapix-reply.mjs.</summary>
internal sealed class ShotReply
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    public string Status { get; set; } = "done";
}

/// <summary>
/// Очередь скринов для Claude Code в %LOCALAPPDATA%\Snapix\inbox.
/// Слушатель (bridge/snapix-listen.mjs) читает новые скрины и обновляет listener.json раз в несколько секунд.
/// </summary>
internal sealed class ClaudeInbox : IDisposable
{
    /// <summary>Длинная сторона, которую Claude всё равно не превышает — больше слать незачем.</summary>
    private const int MaxSide = 1568;
    private const int Keep = 50;
    private static readonly TimeSpan ListenerTimeout = TimeSpan.FromSeconds(15);

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly FileSystemWatcher _watcher;
    private readonly Dictionary<string, DateTime> _seenReplies = [];

    public string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Snapix", "inbox");

    /// <summary>Приходит из фонового потока.</summary>
    public event Action<ShotReply>? Replied;

    public ClaudeInbox()
    {
        Directory.CreateDirectory(Folder);
        _watcher = new FileSystemWatcher(Folder, "*.reply.json")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
        };
        _watcher.Created += (_, e) => OnReplyFile(e.FullPath);
        _watcher.Changed += (_, e) => OnReplyFile(e.FullPath);
        _watcher.Renamed += (_, e) => OnReplyFile(e.FullPath);
        _watcher.EnableRaisingEvents = true;
    }

    public bool IsListening
    {
        get
        {
            var beat = new FileInfo(Path.Combine(Folder, "listener.json"));
            return beat.Exists && DateTime.UtcNow - beat.LastWriteTimeUtc < ListenerTimeout;
        }
    }

    public string Send(Bitmap image, string caption, CaptureInfo info)
    {
        Directory.CreateDirectory(Folder);
        var id = info.At.ToString("yyyyMMdd-HHmmss-fff");
        var png = Path.Combine(Folder, id + ".png");

        using (var scaled = Downscale(image))
            (scaled ?? image).Save(png, ImageFormat.Png);

        var size = FitSize(image.Size);
        var meta = new ShotMeta
        {
            Id = id,
            CreatedAt = new DateTimeOffset(info.At),
            Caption = caption,
            Window = info.WindowTitle,
            Process = info.ProcessName,
            Width = size.Width,
            Height = size.Height,
            Image = png,
        };
        // json пишется последним и атомарно: слушатель не увидит скрин без картинки
        var json = Path.Combine(Folder, id + ".json");
        File.WriteAllText(json + ".tmp", JsonSerializer.Serialize(meta, Json));
        File.Move(json + ".tmp", json, overwrite: true);

        Prune();
        return id;
    }

    private static Size FitSize(Size size)
    {
        var longest = Math.Max(size.Width, size.Height);
        if (longest <= MaxSide) return size;
        var k = (double)MaxSide / longest;
        return new Size(Math.Max(1, (int)Math.Round(size.Width * k)), Math.Max(1, (int)Math.Round(size.Height * k)));
    }

    private static Bitmap? Downscale(Bitmap image)
    {
        var size = FitSize(image.Size);
        if (size == image.Size) return null;
        var result = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(result);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(image, new Rectangle(Point.Empty, size));
        return result;
    }

    private void Prune()
    {
        var shots = Directory.GetFiles(Folder, "*.json")
            .Where(f => !f.EndsWith(".reply.json", StringComparison.OrdinalIgnoreCase)
                        && !Path.GetFileName(f).Equals("listener.json", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => f, StringComparer.Ordinal)
            .Skip(Keep);
        foreach (var json in shots)
        {
            var id = Path.GetFileNameWithoutExtension(json);
            foreach (var file in new[] { json, Path.Combine(Folder, id + ".png"), Path.Combine(Folder, id + ".reply.json") })
            {
                try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }

    private void OnReplyFile(string path)
    {
        ShotReply? reply = null;
        for (var attempt = 0; attempt < 6 && reply is null; attempt++)
        {
            try
            {
                var stamp = File.GetLastWriteTimeUtc(path);
                lock (_seenReplies)
                {
                    if (_seenReplies.TryGetValue(path, out var seen) && seen == stamp)
                        return;
                }
                reply = JsonSerializer.Deserialize<ShotReply>(File.ReadAllText(path), Json);
                lock (_seenReplies)
                    _seenReplies[path] = stamp;
            }
            catch (Exception e) when (e is IOException or JsonException)
            {
                // файл ещё дописывается
                Thread.Sleep(60);
            }
        }
        if (reply is not null && !string.IsNullOrWhiteSpace(reply.Text))
            Replied?.Invoke(reply);
    }

    public void Dispose() => _watcher.Dispose();
}
