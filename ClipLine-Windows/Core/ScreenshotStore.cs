using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace ClipLine.Core;

public sealed class ScreenshotItem
{
    public ScreenshotItem(string path, bool isClip) { Path = path; IsClip = isClip; }
    public string Path { get; set; }
    public bool IsClip { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;
    public DateTime AddedAt { get; } = DateTime.Now;
    public int PixelWidth { get; set; }
    public int PixelHeight { get; set; }
    public BitmapSource? Thumb { get; set; }
    public string FileName => System.IO.Path.GetFileName(Path);
}

/// <summary>Ordered list of screenshots on the line (index 0 = newest). UI-thread only.</summary>
public sealed class ScreenshotStore
{
    private readonly AppSettings _settings;
    private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);

    public ScreenshotStore(AppSettings settings) { _settings = settings; }

    public List<ScreenshotItem> Items { get; } = new();

    /// <summary>(item, animate) — animate=false for the initial load.</summary>
    public event Action<ScreenshotItem, bool>? Added;
    public event Action<ScreenshotItem>? Removed;
    public event Action<ScreenshotItem>? Updated;
    public event Action? CountChanged;

    private ScreenshotItem? Find(string path) =>
        Items.FirstOrDefault(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase));

    public async Task AddAsync(string path, bool isClip, bool animate = true)
    {
        if (Find(path) != null || !_pending.Add(path)) return;
        try
        {
            var (thumb, w, h) = await Task.Run(() => ImageLoader.LoadThumb(path));
            if (Find(path) != null || !File.Exists(path)) return;

            // Snipping Tool both copies to the clipboard and auto-saves into Pictures\Screenshots.
            // Treat a clipboard capture and a saved file with identical pixel size within a few seconds as one shot.
            var twin = Items.FirstOrDefault(i => i.IsClip != isClip && w > 0 &&
                                                 i.PixelWidth == w && i.PixelHeight == h &&
                                                 (DateTime.Now - i.AddedAt).TotalSeconds < 8);
            if (twin != null)
            {
                if (twin.IsClip && !isClip)
                {
                    TryDelete(twin.Path);
                    twin.Path = path;
                    twin.IsClip = false;
                    Updated?.Invoke(twin);
                }
                else if (isClip) TryDelete(path);
                return;
            }

            var item = new ScreenshotItem(path, isClip)
            {
                Thumb = thumb, PixelWidth = w, PixelHeight = h,
                Time = SafeWriteTime(path)
            };
            Items.Insert(0, item);
            Log.Info($"Hung on line: {path} (clip={isClip}, animate={animate})");
            Added?.Invoke(item, animate);
            Trim();
            CountChanged?.Invoke();
        }
        catch (Exception ex) { Log.Error(ex); }
        finally { _pending.Remove(path); }
    }

    public void Remove(ScreenshotItem item)
    {
        if (Items.Remove(item)) { Removed?.Invoke(item); CountChanged?.Invoke(); }
    }

    public void RemoveByPath(string path)
    {
        var it = Find(path);
        if (it != null) Remove(it);
    }

    public void Rename(string oldPath, string newPath)
    {
        var it = Find(oldPath);
        if (it == null) { _ = AddAsync(newPath, false); return; }
        it.Path = newPath;
        Updated?.Invoke(it);
    }

    public void Trim()
    {
        bool changed = false;
        while (Items.Count > _settings.MaxItems)
        {
            var last = Items[^1];
            Items.RemoveAt(Items.Count - 1);
            Removed?.Invoke(last);
            changed = true;
        }
        if (changed) CountChanged?.Invoke();
    }

    /// <summary>Fill the line with the most recent existing screenshots on start-up.</summary>
    public async Task LoadInitialAsync(IEnumerable<string> files)
    {
        var list = await Task.Run(() => files
            .Where(File.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(SafeWriteTime)
            .Take(_settings.MaxItems)
            .Reverse() // oldest first, so the newest ends at index 0
            .ToList());

        foreach (var f in list) await AddAsync(f, IsClipPath(f), animate: false);
        Log.Info($"Initial load: {Items.Count} screenshots");
    }

    public static bool IsClipPath(string p) =>
        p.StartsWith(AppPaths.ClipsDir, StringComparison.OrdinalIgnoreCase);

    private static DateTime SafeWriteTime(string p)
    {
        try { return File.GetLastWriteTime(p); } catch { return DateTime.MinValue; }
    }

    private static void TryDelete(string p)
    {
        try { if (IsClipPath(p)) File.Delete(p); } catch { }
    }
}

public static class ImageLoader
{
    private static byte[] ReadShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var ms = new MemoryStream();
        fs.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>Decodes a small frozen thumbnail plus the original pixel size. Safe on any thread.</summary>
    public static (BitmapSource? thumb, int w, int h) LoadThumb(string path, int decodeWidth = 320)
    {
        try
        {
            var bytes = ReadShared(path);
            int w, h;
            using (var ms = new MemoryStream(bytes))
            {
                var dec = BitmapDecoder.Create(ms, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
                w = dec.Frames[0].PixelWidth;
                h = dec.Frames[0].PixelHeight;
            }
            using var ms2 = new MemoryStream(bytes);
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (w > decodeWidth) bi.DecodePixelWidth = decodeWidth;
            bi.StreamSource = ms2;
            bi.EndInit();
            bi.Freeze();
            return (bi, w, h);
        }
        catch (Exception ex)
        {
            // e.g. HEIC without the HEIF extension: the item still hangs, with a placeholder.
            Log.Info($"Thumbnail failed for {path}: {ex.GetType().Name}");
            return (null, 0, 0);
        }
    }

    public static BitmapSource? LoadFull(string path)
    {
        try
        {
            using var ms = new MemoryStream(ReadShared(path));
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.StreamSource = ms;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch (Exception ex) { Log.Error(ex); return null; }
    }
}
