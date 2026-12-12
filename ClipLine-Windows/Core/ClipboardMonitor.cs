using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace ClipLine.Core;

/// <summary>
/// Captures images placed on the clipboard (Win + Shift + S / Snipping Tool, PrtScn ...)
/// via AddClipboardFormatListener on a message-only window and saves them as PNG.
/// </summary>
public sealed class ClipboardMonitor : IDisposable
{
    public const string SelfMarker = "ClipLine.Self";

    private readonly AppSettings _settings;
    private readonly Action<string> _onCaptured;
    private readonly HwndSource _sink;
    private readonly DispatcherTimer _debounce;
    private string? _lastHash;
    private readonly DateTime _startedAt = DateTime.Now;

    public ClipboardMonitor(AppSettings settings, Action<string> onCaptured)
    {
        _settings = settings;
        _onCaptured = onCaptured;

        var p = new HwndSourceParameters("ClipLineClipboardSink")
        {
            ParentWindow = new IntPtr(-3), // HWND_MESSAGE
            WindowStyle = 0, Width = 0, Height = 0
        };
        _sink = new HwndSource(p);
        _sink.AddHook(Hook);
        if (!Native.AddClipboardFormatListener(_sink.Handle)) Log.Info("AddClipboardFormatListener failed");

        // Snipping Tool sets several formats in a row: wait a moment, then read once.
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Capture(); };
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_CLIPBOARDUPDATE && _settings.CaptureClipboard && DateTime.Now > _startedAt.AddSeconds(2))
        {
            _debounce.Stop();
            _debounce.Start();
        }
        return IntPtr.Zero;
    }

    private void Capture()
    {
        try
        {
            var data = Clipboard.GetDataObject();
            if (data == null) return;
            var formats = data.GetFormats();
            if (formats.Contains(SelfMarker)) return;              // our own "copy" action
            Log.Info("Clipboard update: " + string.Join(", ", formats));
            bool hasImage = formats.Contains("PNG") || formats.Contains(DataFormats.Bitmap) || formats.Contains(DataFormats.Dib);
            // Files copied in Explorer carry only FileDrop. The Windows 11 Snipping Tool puts the image AND a
            // FileDrop of its auto-saved file on the clipboard, so FileDrop only disqualifies when no image is present.
            if (!hasImage) return;
            bool hasText = formats.Contains(DataFormats.UnicodeText) || formats.Contains(DataFormats.Text)
                           || formats.Contains(DataFormats.Html) || formats.Contains(DataFormats.Rtf);
            if (hasText && !_settings.CaptureTextCopies) return; // copied text, not a screenshot

            byte[]? png = null;
            if (formats.Contains("PNG") && data.GetData("PNG") is MemoryStream pngStream)
                png = pngStream.ToArray();
            else if (WF.Clipboard.ContainsImage())
            {
                using var img = WF.Clipboard.GetImage();
                if (img == null) return;
                using var ms = new MemoryStream();
                img.Save(ms, SD.Imaging.ImageFormat.Png);
                png = ms.ToArray();
            }
            if (png == null || png.Length == 0) return;

            var hash = Convert.ToHexString(SHA1.HashData(png));
            if (hash == _lastHash) return;
            _lastHash = hash;

            Directory.CreateDirectory(AppPaths.ClipsDir);
            var path = Path.Combine(AppPaths.ClipsDir, $"Clip {DateTime.Now:yyyy-MM-dd HH.mm.ss.fff}.png");
            File.WriteAllBytes(path, png);
            Log.Info($"Clipboard image captured -> {path}");
            CleanupOldClips();
            _onCaptured(path);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    private static void CleanupOldClips()
    {
        try
        {
            foreach (var f in new DirectoryInfo(AppPaths.ClipsDir).GetFiles("*.png")
                         .OrderByDescending(f => f.LastWriteTime).Skip(150))
                f.Delete();
        }
        catch { }
    }

    public void Dispose()
    {
        _debounce.Stop();
        Native.RemoveClipboardFormatListener(_sink.Handle);
        _sink.Dispose();
    }
}
