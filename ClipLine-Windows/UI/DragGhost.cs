using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using ClipLine.Core;

namespace ClipLine.UI;

/// <summary>Click-through thumbnail that follows the cursor during an OLE drag.</summary>
public sealed class DragGhost : Window
{
    public DragGhost(BitmapSource? thumb)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        IsHitTestVisible = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        Opacity = 0.88;

        Content = new Border
        {
            Margin = new Thickness(10),
            Background = Brushes.White,
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(4),
            RenderTransform = new RotateTransform(-4),
            Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 4, Opacity = 0.4, Direction = 270 },
            Child = thumb != null
                ? new Image { Source = thumb, Width = 120, Stretch = Stretch.Uniform }
                : new TextBlock { Text = "📎", FontSize = 28, Margin = new Thickness(16) }
        };

        SourceInitialized += (_, _) =>
            Native.SetExStyle(this, Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
    }

    public void Follow()
    {
        var p = Native.CursorDip(this);
        Left = p.X + 8;
        Top = p.Y + 6;
    }
}
