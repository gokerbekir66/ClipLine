using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClipLine.Core;

namespace ClipLine.UI;

/// <summary>
/// Full-width transparent band that holds the rope. Runs a 60 FPS physics loop
/// (CompositionTarget.Rendering) only while visible.
/// </summary>
public partial class ClotheslineWindow : Window
{
    private const double RopeY0 = 70;        // rope anchor height inside the band
    private const double StartX = 118;       // x of the first (newest) card
    private const double Spacing = 186;      // distance between cards
    private const int Segments = 72;

    private readonly ScreenshotStore _store;
    private readonly AppSettings _settings;
    private readonly Func<double> _anchorY;
    private readonly Dictionary<ScreenshotItem, HangingCard> _cards = new();
    private readonly List<HangingCard> _leaving = new();
    private readonly RopeSim _rope = new();
    private readonly Spring _deploy = new();
    private readonly Point[] _pts = new Point[Segments + 1];

    private double _scroll, _scrollTarget, _time, _reach, _sag, _p;
    private bool _open, _rendering, _dragging;
    private TimeSpan _lastFrame;
    private DateTime _closedAt = DateTime.MinValue;
    private IntPtr _foregroundAtOpen;
    private int _phaseSeed;

    public event Action<bool>? OpenChanged;
    public event Action? SettingsRequested;
    public event Action? FolderRequested;

    public bool IsOpen => _open;

