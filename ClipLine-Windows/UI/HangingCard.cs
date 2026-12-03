using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using ClipLine.Core;

namespace ClipLine.UI;

/// <summary>
/// One screenshot hanging on the rope: a polaroid-style card held at its top centre by a wooden peg.
/// The pivot (CardWidth/2, PegGrip) sits exactly on the rope.
/// </summary>
public sealed class HangingCard : Grid
{
    public const double CardWidth = 156;
    public const double PegGrip = 15;   // y of the rope inside the card element
    private const double ImagePad = 6;

    public ScreenshotItem Item { get; private set; }

    public readonly Pendulum Pend = new();
    public readonly Spring DropY = new();          // vertical offset (drop-in / copy hop / fall-off)
    public readonly Spring Hover = new(1.0);      // scale
    public readonly Spring Fade = new();          // opacity 0..1
    public double Slot;                           // smoothed index on the line
    public double Phase;                          // wind phase
    public bool Landed;
    public bool Removing;
    public double X;

    private bool _hasPrev;
    private double _prevX, _prevVx;
    private bool _hover, _pressed;
    private bool _calm; // wind "Off": no kicks, strongly damped pendulum
    private Point _downPoint;

    private readonly RotateTransform _rot;
    private readonly ScaleTransform _scale;
    private readonly Image _image;
    private readonly Border _imageHost;
    private readonly TextBlock _label;
    private readonly Border _toast;
    private readonly TextBlock _placeholder;
    private readonly Border _body;

    public event Action<HangingCard>? Clicked;
    public event Action<HangingCard>? DoubleClicked;
    public event Action<HangingCard>? DragRequested;
    public event Action<HangingCard>? LandedOnRope;
    public event Action<HangingCard>? RemoveRequested;

