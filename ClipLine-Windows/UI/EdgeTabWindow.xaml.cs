using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ClipLine.Core;

namespace ClipLine.UI;

/// <summary>The small translucent tab pinned to the left screen edge (non-activating, always on top).</summary>
public partial class EdgeTabWindow : Window
{
    private const double NormalWidth = 10, HoverWidth = 15, TabHeight = 60;
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _hoverTimer;
    private bool _open;

    public event Action? Clicked;
    public event Action? HoverOpen;

    public EdgeTabWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        _hoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer.Stop();
            if (!IsMouseOver || _open || IsMouseCaptured) return;
            _hoverOpenedAt = DateTime.Now;
            HoverOpen?.Invoke();
        };

        SourceInitialized += (_, _) =>
        {
            Native.SetExStyle(this, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
            Native.EnableAcrylic(this, 0x55201C1C);
            Native.RoundCorners(this);
            HwndSource.FromHwnd(Native.Handle(this))?.AddHook(WndProc);
        };
        Loaded += (_, _) => Reposition();
        SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemParameters.WorkArea)) Dispatcher.BeginInvoke(Reposition);
        };

        MouseEnter += (_, _) =>
        {
            AnimateWidth(HoverWidth);
            if (_settings.OpenOnHover) _hoverTimer.Start();
        };
        MouseLeave += (_, _) => { AnimateWidth(NormalWidth); _hoverTimer.Stop(); };
        // press + vertical drag moves the tab along the edge; press + release without moving = click
        MouseLeftButtonDown += (_, e) =>
        {
            _hoverTimer.Stop();
            _pressScreenY = Native.CursorDip(this).Y;
            _pressTop = Top;
            _draggingTab = false;
            CaptureMouse();
            e.Handled = true;
        };
        MouseMove += (_, _) =>
        {
            if (!IsMouseCaptured) return;
            double dy = Native.CursorDip(this).Y - _pressScreenY;
            if (!_draggingTab && Math.Abs(dy) > 4) { _draggingTab = true; _hoverTimer.Stop(); Cursor = Cursors.SizeNS; }
            if (_draggingTab) Top = ClampTop(_pressTop + dy);
        };
        MouseLeftButtonUp += (_, _) =>
        {
            if (!IsMouseCaptured) return;
            ReleaseMouseCapture();
            _hoverTimer.Stop();
            Cursor = null;
            if (_draggingTab)
            {
                _draggingTab = false;
                var wa = SystemParameters.WorkArea;
                _settings.TabPosition = Math.Round((Top + TabHeight / 2 - wa.Top) / wa.Height, 4);
                _settings.Save();
                Moved?.Invoke();
            }
            // a click right after hover already opened the line must not close it again
            else if ((DateTime.Now - _hoverOpenedAt).TotalMilliseconds > 1200) Clicked?.Invoke();
        };
    }

    private double _pressScreenY, _pressTop;
    private bool _draggingTab;
    private DateTime _hoverOpenedAt = DateTime.MinValue;

    /// <summary>Raised after the user dragged the tab to a new height.</summary>
    public event Action? Moved;

    // the clothesline band (rope 70 DIP below its top, 410 DIP tall) must stay on screen
    private const double MinAbove = 70, MinBelow = 340;

    private double ClampTop(double top)
    {
        var wa = SystemParameters.WorkArea;
        double minCenter = wa.Top + MinAbove, maxCenter = wa.Bottom - MinBelow;
        double center = Math.Clamp(top + TabHeight / 2, minCenter, Math.Max(minCenter, maxCenter));
        return center - TabHeight / 2;
    }

    /// <summary>Vertical centre of the tab in screen DIPs — the rope starts here.</summary>
    public double CenterY
    {
        get
        {
            var wa = SystemParameters.WorkArea;
            double center = _settings.TabPosition is > 0 and < 1
                ? wa.Top + wa.Height * _settings.TabPosition
                : wa.Top + wa.Height / 2 - 40;
            return ClampTop(center - TabHeight / 2) + TabHeight / 2;
        }
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_MOUSEACTIVATE) { handled = true; return new IntPtr(Native.MA_NOACTIVATE); }
        return IntPtr.Zero;
    }

    private void Reposition()
    {
        var wa = SystemParameters.WorkArea;
        Height = TabHeight;
        Left = wa.Left;
        Top = CenterY - TabHeight / 2;
    }

    private void AnimateWidth(double to)
    {
        var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        BeginAnimation(WidthProperty, a);
    }

    /// <summary>Keep the tab above the (also topmost, freshly activated) clothesline band.</summary>
    public void BringToFront()
    {
        if (!IsVisible) return;
        Topmost = false;
        Topmost = true;
    }

    public void SetOpen(bool open)
    {
        _open = open;
        var a = new DoubleAnimation(open ? 180 : 0, TimeSpan.FromMilliseconds(320))
            { EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut } };
        ArrowRotate.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, a);
        if (open)
        {
            Dot.BeginAnimation(OpacityProperty, null);
            Dot.Opacity = 0;
        }
    }

    /// <summary>Fade the tab in (it is hidden until a screenshot arrives, unless "always visible").</summary>
    public void Reveal()
    {
        Log.Info($"Tab reveal (visible={IsVisible}, opacity={Opacity:0.00})");
        if (IsVisible && Opacity > 0.99) return;
        Reposition();
        if (!IsVisible) { Opacity = 0; Show(); }
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(350)));
    }

    /// <summary>Fade the tab out and hide it.</summary>
    public void Conceal()
    {
        if (!IsVisible) return;
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(300));
        a.Completed += (_, _) => { if (Opacity < 0.01) Hide(); };
        BeginAnimation(OpacityProperty, a);
    }

    /// <summary>Blue pulsing dot: a new screenshot arrived while the line was hidden.</summary>
    public void Pulse()
    {
        var a = new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(700))
            { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        Dot.BeginAnimation(OpacityProperty, a);
        Topmost = false; Topmost = true; // re-assert z-order above other topmost windows
    }
}
