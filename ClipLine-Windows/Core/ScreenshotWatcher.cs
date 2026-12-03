using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ClipLine.Core;

/// <summary>Real-time watcher for the Screenshots folder, the Desktop and an optional custom folder.</summary>
public sealed class ScreenshotWatcher : IDisposable
{
    private static readonly HashSet<string> Exts = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".heic", ".heif", ".bmp", ".gif", ".webp", ".tif", ".tiff" };

    // Typical screenshot name prefixes (EN / TR / NL / DE / FR ...) used to pick existing desktop files on start-up.
    private static readonly string[] ShotPrefixes =
        { "screenshot", "screen shot", "ekran görüntüsü", "ekran resmi", "schermafbeelding", "bildschirmfoto", "capture", "snip" };

    private static readonly Guid ScreenshotsFolderId = new("b7bede81-df94-4682-a7d8-57a52620b86f");

    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly ConcurrentDictionary<string, DateTime> _recent = new(StringComparer.OrdinalIgnoreCase);
    private readonly Action<string> _onCreated;
    private readonly Action<string> _onDeleted;
    private readonly Action<string, string> _onRenamed;

    public ScreenshotWatcher(Action<string> onCreated, Action<string> onDeleted, Action<string, string> onRenamed)
    {
        _onCreated = onCreated;
        _onDeleted = onDeleted;
        _onRenamed = onRenamed;
    }

    public static bool IsImage(string path) => Exts.Contains(Path.GetExtension(path));

    public static string ScreenshotsFolder =>
        Native.KnownFolder(ScreenshotsFolderId)
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

    public static string DesktopFolder => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    /// <summary>Set by --demo: the only folder that is read and watched.</summary>
    public static string? DemoFolder { get; set; }

    public static List<string> ActiveFolders(AppSettings s)
    {
        if (DemoFolder != null) return new List<string> { DemoFolder };
        var list = new List<string> { ScreenshotsFolder };
        if (s.WatchDesktop) list.Add(DesktopFolder);
        if (!string.IsNullOrWhiteSpace(s.CustomFolder)) list.Add(s.CustomFolder!);
        return list.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Existing files that should hang on the line at start-up.</summary>
    public static IEnumerable<string> InitialFiles(AppSettings s)
    {
        IEnumerable<string> Images(string dir) =>
            Directory.Exists(dir) ? Directory.EnumerateFiles(dir).Where(IsImage) : Enumerable.Empty<string>();

        var files = new List<string>();
        if (DemoFolder != null) return Images(DemoFolder).ToList();
        try
        {
            files.AddRange(Images(ScreenshotsFolder));
            files.AddRange(Images(AppPaths.ClipsDir));
            if (!string.IsNullOrWhiteSpace(s.CustomFolder)) files.AddRange(Images(s.CustomFolder!));
            if (s.WatchDesktop)
                files.AddRange(Images(DesktopFolder).Where(f =>
                    ShotPrefixes.Any(p => Path.GetFileName(f).StartsWith(p, StringComparison.OrdinalIgnoreCase))));
        }
        catch (Exception ex) { Log.Error(ex); }
        return files;
    }

    public void Restart(AppSettings s)
    {
        Stop();
        foreach (var dir in ActiveFolders(s))
        {
            try
            {
                var w = new FileSystemWatcher(dir)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    InternalBufferSize = 64 * 1024
                };
                w.Created += (_, e) => OnCreated(e.FullPath);
                w.Deleted += (_, e) => { if (IsImage(e.FullPath)) _onDeleted(e.FullPath); };
                w.Renamed += (_, e) =>
                {
                    if (IsImage(e.OldFullPath) && IsImage(e.FullPath)) _onRenamed(e.OldFullPath, e.FullPath);
                    else OnCreated(e.FullPath); // e.g. "shot.tmp" -> "shot.png"
                };
                w.Error += (_, e) => Log.Error(e.GetException());
                w.EnableRaisingEvents = true;
                _watchers.Add(w);
                Log.Info($"Watching {dir}");
            }
            catch (Exception ex) { Log.Error(ex); }
        }
    }

    private void OnCreated(string path)
    {
        Log.Info($"FS event: {path}");
        if (!IsImage(path)) return;
        var name = Path.GetFileName(path);
        if (name.StartsWith("~") || name.StartsWith(".")) return;
        var now = DateTime.Now;
        if (_recent.TryGetValue(path, out var t) && (now - t).TotalSeconds < 3) return;
        _recent[path] = now;

        Task.Run(async () =>
        {
            if (await WaitUntilReady(path)) _onCreated(path);
        });
    }

    /// <summary>Wait until the writer has finished (size stable and file openable).</summary>
    private static async Task<bool> WaitUntilReady(string path)
    {
        long last = -1;
        for (int i = 0; i < 60; i++)
        {
            try
            {
                var fi = new FileInfo(path);
                if (fi.Exists)
                {
                    if (fi.Length > 0 && fi.Length == last)
                    {
                        using var _ = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        return true;
                    }
                    last = fi.Length;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            await Task.Delay(120);
        }
        return false;
    }

    private void Stop()
    {
        foreach (var w in _watchers) { w.EnableRaisingEvents = false; w.Dispose(); }
        _watchers.Clear();
    }

    public void Dispose() => Stop();
}