    public ClotheslineWindow(ScreenshotStore store, AppSettings settings, Func<double> anchorY)
    {
        _store = store;
        _settings = settings;
        _anchorY = anchorY;
        InitializeComponent();

        SourceInitialized += (_, _) => Native.SetExStyle(this, Native.WS_EX_TOOLWINDOW);

        _store.Added += OnAdded;
        _store.Removed += OnRemoved;
        _store.Updated += item => { if (_cards.TryGetValue(item, out var c)) c.SetItem(item); };
        _store.CountChanged += UpdateCount;

        Root.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource == Root) Retract(); };
        MouseWheel += (_, e) => { _scrollTarget -= e.Delta * 0.9; e.Handled = true; };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Retract(); };
        Deactivated += (_, _) => { if (_open && !_dragging) Retract(); };

        GearButton.Click += (_, _) => { Retract(); SettingsRequested?.Invoke(); };
        FolderButton.Click += (_, _) => { Retract(); FolderRequested?.Invoke(); };
        CloseButton.Click += (_, _) => Retract();
        UpdateCount();
        ApplyTexts();
        Loc.Changed += ApplyTexts;
        ThemeManager.Changed += () => { foreach (var c in _cards.Values) c.ApplyTheme(); };
    }

    // ================================================================ open / close

    public void Toggle()
    {
        if (_open) Retract();
        else if ((DateTime.Now - _closedAt).TotalMilliseconds > 250) Open();
    }

    public void Open()
    {
        if (_open) return;
        var wa = SystemParameters.WorkArea;
        Left = wa.Left;
        Width = wa.Width;
        Top = Math.Max(wa.Top, _anchorY() - RopeY0);

        _open = true;
        _deploy.Target = 1;
        _foregroundAtOpen = Native.GetForegroundWindow();
        if (!IsVisible)
        {
            _deploy.Value = 0;
            _deploy.Velocity = 0;
            foreach (var c in _cards.Values) c.ResetMotion();
        }
        Show();
        Activate();
        Focus();
        if (_settings.Wind != WindLevel.Off) _rope.Impulse(0.5, 70); // the "whip" when the rope shoots out
        StartRendering();
        OpenChanged?.Invoke(true);
    }

    public void Retract()
    {
        if (!_open) return;
        _open = false;
        _closedAt = DateTime.Now;
        _deploy.Target = 0;
        OpenChanged?.Invoke(false);
    }

    private void StartRendering()
    {
        if (_rendering) return;
        _rendering = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnFrame;
    }

    private void StopRendering()
    {
        if (!_rendering) return;
        _rendering = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    // ================================================================ store events

    private void OnAdded(ScreenshotItem item, bool animate)
    {
        var card = new HangingCard(item, (_phaseSeed++ % 17) * 0.93);
        card.Clicked += CopyCard;
        card.DoubleClicked += c => Native.OpenWithShell(c.Item.Path);
        card.DragRequested += StartDrag;
        card.RemoveRequested += c => _store.Remove(c.Item);
        card.LandedOnRope += c =>
        {
            if (_settings.Wind == WindLevel.Off) return; // calm mode: no plucks
            if (_reach > 1) _rope.Impulse(Math.Clamp(c.X / _reach, 0, 1), 95);
            c.Pend.Omega += 1.2;
        };

        card.Slot = 0;
        if (animate)
        {
            card.DropY.Value = -190;   // falls onto the rope (immediately if open, on next open otherwise)
            card.Fade.Value = 0;
            card.Fade.Target = 1;
        }
        else
        {
            card.Landed = true;
            card.Fade.Value = card.Fade.Target = 1;
            int idx = _store.Items.IndexOf(item);
            card.Slot = idx < 0 ? 0 : idx;
        }

        _cards[item] = card;
        CardLayer.Children.Add(card);
        if (animate) _scrollTarget = 0; // bring the newest into view
    }

    private void OnRemoved(ScreenshotItem item)
    {
        if (!_cards.Remove(item, out var card)) return;
        if (!_rendering)
        {
            CardLayer.Children.Remove(card);
            return;
        }
        card.Removing = true;
        card.IsHitTestVisible = false;
        card.Fade.Target = 0;
        card.DropY.Target = 220; // drops off the line
        card.Pend.Omega += 2;
        _leaving.Add(card);
    }

    private void ApplyTexts()
    {
        FolderButton.ToolTip = Loc.T("TbFolder");
        GearButton.ToolTip = Loc.T("TbSettings");
        CloseButton.ToolTip = Loc.T("TbClose");
        EmptyTitleRun.Text = Loc.T("EmptyTitle");
        EmptyTextRun.Text = Loc.T("EmptyText");
        foreach (var c in _cards.Values) c.ApplyTexts();
    }

    private void UpdateCount()
    {
        CountText.Text = $"{_store.Items.Count} / {_settings.MaxItems}";
    }

    // ================================================================ interactions

    private void CopyCard(HangingCard card)
    {
        var path = card.Item.Path;
        if (!File.Exists(path)) { _store.Remove(card.Item); return; }

        var data = new DataObject();
        var bmp = ImageLoader.LoadFull(path);
        if (bmp != null) data.SetImage(bmp);
        if (Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            try { data.SetData("PNG", new MemoryStream(File.ReadAllBytes(path))); } catch { }
        }
        data.SetFileDropList(new StringCollection { path });
        data.SetData(ClipboardMonitor.SelfMarker, "1");

        for (int i = 0; i < 6; i++)
        {
            try { Clipboard.SetDataObject(data, true); break; }
            catch (COMException) { Thread.Sleep(40); }
        }
        card.Hop();
    }

    private void StartDrag(HangingCard card)
    {
        var path = card.Item.Path;
        if (!File.Exists(path)) { _store.Remove(card.Item); return; }

        _dragging = true;
        var ghost = new DragGhost(card.Item.Thumb);
        ghost.Show();
        ghost.Follow();
        Native.SetExStyle(this, Native.WS_EX_TRANSPARENT); // let drop targets underneath receive the drop

        void Feedback(object s, GiveFeedbackEventArgs e) => ghost.Follow();
        card.GiveFeedback += Feedback;
        DragDropEffects result = DragDropEffects.None;
        try
        {
            var data = new DataObject(DataFormats.FileDrop, new[] { path });
            result = DragDrop.DoDragDrop(card, data, DragDropEffects.Copy | DragDropEffects.Link);
        }
        catch (Exception ex) { Log.Error(ex); }
        finally
        {
            card.GiveFeedback -= Feedback;
            Native.SetExStyle(this, 0, Native.WS_EX_TRANSPARENT);
            ghost.Close();
            _dragging = false;
        }

        if (result != DragDropEffects.None) Retract();
        else Activate();
    }

    // ================================================================ physics frame

    private double RopeY(double x)
    {
        if (_reach <= 1) return RopeY0;
        double u = Math.Clamp(x / _reach, 0, 1);
        double pc = Math.Clamp(_p, 0, 1);
        double y = RopeY0 + _sag * RopeSim.Catenary(u) + _rope.Offset(u, x) * pc;

        // each pegged card weighs the rope down a little
        double env = Math.Sin(Math.PI * u);
        foreach (var c in _cards.Values)
        {
            double d = (x - c.X) / 80.0;
            if (d is > -3 and < 3) y += 6.5 * Math.Exp(-d * d) * env * pc * Math.Clamp(c.Fade.Value, 0, 1);
        }
        return y;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var rt = ((RenderingEventArgs)e).RenderingTime;
        if (rt == _lastFrame) return;
        double dt = _lastFrame == TimeSpan.Zero ? 1 / 60.0 : (rt - _lastFrame).TotalSeconds;
        _lastFrame = rt;
        dt = Math.Clamp(dt, 1 / 240.0, 1 / 20.0);

        var (ropeAmp, swingAmp, speed) = Wind.Params(_settings.Wind);
        double sdt = dt * speed;
        _time += sdt;

        // --- deploy spring: under-damped while opening (stretch overshoot), critical while closing
        var (kOpen, kClose) = Deploy.Stiffness(_settings.Speed);
        if (_open) _deploy.Step(dt, kOpen, Spring.Damping(kOpen, 0.62));
        else _deploy.Step(dt, kClose, Spring.Damping(kClose, 1.0));
        _p = _deploy.Value;

        if (!_open && _p < 0.004 && _deploy.Velocity < 0.5)
        {
            StopRendering();
            Hide();
            return;
        }

        // lost focus without a Deactivated event (activation was refused by the OS) -> treat as click-away
        if (_open && !_dragging && !IsActive)
        {
            var fg = Native.GetForegroundWindow();
            if (fg != _foregroundAtOpen && fg != Native.Handle(this)) Retract();
        }

        double W = ActualWidth;
        double pc = Math.Clamp(_p, 0, 1);
        double over = Math.Max(0, _p - 1);
        _reach = Math.Max(1, (W - 8) * pc);

        int n = _store.Items.Count;
        _sag = (24 + Math.Min(n, 12) * 2.2) * pc * (1 - Math.Min(0.8, over * 4));
        _rope.WindAmp = ropeAmp * pc;
        _rope.Step(sdt);

        // --- scrolling
        double maxScroll = Math.Max(0, StartX + (n - 1) * Spacing + HangingCard.CardWidth - (W - 40));
        _scrollTarget = Math.Clamp(_scrollTarget, 0, maxScroll);
        _scroll += (_scrollTarget - _scroll) * Math.Min(1, dt * 12);

        // --- card x positions (cards spread out as the rope extends)
        for (int i = 0; i < n; i++)
        {
            var c = _cards[_store.Items[i]];
            c.Slot += (i - c.Slot) * Math.Min(1, dt * 9);
            c.X = (StartX + c.Slot * Spacing - _scroll) * pc;
        }

        // --- rope geometry
        for (int j = 0; j <= Segments; j++)
        {
            double x = _reach * j / Segments;
            _pts[j] = new Point(x, RopeY(x));
        }
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(_pts[0], false, false);
            ctx.PolyLineTo(_pts.Skip(1).ToArray(), true, true);
        }
        geo.Freeze();
        Rope.Data = geo;
        RopeTwist.Data = geo;
        RopeShadow.Data = geo;

        Canvas.SetLeft(LeftKnob, -4);
        Canvas.SetTop(LeftKnob, RopeY0 - 6);
        Canvas.SetLeft(RightKnob, _reach - 6);
        Canvas.SetTop(RightKnob, _pts[Segments].Y - 6);
        RightKnob.Opacity = pc;

        // --- cards
        double alpha = Math.Clamp(_p * 1.6 - 0.15, 0, 1);
        bool landingAllowed = pc > 0.85;
        for (int i = 0; i < n; i++)
        {
            var c = _cards[_store.Items[i]];
            bool onScreen = c.X > -HangingCard.CardWidth && c.X < W + HangingCard.CardWidth;
            c.Visibility = onScreen ? Visibility.Visible : Visibility.Hidden;
            if (!landingAllowed && !c.Landed) { c.Opacity = 0; continue; } // new cards wait until the rope is out
            double y = RopeY(c.X);
            double slope = (RopeY(c.X + 3) - RopeY(c.X - 3)) / 6;
            c.Step(dt, _time, c.X, y, slope, swingAmp, alpha);
        }

        for (int i = _leaving.Count - 1; i >= 0; i--)
        {
            var c = _leaving[i];
            c.Step(dt, _time, c.X, RopeY(c.X), 0, swingAmp, alpha);
            if (c.Fade.Value < 0.02)
            {
                CardLayer.Children.Remove(c);
                _leaving.RemoveAt(i);
            }
        }

        // --- chrome
        double chrome = Math.Clamp((_p - 0.55) / 0.45, 0, 1);
        Toolbar.Opacity = chrome;
        Toolbar.IsHitTestVisible = chrome > 0.5;
        Shade.Opacity = pc;
        EmptyHint.Opacity = n == 0 ? chrome : 0;
        if (n == 0)
        {
            EmptyHint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(EmptyHint, (W - EmptyHint.DesiredSize.Width) / 2);
            Canvas.SetTop(EmptyHint, RopeY(W / 2) + 34);
        }
    }
}
