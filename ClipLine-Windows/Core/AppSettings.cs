using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace ClipLine.Core;

public enum WindLevel { Off, Light, Medium }
public enum DeploySpeed { Slow, Normal, Fast }

/// <summary>User settings persisted as JSON in %APPDATA%\ClipLine\settings.json.</summary>
public sealed class AppSettings
{
    public static readonly int[] AllowedMaxItems = { 10, 20, 30, 50 };

    public int MaxItems { get; set; } = 20;
    public WindLevel Wind { get; set; } = WindLevel.Medium;
    public DeploySpeed Speed { get; set; } = DeploySpeed.Normal;
    public AppTheme Theme { get; set; } = AppTheme.System;
    /// <summary>"nl", "en", "tr" or null = system language.</summary>
    public string? Language { get; set; }
    public bool LaunchAtStartup { get; set; }
    public bool CaptureClipboard { get; set; } = true;
    public bool OpenOnHover { get; set; }
    /// <summary>false = the edge tab appears only after a new screenshot and hides again once the line is closed.</summary>
    public bool AlwaysShowTab { get; set; }
    /// <summary>Vertical position of the edge tab as a fraction of the work-area height (0 = default).</summary>
    public double TabPosition { get; set; }
    public bool WatchDesktop { get; set; } = true;
    public string? CustomFolder { get; set; }
    public bool FirstRun { get; set; } = true;
    public bool CheckUpdates { get; set; } = true;
    /// <summary>Also capture copies that carry text (Word, Excel, browsers put a picture next to the text).</summary>
    public bool CaptureTextCopies { get; set; }

    public event Action? Changed;

    private static string FilePath => Path.Combine(AppPaths.ConfigDir, "settings.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static AppSettings Load()
    {
        AppSettings s;
        try
        {
            s = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception ex) { Log.Error(ex); s = new AppSettings(); }

        if (Array.IndexOf(AllowedMaxItems, s.MaxItems) < 0) s.MaxItems = 20;
        if (!string.IsNullOrWhiteSpace(s.CustomFolder) && !Directory.Exists(s.CustomFolder)) s.CustomFolder = null;
        return s;
    }

    /// <summary>Demo mode (--demo): settings live in memory only, nothing is written.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool InMemoryOnly { get; set; }

    public void Save()
    {
        try
        {
            if (InMemoryOnly) { Changed?.Invoke(); return; }
            Directory.CreateDirectory(AppPaths.ConfigDir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception ex) { Log.Error(ex); }
        Changed?.Invoke();
    }
}

/// <summary>HKCU Run-key based "launch at sign-in".</summary>
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "ClipLine";

    public static void Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled && Environment.ProcessPath is { } exe)
                key.SetValue(Name, $"\"{exe}\"");
            else
                key.DeleteValue(Name, throwOnMissingValue: false);
        }
        catch (Exception ex) { Log.Error(ex); }
    }
}
