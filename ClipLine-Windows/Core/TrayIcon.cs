using System;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace ClipLine.Core;

/// <summary>System-tray icon (the app has no taskbar button).</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly WF.NotifyIcon _icon;

    private readonly Action _toggle, _settings, _openFolder, _quit, _update;
    private string? _updateVersion;
    private Action? _balloonClick;

    public TrayIcon(Action toggle, Action settings, Action openFolder, Action quit, Action update)
    {
        _toggle = toggle; _settings = settings; _openFolder = openFolder; _quit = quit; _update = update;
        _icon = new WF.NotifyIcon { Icon = IconFactory.Create(32), Visible = true };
        _icon.MouseClick += (_, e) => { if (e.Button == WF.MouseButtons.Left) _toggle(); };
        _icon.BalloonTipClicked += (_, _) => { var a = _balloonClick; _balloonClick = null; a?.Invoke(); };
        _icon.BalloonTipClosed += (_, _) => _balloonClick = null;
        BuildMenu();
        Loc.Changed += BuildMenu;
    }

    private void BuildMenu()
    {
        _icon.Text = Loc.T("TrayTooltip");
        var old = _icon.ContextMenuStrip;
        var menu = new WF.ContextMenuStrip();
        if (_updateVersion != null)
        {
            var up = new WF.ToolStripMenuItem(string.Format(Loc.T("TrayUpdate"), _updateVersion), null, (_, _) => _update());
            up.Font = new SD.Font(up.Font, SD.FontStyle.Bold);
            menu.Items.Add(up);
            menu.Items.Add(new WF.ToolStripSeparator());
        }
        menu.Items.Add(Loc.T("TrayToggle"), null, (_, _) => _toggle());
        menu.Items.Add(Loc.T("TrayFolder"), null, (_, _) => _openFolder());
        menu.Items.Add(Loc.T("TraySettings"), null, (_, _) => _settings());
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add(Loc.T("TrayQuit"), null, (_, _) => _quit());
        _icon.ContextMenuStrip = menu;
        old?.Dispose();
    }

    public void Balloon(string title, string text, Action? onClick = null)
    {
        _balloonClick = onClick;
        _icon.ShowBalloonTip(4000, title, text, WF.ToolTipIcon.Info);
    }

    /// <summary>Shows (version) or hides (null) the "Update to …" menu item.</summary>
    public void SetUpdate(string? version)
    {
        if (_updateVersion == version) return;
        _updateVersion = version;
        BuildMenu();
    }

    public void Dispose()
    {
        Loc.Changed -= BuildMenu;
        _icon.Visible = false;
        _icon.Dispose();
    }
}

