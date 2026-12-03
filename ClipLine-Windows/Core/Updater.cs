using System;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace ClipLine.Core;

/// <summary>
/// In-app updates: asks GitHub for the latest release and, on request, runs the same one-line installer
/// as the README (it closes ClipLine, replaces the files in %LOCALAPPDATA%\Programs\ClipLine and starts it again).
/// </summary>
public static class Updater
{
    private const string Api = "https://api.github.com/repos/gokerbekir66/ClipLine/releases/latest";
    private const string Installer = "https://github.com/gokerbekir66/ClipLine/releases/latest/download/install-windows.ps1";

    public static Version Current { get; } = Normalize(typeof(Updater).Assembly.GetName().Version ?? new Version(1, 0, 0));
    public static string CurrentText => Current.ToString(3);

    /// <summary>Latest released version, null until a check succeeded.</summary>
    public static Version? Latest { get; private set; }
    public static bool UpdateAvailable => Latest != null && Latest > Current;

    /// <summary>Raised on the calling (UI) thread after every successful check.</summary>
    public static event Action? Changed;

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("ClipLine-Updater");
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    /// <returns>true = newer version available, false = up to date, null = check failed.</returns>
    public static async Task<bool?> CheckAsync()
    {
        try
        {
            var json = await Http.GetStringAsync(Api);
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var v)) return null;
            Latest = Normalize(v);
            Log.Info($"Update check: current {CurrentText}, latest {Latest.ToString(3)}");
            Changed?.Invoke();
            return UpdateAvailable;
        }
        catch (Exception ex)
        {
            Log.Info($"Update check failed: {ex.Message}");
            return null;
        }
    }

    public static void Install()
    {
        Log.Info($"Installing update {Latest?.ToString(3)}");
        Process.Start(new ProcessStartInfo("powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"irm {Installer} | iex\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        });
    }
}
