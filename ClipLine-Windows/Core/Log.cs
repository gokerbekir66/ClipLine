using System;
using System.IO;

namespace ClipLine.Core;

internal static class Log
{
    private static readonly object Gate = new();
    public static string FilePath => Path.Combine(AppPaths.DataDir, "clipline.log");

    public static void Info(string msg) => Write("INFO ", msg);
    public static void Error(Exception ex) => Write("ERROR", ex.ToString());

    private static void Write(string level, string msg)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 1_000_000) fi.Delete();
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {msg}{Environment.NewLine}");
            }
        }
        catch { /* logging must never crash the app */ }
    }
}

internal static class AppPaths
{
    public static string ConfigDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipLine");
    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClipLine");
    public static string ClipsDir => Path.Combine(DataDir, "Clips");
}
