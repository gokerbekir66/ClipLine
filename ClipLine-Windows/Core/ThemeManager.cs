using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ClipLine.Core;

public enum AppTheme { System, Light, Dark }

/// <summary>
/// Light / dark palette exposed as application resources ("Theme.*" brushes, used with DynamicResource),
/// plus an event for code-built visuals (the hanging cards).
/// </summary>
public static class ThemeManager
{
    public static bool IsDark { get; private set; }
    public static event Action? Changed;

    private static readonly Dictionary<string, (string light, string dark)> Palette = new()
    {
        ["Theme.WindowBg"]     = ("#FFF6F5F2", "#FF1C1D21"),
        ["Theme.CardBg"]       = ("#FFFFFFFF", "#FF26282D"),
        ["Theme.CardBorder"]   = ("#14000000", "#1FFFFFFF"),
        ["Theme.Text"]         = ("#FF24221F", "#FFEDEBE7"),
        ["Theme.SubText"]      = ("#FF8A8680", "#FF9B978F"),
        ["Theme.Section"]      = ("#FF8A8680", "#FF8E8A83"),
        ["Theme.InputBg"]      = ("#FFF9F8F5", "#FF1F2125"),
        ["Theme.InputBorder"]  = ("#22000000", "#33FFFFFF"),
        ["Theme.ButtonBg"]     = ("#FFF1EFEA", "#FF33353B"),
        ["Theme.ButtonHover"]  = ("#FFE6E3DC", "#FF3E4047"),
        ["Theme.ButtonBorder"] = ("#1F000000", "#26FFFFFF"),
        ["Theme.Footer"]       = ("#FFB0ABA3", "#FF6F6B65"),
        ["Theme.PopupBg"]      = ("#FFFFFFFF", "#FF2B2D33"),
        ["Theme.Highlight"]    = ("#FFEDEAE3", "#FF3A3D44"),
        // polaroid cards on the line
        ["Theme.Polaroid"]       = ("#FFFCFBF7", "#FF2A2C31"),
        ["Theme.PolaroidBorder"] = ("#22000000", "#30FFFFFF"),
        ["Theme.PolaroidText"]   = ("#FF6E6960", "#FFB3AEA6"),
        ["Theme.Placeholder"]    = ("#FFE9E6DF", "#FF3A3C42"),
    };

    public static void Apply(AppTheme theme)
    {
        bool dark = theme switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => SystemPrefersDark()
        };
        var res = Application.Current.Resources;
        foreach (var (key, v) in Palette)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? v.dark : v.light));
            b.Freeze();
            res[key] = b;
        }
        bool changed = dark != IsDark;
        IsDark = dark;
        if (changed) Changed?.Invoke();
    }

    public static Brush Brush(string key) =>
        Application.Current.Resources[key] as Brush ?? Brushes.Magenta;

    public static bool SystemPrefersDark()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    /// <summary>Follow live Windows theme switches while "System" is selected.</summary>
    public static void WatchSystem(Func<AppTheme> current)
    {
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && current() == AppTheme.System)
                Application.Current.Dispatcher.BeginInvoke(() => Apply(AppTheme.System));
        };
    }
}