    public HangingCard(ScreenshotItem item, double phase)
    {
        Item = item;
        Phase = phase;
        Width = CardWidth;
        Cursor = Cursors.Hand;
        ClipToBounds = false;

        _scale = new ScaleTransform(1, 1, CardWidth / 2, PegGrip);
        _rot = new RotateTransform(0, CardWidth / 2, PegGrip);
        var tg = new TransformGroup();
        tg.Children.Add(_scale);
        tg.Children.Add(_rot);
        RenderTransform = tg;

        // --- polaroid body ----------------------------------------------------
        _image = new Image { Stretch = Stretch.UniformToFill, VerticalAlignment = VerticalAlignment.Top };
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        _placeholder = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x86, 0x80)),
            FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
        _imageHost = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0xE9, 0xE6, 0xDF)),
            ClipToBounds = true,
            Child = new Grid { Children = { _placeholder, _image } }
        };
        _label = new TextBlock
        {
            FontSize = 10.5,
            FontFamily = new FontFamily("Segoe UI"),
            Foreground = new SolidColorBrush(Color.FromRgb(0x6E, 0x69, 0x60)),
            Margin = new Thickness(1, 5, 1, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var body = _body = new Border
        {
            Margin = new Thickness(0, 8, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Color.FromRgb(0xFC, 0xFB, 0xF7)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x22, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(ImagePad, ImagePad + 2, ImagePad, 6),
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 5, Direction = 270, Opacity = 0.38, Color = Colors.Black },
            Child = new StackPanel { Children = { _imageHost, _label } }
        };
        Children.Add(body);
        Children.Add(BuildPeg());

        _toast = BuildToast();
        Children.Add(_toast);

        CacheMode = new BitmapCache { RenderAtScale = 1.25, EnableClearType = false, SnapsToDevicePixels = false };

        ToolTip = new ToolTip { Content = "" };
        ToolTipService.SetInitialShowDelay(this, 900);
        ContextMenu = BuildMenu();

        SetItem(item);
        ApplyTheme();
    }

    /// <summary>Polaroid colours follow the light / dark theme.</summary>
    public void ApplyTheme()
    {
        _body.Background = ThemeManager.Brush("Theme.Polaroid");
        _body.BorderBrush = ThemeManager.Brush("Theme.PolaroidBorder");
        _label.Foreground = ThemeManager.Brush("Theme.PolaroidText");
        _placeholder.Foreground = ThemeManager.Brush("Theme.PolaroidText");
        _imageHost.Background = ThemeManager.Brush("Theme.Placeholder");
    }

    /// <summary>Re-applies all localised strings (language switched at runtime).</summary>
    public void ApplyTexts()
    {
        ContextMenu = BuildMenu();
        if (_toast.Child is TextBlock tb) tb.Text = Loc.T("Copied");
        SetItem(Item);
    }

    public void SetItem(ScreenshotItem item)
    {
        Item = item;
        _image.Source = item.Thumb;
        double w = CardWidth - ImagePad * 2 - 2;
        double h = item.PixelWidth > 0 ? w * item.PixelHeight / item.PixelWidth : w * 0.62;
        _imageHost.Height = Math.Clamp(h, 64, 150);
        _placeholder.Text = item.Thumb == null ? $"{Loc.T("NoPreview")}\n{System.IO.Path.GetExtension(item.Path).ToUpperInvariant()}" : "";
        var source = item.IsClip ? Loc.T("Clipboard") : item.FileName;
        _label.Text = $"{item.Time:HH:mm}  ·  {source}";
        if (ToolTip is ToolTip tt)
            tt.Content = $"{item.FileName}\n{item.PixelWidth}×{item.PixelHeight}";
    }

    // ------------------------------------------------------------------ visuals

    private static FrameworkElement BuildPeg()
    {
        var c = new Canvas
        {
            Width = 16, Height = 40,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -6, 0, 0),
            Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 1.5, Direction = 270, Opacity = 0.45 }
        };

        Brush Wood(byte r1, byte g1, byte b1, byte r2, byte g2, byte b2) =>
            new LinearGradientBrush(Color.FromRgb(r1, g1, b1), Color.FromRgb(r2, g2, b2), new Point(0, 0), new Point(1, 0.15));

        var left = new Rectangle { Width = 7.5, Height = 40, RadiusX = 2.5, RadiusY = 2.5, Fill = Wood(0xEE, 0xC5, 0x8C, 0xC8, 0x8F, 0x52) };
        var right = new Rectangle { Width = 7.5, Height = 40, RadiusX = 2.5, RadiusY = 2.5, Fill = Wood(0xDB, 0xA8, 0x6C, 0xA8, 0x72, 0x3C) };
        Canvas.SetLeft(left, 0.5);
        Canvas.SetLeft(right, 8);
        var seam = new Rectangle { Width = 1, Height = 40, Fill = new SolidColorBrush(Color.FromArgb(0x99, 0x5C, 0x3A, 0x1C)) };
        Canvas.SetLeft(seam, 7.6);
        // grain lines
        var grain1 = new Rectangle { Width = 0.7, Height = 26, Fill = new SolidColorBrush(Color.FromArgb(0x40, 0x7A, 0x4A, 0x20)) };
        Canvas.SetLeft(grain1, 3); Canvas.SetTop(grain1, 8);
        var grain2 = new Rectangle { Width = 0.7, Height = 20, Fill = new SolidColorBrush(Color.FromArgb(0x40, 0x7A, 0x4A, 0x20)) };
        Canvas.SetLeft(grain2, 11.5); Canvas.SetTop(grain2, 14);
        // metal spring coil around the rope (rope at canvas y = 21)
        var coilBack = new Ellipse { Width = 15, Height = 7, Stroke = new SolidColorBrush(Color.FromRgb(0x7D, 0x83, 0x8C)), StrokeThickness = 1.6 };
        Canvas.SetLeft(coilBack, 0.5); Canvas.SetTop(coilBack, 17.5);
        var coilFront = new Ellipse
        {
            Width = 15, Height = 6, StrokeThickness = 1.8,
            Stroke = new LinearGradientBrush(Color.FromRgb(0xF2, 0xF4, 0xF7), Color.FromRgb(0x9A, 0xA1, 0xAA), 90)
        };
        Canvas.SetLeft(coilFront, 0.5); Canvas.SetTop(coilFront, 19.5);

        c.Children.Add(left);
        c.Children.Add(right);
        c.Children.Add(seam);
        c.Children.Add(grain1);
        c.Children.Add(grain2);
        c.Children.Add(coilBack);
        c.Children.Add(coilFront);
        return c;
    }

    private static Border BuildToast() => new()
    {
        Background = new SolidColorBrush(Color.FromArgb(0xEE, 0x1E, 0x1F, 0x24)),
        CornerRadius = new CornerRadius(11),
        Padding = new Thickness(10, 4, 11, 5),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new Thickness(0, -36, 0, 0),
        Opacity = 0,
        IsHitTestVisible = false,
        RenderTransform = new TranslateTransform(),
        Child = new TextBlock
        {
            Text = Loc.T("Copied"),
            Foreground = Brushes.White,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold
        }
    };

    private ContextMenu BuildMenu()
    {
        var m = new ContextMenu();
        MenuItem Add(string header, Action a)
        {
            var mi = new MenuItem { Header = header };
            mi.Click += (_, _) => a();
            m.Items.Add(mi);
            return mi;
        }
        Add(Loc.T("MenuCopy"), () => Clicked?.Invoke(this));
        Add(Loc.T("MenuOpen"), () => DoubleClicked?.Invoke(this));
        Add(Loc.T("MenuReveal"), () => Native.RevealInExplorer(this.Item.Path));
        m.Items.Add(new Separator());
        Add(Loc.T("MenuRemove"), () => RemoveRequested?.Invoke(this));
        return m;
    }

    // ------------------------------------------------------------------ feedback

    /// <summary>Copy feedback: the peg hops off the rope, the card swings and a toast pops.</summary>
    public void Hop()
    {
        DropY.Velocity -= 230;
        if (!_calm) Pend.Omega += Pend.Theta >= 0 ? 0.9 : -0.9;

        var tt = (TranslateTransform)_toast.RenderTransform;
        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(950))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1350))));
        _toast.BeginAnimation(OpacityProperty, fade);
        tt.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut } });
    }

    // ------------------------------------------------------------------ mouse

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Hover.Target = 1.12;
        double side = e.GetPosition(this).X < CardWidth / 2 ? 1 : -1; // push away from the cursor
        if (!_calm) Pend.Omega += 1.5 * side;
        Panel.SetZIndex(this, 1000);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        Hover.Target = 1.0;
        Panel.SetZIndex(this, 0);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ClickCount >= 2)
        {
            _pressed = false;
            DoubleClicked?.Invoke(this);
            return;
        }
        _pressed = true;
        _downPoint = e.GetPosition((IInputElement)Parent);
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_pressed || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition((IInputElement)Parent);
        if ((p - _downPoint).Length > 6)
        {
            _pressed = false;
            ReleaseMouseCapture();
            DragRequested?.Invoke(this);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!_pressed) return;
        _pressed = false;
        ReleaseMouseCapture();
        Clicked?.Invoke(this);
    }

    // ------------------------------------------------------------------ physics frame

    /// <param name="x">Pivot x on the rope.</param>
    /// <param name="ropeY">Rope y at x.</param>
    /// <param name="slope">Rope dy/dx at x.</param>
    /// <param name="swingAmp">Wind swing amplitude (rad).</param>
    /// <param name="alpha">Global opacity (deploy progress).</param>
    public void Step(double dt, double t, double x, double ropeY, double slope, double swingAmp, double alpha)
    {
        X = x;
        if (!_hasPrev) { _prevX = x; _prevVx = 0; _hasPrev = true; }
        double vx = (x - _prevX) / dt;
        double ax = Math.Clamp((vx - _prevVx) / dt, -6000, 6000);
        _prevX = x;
        _prevVx = vx;

        double w0sq = Pend.W0 * Pend.W0;
        _calm = swingAmp <= 0;
        Pend.Zeta = _calm ? 0.85 : 0.09;
        double drive = _calm ? 0 : w0sq * swingAmp * (Wind.Swing(t, Phase) + 0.35) - ax / 170.0;
        if (_hover && !_calm) drive += w0sq * 0.03 * Math.Sin(t * 5.5);
        Pend.Step(dt, drive);

        DropY.Step(dt, 140, Spring.Damping(140, 0.32));
        Hover.Step(dt, 260, Spring.Damping(260, 0.6));
        Fade.Step(dt, 60, Spring.Damping(60, 1.0));

        if (!Landed && DropY.Value > -6)
        {
            Landed = true;
            LandedOnRope?.Invoke(this);
        }

        double angle = (Pend.Theta + Math.Atan(slope) * 0.75) * 180 / Math.PI;
        Canvas.SetLeft(this, x - CardWidth / 2);
        Canvas.SetTop(this, ropeY - PegGrip + DropY.Value);
        _rot.Angle = angle;
        _scale.ScaleX = _scale.ScaleY = Hover.Value;
        Opacity = Math.Clamp(Fade.Value, 0, 1) * alpha;
    }

    public void ResetMotion() => _hasPrev = false;
}
