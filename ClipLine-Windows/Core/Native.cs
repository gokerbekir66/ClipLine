using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace ClipLine.Core;

/// <summary>Win32 interop used by ClipLine (window styles, clipboard listener, acrylic, known folders).</summary>
internal static class Native
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x20;
    public const int WS_EX_TOOLWINDOW = 0x80;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WM_CLIPBOARDUPDATE = 0x031D;
    public const int WM_MOUSEACTIVATE = 0x0021;
    public const int MA_NOACTIVATE = 3;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT p);

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint flags, IntPtr token, out IntPtr path);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public uint GradientColor; // AABBGGRR
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    public static IntPtr Handle(Window w) => new WindowInteropHelper(w).EnsureHandle();

    public static void SetExStyle(Window w, int add, int remove = 0)
    {
        var h = Handle(w);
        long s = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
        s = (s | (long)add) & ~(long)remove;
        SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(s));
    }

    /// <summary>Acrylic blur-behind (Windows 10 1803+ / 11). Falls back silently.</summary>
    public static void EnableAcrylic(Window w, uint abgr)
    {
        try
        {
            var accent = new AccentPolicy { AccentState = 4 /* ACRYLICBLURBEHIND */, AccentFlags = 2, GradientColor = abgr };
            int size = Marshal.SizeOf(accent);
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, ptr, false);
                var data = new WindowCompositionAttributeData { Attribute = 19 /* WCA_ACCENT_POLICY */, Data = ptr, SizeOfData = size };
                SetWindowCompositionAttribute(Handle(w), ref data);
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    /// <summary>Windows 11 rounded corners (DWMWA_WINDOW_CORNER_PREFERENCE = 33, ROUNDSMALL = 3).</summary>
    public static void RoundCorners(Window w, bool small = true)
    {
        try { int pref = small ? 3 : 2; DwmSetWindowAttribute(Handle(w), 33, ref pref, sizeof(int)); }
        catch { /* pre-Win11 */ }
    }

    /// <summary>Dark title bar (DWMWA_USE_IMMERSIVE_DARK_MODE = 20, Windows 10 2004+ / 11).</summary>
    public static void SetDarkTitleBar(Window w, bool dark)
    {
        try { int v = dark ? 1 : 0; DwmSetWindowAttribute(Handle(w), 20, ref v, sizeof(int)); }
        catch { }
    }

    public static string? KnownFolder(Guid id)
    {
        try
        {
            if (SHGetKnownFolderPath(id, 0, IntPtr.Zero, out var p) == 0)
            {
                var s = Marshal.PtrToStringUni(p);
                Marshal.FreeCoTaskMem(p);
                return s;
            }
        }
        catch { }
        return null;
    }

    /// <summary>Cursor position converted to WPF device-independent units of the given visual.</summary>
    public static Point CursorDip(Visual v)
    {
        GetCursorPos(out var p);
        var src = PresentationSource.FromVisual(v);
        var pt = new Point(p.X, p.Y);
        return src?.CompositionTarget != null ? src.CompositionTarget.TransformFromDevice.Transform(pt) : pt;
    }

    public static void OpenWithShell(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error(ex); }
    }

    public static void RevealInExplorer(string path)
    {
        try { Process.Start("explorer.exe", $"/select,\"{path}\""); }
        catch (Exception ex) { Log.Error(ex); }
    }
}
