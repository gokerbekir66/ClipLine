using System;
using System.IO;
using System.Windows.Media.Imaging;
using SD = System.Drawing;
using D2 = System.Drawing.Drawing2D;

namespace ClipLine.Core;

/// <summary>
/// The ClipLine logo: crimson→orange squircle, glowing rope, golden clothes-peg holding a glassy UI card.
/// Drawn in a 100×100 design space. If a file named "logo.png" sits next to the exe it is used instead.
/// Run "ClipLine.exe --export-icon &lt;dir&gt;" to write AppIcon-1024.png and ClipLine.ico.
/// </summary>
public static class IconFactory
{
    private static string CustomLogo => Path.Combine(AppContext.BaseDirectory, "logo.png");

    public static SD.Bitmap Render(int size)
    {
        var bmp = new SD.Bitmap(size, size, SD.Imaging.PixelFormat.Format32bppArgb);
        using var g = SD.Graphics.FromImage(bmp);
        g.SmoothingMode = D2.SmoothingMode.AntiAlias;
        g.InterpolationMode = D2.InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = D2.PixelOffsetMode.HighQuality;
        g.Clear(SD.Color.Transparent);

        if (File.Exists(CustomLogo))
        {
            try
            {
                using var img = SD.Image.FromFile(CustomLogo);
                g.DrawImage(img, 0, 0, size, size);
                return bmp;
            }
            catch { /* fall back to the vector logo */ }
        }

        g.ScaleTransform(size / 100f, size / 100f);
        Draw(g, size <= 32);
        return bmp;
    }

    private static SD.Color C(int a, int r, int g, int b) => SD.Color.FromArgb(a, r, g, b);

    private static void Draw(SD.Graphics g, bool small)
    {
        // ---- squircle background -----------------------------------------
        var bgRect = new SD.RectangleF(3, 3, 94, 94);
        using (var path = RoundRect(bgRect, 23))
        {
            using (var bg = new D2.LinearGradientBrush(new SD.PointF(10, 5), new SD.PointF(90, 97), C(255, 176, 18, 46), C(255, 243, 138, 26)))
            {
                bg.InterpolationColors = new D2.ColorBlend
                {
                    Colors = new[] { C(255, 168, 16, 44), C(255, 205, 40, 40), C(255, 232, 92, 30), C(255, 247, 150, 30) },
                    Positions = new[] { 0f, 0.4f, 0.75f, 1f }
                };
                g.FillPath(bg, path);
            }
            // soft top-right glow
            using (var glowPath = new D2.GraphicsPath())
            {
                glowPath.AddEllipse(30, -25, 90, 80);
                using var glow = new D2.PathGradientBrush(glowPath) { CenterColor = C(70, 255, 120, 90), SurroundColors = new[] { C(0, 255, 120, 90) } };
                var clip = g.Clip;
                g.SetClip(path);
                g.FillPath(glow, glowPath);
                g.Clip = clip;
            }
            using var rim = new SD.Pen(C(110, 255, 170, 110), small ? 2.5f : 1.4f);
            g.DrawPath(rim, path);
        }

        // ---- glowing rope ---------------------------------------------------
        var rope = new[] { new SD.PointF(3, 50), new SD.PointF(30, 58), new SD.PointF(70, 55), new SD.PointF(97, 44) };
        using (var glowPen = new SD.Pen(C(70, 255, 190, 110), small ? 6f : 4.5f))
            g.DrawBezier(glowPen, rope[0], rope[1], rope[2], rope[3]);
        using (var ropePen = new SD.Pen(C(255, 255, 214, 150), small ? 3f : 1.6f))
            g.DrawBezier(ropePen, rope[0], rope[1], rope[2], rope[3]);

        // ---- hanging glass card (behind the peg's jaw) -----------------------
        var state = g.Save();
        g.TranslateTransform(45, 69);
        g.ScaleTransform(1.18f, 1.18f);
        g.RotateTransform(14);
        var card = new SD.RectangleF(-17, -11, 34, 23);
        using (var shadow = RoundRect(new SD.RectangleF(card.X + 1.5f, card.Y + 3, card.Width, card.Height), 3.5f))
        using (var sb = new SD.SolidBrush(C(70, 90, 10, 10)))
            g.FillPath(sb, shadow);
        using (var cp = RoundRect(card, 3.5f))
        {
            using (var glass = new D2.LinearGradientBrush(card, C(235, 255, 246, 240), C(225, 255, 214, 200), 90f))
                g.FillPath(glass, cp);
            using var edge = new SD.Pen(C(200, 255, 255, 255), small ? 1.6f : 0.8f);
            g.DrawPath(edge, cp);
        }
        if (!small)
        {
            // title bar dots
            using (var r = new SD.SolidBrush(C(255, 235, 80, 70))) g.FillEllipse(r, -14.5f, -8.8f, 2.6f, 2.6f);
            using (var o = new SD.SolidBrush(C(255, 245, 160, 60))) g.FillEllipse(o, -11f, -8.8f, 2.6f, 2.6f);
            using (var y = new SD.SolidBrush(C(255, 250, 205, 90))) g.FillEllipse(y, -7.5f, -8.8f, 2.6f, 2.6f);
            // content blocks
            using (var b1 = new SD.SolidBrush(C(255, 248, 168, 80))) FillRound(g, b1, new SD.RectangleF(-14, -4.5f, 9, 7), 1.5f);
            using (var b2 = new SD.SolidBrush(C(255, 250, 200, 170))) FillRound(g, b2, new SD.RectangleF(-3.5f, -4.5f, 16, 2.4f), 1.2f);
            using (var b3 = new SD.SolidBrush(C(255, 250, 200, 170))) FillRound(g, b3, new SD.RectangleF(-3.5f, -0.8f, 11, 2.4f), 1.2f);
            using (var b4 = new SD.SolidBrush(C(255, 222, 66, 60))) FillRound(g, b4, new SD.RectangleF(-14, 4, 12, 5), 1.5f);
            using (var b5 = new SD.SolidBrush(C(255, 245, 140, 60))) FillRound(g, b5, new SD.RectangleF(0, 4, 6, 5), 1.5f);
            using (var b6 = new SD.SolidBrush(C(255, 214, 50, 58))) FillRound(g, b6, new SD.RectangleF(7.5f, 1.8f, 6.5f, 7.2f), 1.5f);
        }
        else
        {
            using var b = new SD.SolidBrush(C(255, 235, 90, 60));
            g.FillRectangle(b, -12, -5, 24, 12);
        }
        g.Restore(state);

        // ---- golden clothes peg (tilted, jaws open at the top) -------------
        state = g.Save();
        g.TranslateTransform(54, 49);
        g.ScaleTransform(0.66f, 0.66f);
        g.RotateTransform(32);
        DrawPegHalf(g, -1, small);
        DrawPegHalf(g, +1, small);
        // metal spring
        using (var spring = new SD.Pen(C(255, 120, 60, 25), small ? 2.4f : 1.4f))
        {
            g.DrawEllipse(spring, -3.2f, -6f, 6.4f, 6.4f);
            if (!small) g.DrawLine(spring, 0f, -3f, 4f, -9f);
        }
        g.Restore(state);
    }

