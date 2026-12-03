using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using ClipLine.Core;
using ClipLine.UI;

namespace ClipLine;

public partial class App : Application
{
    private Mutex? _mutex;
    private AppSettings _settings = null!;
    private ScreenshotStore _store = null!;
    private ScreenshotWatcher? _watcher;
    private ClipboardMonitor? _clipboard;
    private TrayIcon? _tray;
    private EdgeTabWindow _tab = null!;
    private ClotheslineWindow _line = null!;
    private SettingsWindow? _settingsWindow;
    private bool _lastAlwaysShowTab;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length >= 2 && e.Args[0] == "--export-icon")
        {
            IconFactory.Export(e.Args[1]);
            Shutdown();
            return;
        }

        _settings = AppSettings.Load();
        Loc.Set(_settings.Language);
        ThemeManager.Apply(_settings.Theme);
        ThemeManager.WatchSystem(() => _settings.Theme);

        _mutex = new Mutex(true, "ClipLine.SingleInstance.v1", out bool created);
        if (!created)
        {
            MessageBox.Show(Loc.T("AlreadyRunning"), "ClipLine");
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, a) => { Log.Error(a.Exception); a.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, a) => { if (a.ExceptionObject is Exception ex) Log.Error(ex); };
        Log.Info("ClipLine starting");

        _lastAlwaysShowTab = _settings.AlwaysShowTab;
        _store = new ScreenshotStore(_settings);

        _tab = new EdgeTabWindow(_settings);
        _line = new ClotheslineWindow(_store, _settings, () => _tab.CenterY);

        _tab.Clicked += () => _line.Toggle();
        _tab.HoverOpen += () => _line.Open();
        _tab.Moved += () => _line.Retract();
        _line.OpenChanged += open =>
        {
            _tab.SetOpen(open);
            if (open) Dispatcher.BeginInvoke(_tab.BringToFront, System.Windows.Threading.DispatcherPriority.Background);
            // the tab only lives as long as there is something new to look at
            if (!open && !_settings.AlwaysShowTab) _tab.Conceal();
        };
        _line.SettingsRequested += ShowSettings;
        _line.FolderRequested += OpenScreenshotsFolder;
        _store.Added += (_, animate) =>
        {
            if (!animate || _line.IsOpen) return;
            _tab.Reveal();
            _tab.Pulse();
        };

        if (_settings.AlwaysShowTab) _tab.Show();

        _watcher = new ScreenshotWatcher(
            onCreated: p => Dispatcher.BeginInvoke(() => _ = _store.AddAsync(p, isClip: false)),
            onDeleted: p => Dispatcher.BeginInvoke(() => _store.RemoveByPath(p)),
            onRenamed: (o, n) => Dispatcher.BeginInvoke(() => _store.Rename(o, n)));
        _watcher.Restart(_settings);

        _clipboard = new ClipboardMonitor(_settings, p => _ = _store.AddAsync(p, isClip: true));

        _tray = new TrayIcon(
            toggle: () => _line.Toggle(),
            settings: ShowSettings,
            openFolder: OpenScreenshotsFolder,
            quit: Quit);

        _settings.Changed += OnSettingsChanged;
        _ = _store.LoadInitialAsync(ScreenshotWatcher.InitialFiles(_settings));

        if (_settings.FirstRun)
        {
            _tray.Balloon(Loc.T("BalloonTitle"), Loc.T("BalloonText"));
            _settings.FirstRun = false;
            _settings.Save();
        }

        if (e.Args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase))) ShowSettings();
        if (e.Args.Any(a => a.Equals("--open", StringComparison.OrdinalIgnoreCase)))
            Dispatcher.BeginInvoke(new Action(() => _line.Open()), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private void OnSettingsChanged()
    {
        _watcher?.Restart(_settings);
        _store.Trim();
        Loc.Set(_settings.Language);
        ThemeManager.Apply(_settings.Theme);
        if (_settings.AlwaysShowTab != _lastAlwaysShowTab)
        {
            _lastAlwaysShowTab = _settings.AlwaysShowTab;
            if (_settings.AlwaysShowTab) _tab.Reveal();
            else if (!_line.IsOpen) _tab.Conceal();
        }
        AutoStart.Apply(_settings.LaunchAtStartup);
    }

    private void ShowSettings()
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(_settings);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void OpenScreenshotsFolder()
    {
        var dir = !string.IsNullOrWhiteSpace(_settings.CustomFolder) ? _settings.CustomFolder! : ScreenshotWatcher.ScreenshotsFolder;
        if (!Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        Native.OpenWithShell(dir);
    }

    private void Quit()
    {
        _tray?.Dispose();
        _watcher?.Dispose();
        _clipboard?.Dispose();
        Log.Info("ClipLine exiting");
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
