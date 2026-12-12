using System;
using System.Windows;
using ClipLine.Core;
using Microsoft.Win32;

namespace ClipLine.UI;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _s;
    private bool _loading = true;
    private bool _checking, _checkFailed, _installing;

    private static readonly WindLevel[] Winds = { WindLevel.Off, WindLevel.Light, WindLevel.Medium };
    private static readonly DeploySpeed[] Speeds = { DeploySpeed.Slow, DeploySpeed.Normal, DeploySpeed.Fast };
    private static readonly AppTheme[] Themes = { AppTheme.System, AppTheme.Light, AppTheme.Dark };

    public SettingsWindow(AppSettings settings)
    {
        _s = settings;
        InitializeComponent();
        Icon = IconFactory.CreateImageSource(32);
        Logo.Source = IconFactory.CreateImageSource(64);

        foreach (var n in AppSettings.AllowedMaxItems) MaxCombo.Items.Add(n);
        ApplyTexts();

        ClipboardCheck.IsChecked = _s.CaptureClipboard;
        ClipTextCheck.IsChecked = _s.CaptureTextCopies;
        AutoStartCheck.IsChecked = _s.LaunchAtStartup;
        TabCheck.IsChecked = _s.AlwaysShowTab;
        HoverCheck.IsChecked = _s.OpenOnHover;
        DesktopCheck.IsChecked = _s.WatchDesktop;
        UpdateCheck.IsChecked = _s.CheckUpdates;

        MaxCombo.SelectionChanged += (_, _) => Apply(() => _s.MaxItems = (int)MaxCombo.SelectedItem);
        WindCombo.SelectionChanged += (_, _) => { if (WindCombo.SelectedIndex >= 0) Apply(() => _s.Wind = Winds[WindCombo.SelectedIndex]); };
        ThemeCombo.SelectionChanged += (_, _) => { if (ThemeCombo.SelectedIndex >= 0) Apply(() => _s.Theme = Themes[ThemeCombo.SelectedIndex]); };
        SpeedCombo.SelectionChanged += (_, _) => { if (SpeedCombo.SelectedIndex >= 0) Apply(() => _s.Speed = Speeds[SpeedCombo.SelectedIndex]); };
        LangCombo.SelectionChanged += (_, _) =>
        {
            if (LangCombo.SelectedIndex < 0) return;
            Apply(() => _s.Language = LangCombo.SelectedIndex == 0 ? null : Loc.Languages[LangCombo.SelectedIndex - 1].code);
        };
        foreach (var cb in new[] { ClipboardCheck, ClipTextCheck, AutoStartCheck, TabCheck, HoverCheck, DesktopCheck, UpdateCheck })
        {
            cb.Checked += OnCheck;
            cb.Unchecked += OnCheck;
        }
        PickFolderButton.Click += (_, _) =>
        {
            var dlg = new OpenFolderDialog { Title = Loc.T("PickTitle") };
            if (dlg.ShowDialog(this) == true) Apply(() => _s.CustomFolder = dlg.FolderName);
            RefreshFolder();
        };
        ResetFolderButton.Click += (_, _) => { Apply(() => _s.CustomFolder = null); RefreshFolder(); };
        DoneButton.Click += (_, _) => Close();
        UpdateButton.Click += OnUpdateClick;

        Loc.Changed += OnLanguageChanged;
        ThemeManager.Changed += OnThemeChanged;
        Updater.Changed += RefreshUpdate;
        SourceInitialized += (_, _) => Native.SetDarkTitleBar(this, ThemeManager.IsDark);
        Closed += (_, _) => { Loc.Changed -= OnLanguageChanged; ThemeManager.Changed -= OnThemeChanged; Updater.Changed -= RefreshUpdate; };
        _loading = false;
    }

    private void OnThemeChanged()
    {
        Native.SetDarkTitleBar(this, ThemeManager.IsDark);
        // nudge the non-client area so the new title-bar colour is painted immediately
        var w = Width; Width = w + 1; Width = w;
    }

    private void OnLanguageChanged()
    {
        bool was = _loading;
        _loading = true;
        ApplyTexts();
        _loading = was;
    }

    /// <summary>Sets every visible string (and refills the localised combo boxes).</summary>
    private void ApplyTexts()
    {
        Title = Loc.T("SetTitle");
        TaglineText.Text = Loc.T("SetTagline");
        SecLineText.Text = Loc.T("SecLine");
        LangTitle.Text = Loc.T("LangTitle");
        LangSub.Text = Loc.T("LangSub");
        ThemeTitle.Text = Loc.T("ThemeTitle");
        ThemeSub.Text = Loc.T("ThemeSub");
        MaxTitle.Text = Loc.T("MaxTitle");
        MaxSub.Text = Loc.T("MaxSub");
        SpeedTitle.Text = Loc.T("SpeedTitle");
        SpeedSub.Text = Loc.T("SpeedSub");
        WindTitle.Text = Loc.T("WindTitle");
        WindSub.Text = Loc.T("WindSub");
        SecBehaviorText.Text = Loc.T("SecBehavior");
        ClipboardCheck.Content = Wrap(Loc.T("ChkClipboard"));
        ClipTextCheck.Content = Wrap(Loc.T("ChkClipText"));
        AutoStartCheck.Content = Wrap(Loc.T("ChkAutostart"));
        TabCheck.Content = Wrap(Loc.T("ChkAlwaysTab"));
        HoverCheck.Content = Wrap(Loc.T("ChkHover"));
        DesktopCheck.Content = Wrap(Loc.T("ChkDesktop"));
        UpdateCheck.Content = Wrap(Loc.T("ChkAutoUpdate"));
        SecFolderText.Text = Loc.T("SecFolder");
        PickFolderButton.Content = Loc.T("Pick");
        ResetFolderButton.Content = Loc.T("Default");
        DoneButton.Content = Loc.T("Done");
        VersionText.Text = $"ClipLine {Updater.CurrentText}";
        RefreshUpdate();

        LangCombo.Items.Clear();
        LangCombo.Items.Add($"{Loc.T("Auto")} ({Loc.Resolve(null).ToUpperInvariant()})");
        foreach (var l in Loc.Languages) LangCombo.Items.Add(l.name);
        LangCombo.SelectedIndex = string.IsNullOrEmpty(_s.Language) ? 0 : 1 + Array.FindIndex(Loc.Languages, l => l.code == _s.Language);

        WindCombo.Items.Clear();
        foreach (var w in new[] { "WindOff", "WindLight", "WindMedium" }) WindCombo.Items.Add(Loc.T(w));
        WindCombo.SelectedIndex = Array.IndexOf(Winds, _s.Wind);

        ThemeCombo.Items.Clear();
        foreach (var k in new[] { "ThemeSystem", "ThemeLight", "ThemeDark" }) ThemeCombo.Items.Add(Loc.T(k));
        ThemeCombo.SelectedIndex = Array.IndexOf(Themes, _s.Theme);

        SpeedCombo.Items.Clear();
        foreach (var k in new[] { "SpeedSlow", "SpeedNormal", "SpeedFast" }) SpeedCombo.Items.Add(Loc.T(k));
        SpeedCombo.SelectedIndex = Array.IndexOf(Speeds, _s.Speed);

        MaxCombo.SelectedItem = _s.MaxItems;
        RefreshFolder();
    }

    private static object Wrap(string s) => new System.Windows.Controls.TextBlock { Text = s, TextWrapping = TextWrapping.Wrap };

    private void OnCheck(object sender, RoutedEventArgs e) => Apply(() =>
    {
        _s.CaptureClipboard = ClipboardCheck.IsChecked == true;
        _s.CaptureTextCopies = ClipTextCheck.IsChecked == true;
        _s.LaunchAtStartup = AutoStartCheck.IsChecked == true;
        _s.AlwaysShowTab = TabCheck.IsChecked == true;
        _s.OpenOnHover = HoverCheck.IsChecked == true;
        _s.WatchDesktop = DesktopCheck.IsChecked == true;
        _s.CheckUpdates = UpdateCheck.IsChecked == true;
        RefreshFolder();
    });

    private async void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        if (Updater.UpdateAvailable)
        {
            _installing = true;
            RefreshUpdate();
            Updater.Install();
            return;
        }
        _checking = true;
        _checkFailed = false;
        RefreshUpdate();
        var result = await Updater.CheckAsync();
        _checking = false;
        _checkFailed = result == null;
        RefreshUpdate();
    }

    private void RefreshUpdate()
    {
        UpdateStatus.Text =
            _installing ? Loc.T("UpdInstalling") :
            _checking ? Loc.T("UpdChecking") :
            Updater.UpdateAvailable ? string.Format(Loc.T("UpdAvailable"), Updater.Latest!.ToString(3)) :
            _checkFailed ? Loc.T("UpdFailed") :
            Updater.Latest != null ? Loc.T("UpdLatest") : "";
        UpdateStatus.Visibility = UpdateStatus.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateButton.Content = Updater.UpdateAvailable ? Loc.T("UpdInstall") : Loc.T("UpdCheck");
        UpdateButton.IsEnabled = !_checking && !_installing;
    }

    private void Apply(Action change)
    {
        if (_loading) return;
        change();
        _s.Save();
    }

    private void RefreshFolder()
    {
        FolderBox.Text = string.IsNullOrWhiteSpace(_s.CustomFolder) ? Loc.T("NoCustomFolder") : _s.CustomFolder;
        FoldersInfo.Text = Loc.T("Watching") + "\n• " + string.Join("\n• ", ScreenshotWatcher.ActiveFolders(_s));
    }
}