    /// <summary>One prong of the peg in local coords (long axis = y, jaw tips at y≈+26, open ends at y≈−34).</summary>
    private static void DrawPegHalf(SD.Graphics g, int side, bool small)
    {
        var st = g.Save();
        g.RotateTransform(side * 3.5f, D2.MatrixOrder.Prepend);
        var r = new SD.RectangleF(side < 0 ? -11.5f : 0.3f, -33, 11.2f, 58);
        using (var p = RoundRect(r, 4))
        {
            using (var wood = new D2.LinearGradientBrush(new SD.PointF(0, -33), new SD.PointF(0, 25), C(255, 255, 214, 120), C(255, 200, 50, 50)))
            {
                wood.InterpolationColors = new D2.ColorBlend
                {
                    Colors = side < 0
                        ? new[] { C(255, 255, 222, 135), C(255, 240, 175, 75), C(255, 214, 92, 52), C(255, 176, 34, 44) }
                        : new[] { C(255, 236, 190, 100), C(255, 214, 140, 55), C(255, 188, 70, 45), C(255, 150, 24, 40) },
                    Positions = new[] { 0f, 0.45f, 0.75f, 1f }
                };
                g.FillPath(wood, p);
            }
            using var hl = new SD.Pen(C(side < 0 ? 170 : 90, 255, 240, 200), small ? 1.4f : 0.8f);
            g.DrawPath(hl, p);
        }
        g.Restore(st);
    }

    private static void FillRound(SD.Graphics g, SD.Brush b, SD.RectangleF r, float rad)
    {
        using var p = RoundRect(r, rad);
        g.FillPath(b, p);
    }

    private static D2.GraphicsPath RoundRect(SD.RectangleF r, float rad)
    {
        var p = new D2.GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // ------------------------------------------------------------------ outputs

    public static SD.Icon Create(int size)
    {
        using var bmp = Render(size);
        return SD.Icon.FromHandle(bmp.GetHicon());
    }

    public static BitmapSource CreateImageSource(int size)
    {
        using var bmp = Render(size);
        using var ms = new MemoryStream();
        bmp.Save(ms, SD.Imaging.ImageFormat.Png);
        ms.Position = 0;
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.StreamSource = ms;
        bi.EndInit();
        bi.Freeze();
        return bi;
    }

    /// <summary>Writes AppIcon-1024.png and a multi-size ClipLine.ico (PNG-compressed entries).</summary>
    public static void Export(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var big = Render(1024)) big.Save(Path.Combine(dir, "AppIcon-1024.png"), SD.Imaging.ImageFormat.Png);

        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        var pngs = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
        {
            using var b = Render(sizes[i]);
            using var ms = new MemoryStream();
            b.Save(ms, SD.Imaging.ImageFormat.Png);
            pngs[i] = ms.ToArray();
        }
        using var fs = File.Create(Path.Combine(dir, "ClipLine.ico"));
        using var w = new BinaryWriter(fs);
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((short)1); w.Write((short)32);
            w.Write(pngs[i].Length);
            w.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var p in pngs) w.Write(p);
    }
}
