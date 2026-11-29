using Lotus.Core.Games;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Lotus.App.Controls;

// Premium art behind the mode cards and the large panel (José, 29/11/2026: "assim como os temas personalizados que têm
// background"). Lotus's own line drawings, no maker's design or logo, in the colors of the theme the player uses:
// Modo PC = a horizon at full speed (sun, perspective floor, light streaks); Modo Console = steady rings, a controller
// and a row of identical frames; Personalizado = a tuning dial and three sliders on a dotted grid. Drawn once in a
// 480 × 300 box and scaled to the card; nothing animates (rule 3: light).
public sealed partial class GameTunePanel
{
    private const double ArtW = 480, ArtH = 300;

    // compact: the card version (Personalizado keeps only the dial there, so the sliders do not run through its rows).
    private static FrameworkElement ModeArt(string mode, Color surface, double opacity, bool compact = false, VerticalAlignment vertical = VerticalAlignment.Center)
    {
        var rose = A(C("RoseBrush"), 255); var gold = A(C("GoldBrush"), 255); var main = A(C("MainTextBrush"), 255);
        var c = new Canvas { Width = ArtW, Height = ArtH };
        switch (mode)
        {
            case PlayModes.Pc: Horizon(c, rose, gold, main, surface); break;
            case PlayModes.Console: Rhythm(c, rose, gold, main, surface, compact); break;
            default: Studio(c, rose, gold, main, surface, compact); break;
        }
        // The art never sizes the card: a Canvas host asks for no space, and the drawing is fitted to whatever size the
        // card ends up with.
        // Uniform: the whole drawing is always visible (it fades out on its own before its edges), never cut by the card.
        var box = new Viewbox { Child = c, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = vertical };
        var host = new Canvas { Opacity = opacity, IsHitTestVisible = false };
        host.Children.Add(box);
        host.SizeChanged += (_, e) =>
        {
            // Fitted inside the host, against its right edge (middle, or bottom when asked).
            var scale = Math.Min(e.NewSize.Width / ArtW, e.NewSize.Height / ArtH);
            box.Width = ArtW * scale; box.Height = ArtH * scale;
            Canvas.SetLeft(box, e.NewSize.Width - box.Width);
            Canvas.SetTop(box, vertical == VerticalAlignment.Bottom ? e.NewSize.Height - box.Height : (e.NewSize.Height - box.Height) / 2);
            host.Clip = new RectangleGeometry { Rect = new(0, 0, e.NewSize.Width, e.NewSize.Height) };
        };
        return host;
    }

    // Keeps the text readable: the card color over the left side of the art, fading to nothing on the right.
    private static Rectangle ArtFade(Color surface) => new()
    {
        IsHitTestVisible = false,
        Fill = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 0),
            GradientStops = { new GradientStop { Color = A(surface, 0xF2), Offset = 0 }, new GradientStop { Color = A(surface, 0xC8), Offset = 0.45 }, new GradientStop { Color = A(surface, 0), Offset = 0.92 } } },
    };
    private static Brush Solid(Color c, byte a) => new SolidColorBrush(A(c, a));
    private static LinearGradientBrush Lg(double x1, double y1, double x2, double y2, params (Color C, byte A, double At)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new(x1, y1), EndPoint = new(x2, y2) };
        foreach (var s in stops) b.GradientStops.Add(new GradientStop { Color = A(s.C, s.A), Offset = s.At });
        return b;
    }
    private static RadialGradientBrush Rg(Color c, byte inner) => new() { GradientStops = { new GradientStop { Color = A(c, inner), Offset = 0 }, new GradientStop { Color = A(c, 0), Offset = 1 } } };
    private static T Put<T>(Canvas c, T e, double x, double y) where T : UIElement { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); return e; }
    private static void Line(Canvas c, double x1, double y1, double x2, double y2, Brush stroke, double thickness, bool round = false) =>
        c.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = stroke, StrokeThickness = thickness,
            StrokeStartLineCap = round ? PenLineCap.Round : PenLineCap.Flat, StrokeEndLineCap = round ? PenLineCap.Round : PenLineCap.Flat });
    private static void Disc(Canvas c, double cx, double cy, double r, Brush fill, Brush? stroke = null, double thickness = 1) =>
        Put(c, new Ellipse { Width = r * 2, Height = r * 2, Fill = fill, Stroke = stroke, StrokeThickness = thickness }, cx - r, cy - r);
    private static Geometry Geo(string data, Transform? transform = null)
    {
        var g = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), data);
        if (transform is not null) g.Transform = transform;
        return g;
    }
    private static void Sparkle(Canvas c, double x, double y, double scale, Brush fill) =>
        c.Children.Add(new Path { Fill = fill, Data = Geo("M0,-9 L1.8,-1.8 L9,0 L1.8,1.8 L0,9 L-1.8,1.8 L-9,0 L-1.8,-1.8 Z",
            new TransformGroup { Children = { new ScaleTransform { ScaleX = scale, ScaleY = scale }, new TranslateTransform { X = x, Y = y } } }) });

    // Modo PC: a sun on the horizon, cut by bands, over a perspective floor, with light streaks in the sky. Everything
    // fades out before the edges of the box, so the drawing never ends in a straight cut.
    private static void Horizon(Canvas c, Color rose, Color gold, Color main, Color surface)
    {
        const double hx = 300, hy = 170, sunY = 128, sunR = 70, bottom = 286;
        Disc(c, hx, sunY, 120, Rg(rose, 0x55));
        var rnd = new Random(5);
        for (var i = 0; i < 30; i++)
        {
            var x = 140 + rnd.NextDouble() * 320; var y = 14 + rnd.NextDouble() * 136; var r = 0.5 + rnd.NextDouble();
            var d = Math.Min(1, Math.Abs(x - hx) / 180);
            Disc(c, x, y, r, Solid(main, (byte)(rnd.Next(0x40, 0x90) * (1 - d * 0.6))));
        }
        Put(c, new Ellipse { Width = 420, Height = 140, Fill = Rg(rose, 0x34) }, hx - 210, hy + 10 - 70);
        var sun = new Ellipse { Width = sunR * 2, Height = sunR * 2, Fill = Lg(0, 0, 0, 1, (gold, 255, 0), (Mix(gold, rose, 0.5), 255, 0.55), (rose, 255, 1)),
            Clip = new RectangleGeometry { Rect = new(0, 0, sunR * 2, hy - (sunY - sunR)) } };
        Put(c, sun, hx - sunR, sunY - sunR);
        // Bands across the lower half of the sun, each as wide as the sun at that height.
        for (var i = 0; i < 6; i++)
        {
            var y = hy - 62 + i * 11; var h = 1.6 + i * 1.2; var dy = y + h / 2 - sunY;
            if (Math.Abs(dy) >= sunR) continue;
            var half = Math.Sqrt(sunR * sunR - dy * dy) + 1;
            Put(c, new Rectangle { Width = half * 2, Height = h, Fill = new SolidColorBrush(surface) }, hx - half, y);
        }
        Put(c, new Ellipse { Width = 180, Height = 36, Fill = Rg(gold, 0x44) }, hx - 90, hy + 6 - 18);
        // Floor: lines to the vanishing point (fainter toward the sides) and rows that get wider and brighter closer to us.
        for (var bx = 30; bx <= 470; bx += 30)
        {
            var d = Math.Abs(bx - hx) / 270;
            Line(c, hx + (bx - hx) * (4 / (bottom - hy)), hy + 4, bx, bottom, Solid(rose, (byte)(0x80 * (1 - d * 0.75))), 1);
        }
        for (var k = 1; k <= 9; k++)
        {
            var y = hy + (bottom - hy) * Math.Pow(k / 9.0, 2.1); var w = 70 + (y - hy) / (bottom - hy) * 400;
            Line(c, hx - w / 2, y, hx + w / 2, y, Lg(0, 0, 1, 0, (rose, 0, 0), (rose, (byte)(0x20 + k * 0x0C), 0.5), (rose, 0, 1)), 0.8 + k * 0.08);
        }
        Line(c, 40, hy, 460, hy, Lg(0, 0, 1, 0, (gold, 0, 0), (gold, 0xE0, 0.5), (gold, 0, 1)), 1.6);
        rnd = new Random(11);
        for (var i = 0; i < 12; i++)
        {
            var y = 28 + rnd.NextDouble() * 122; var end = 260 + rnd.NextDouble() * 190; var length = 40 + rnd.NextDouble() * 80;
            Line(c, end - length, y, end, y, Lg(0, 0, 1, 0, (gold, 0, 0), (gold, 0xB0, 1)), 0.8 + rnd.NextDouble() * 1.2, round: true);
        }
        Sparkle(c, 432, 56, 0.7, Solid(gold, 0xE0));
    }

    // Modo Console: rings that spread evenly from a controller, and a row of identical frames on one line.
    private static void Rhythm(Canvas c, Color rose, Color gold, Color main, Color surface, bool compact)
    {
        const double cx = 300, cy = 140;
        for (int i = 0, r = 48; r < 140; i++, r += 16)
            Disc(c, cx, cy, r, null!, Solid(i % 2 == 1 ? gold : rose, (byte)Math.Max(0x14, 0x70 - i * 12)), i % 3 == 0 ? 1.6 : 1);
        Disc(c, cx, cy - 12, 100, Rg(rose, 0x30));
        const double s = 0.7, tx = cx - 120 * s, ty = cy - 12 - 95 * s;
        var place = new TransformGroup { Children = { new ScaleTransform { ScaleX = s, ScaleY = s }, new TranslateTransform { X = tx, Y = ty } } };
        c.Children.Add(new Path { Fill = Solid(surface, 0xD0), Stroke = Lg(0, 0, 1, 1, (rose, 255, 0), (gold, 255, 1)), StrokeThickness = 3.2, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Data = Geo("M58,40 C34,40 18,62 14,96 C10,130 22,150 42,150 C58,150 66,128 80,116 L160,116 C174,128 182,150 198,150 C218,150 230,130 226,96 C222,62 206,40 182,40 Z M54,70 L54,98 M40,84 L68,84 M100,64 L140,64", place) });
        foreach (var (x, y, r) in new (double, double, double)[] { (176, 66, 7), (192, 82, 7), (160, 82, 7), (176, 98, 7), (96, 92, 9), (144, 92, 9) })
            Disc(c, tx + x * s, ty + y * s, r * s, null!, Solid(gold, 0xE0), 2.1);
        const int n = 13; var x0 = cx - (n * 21 - 11) / 2.0;
        for (var i = 0; i < n; i++)
        {
            var x = x0 + i * 21; var d = Math.Abs(i - (n - 1) / 2.0) / ((n - 1) / 2.0);
            Put(c, new Rectangle { Width = 10, Height = 38, RadiusX = 3, RadiusY = 3, Fill = Lg(0, 0, 0, 1, (Mix(rose, gold, 0.35), (byte)(0xC8 * (1 - d * 0.55)), 0), (rose, 0x28, 1)) }, x, 222);
            Put(c, new Rectangle { Width = 10, Height = 12, RadiusX = 3, RadiusY = 3, Fill = Lg(0, 0, 0, 1, (rose, 0x28, 0), (rose, 0, 1)) }, x, 264);
        }
        c.Children.Add(new Line { X1 = x0 - 14, Y1 = 222, X2 = x0 + n * 21 + 3, Y2 = 222, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 4 },
            Stroke = Lg(0, 0, 1, 0, (gold, 0, 0), (gold, 0x90, 0.5), (gold, 0, 1)) });
        Line(c, x0 - 30, 262, x0 + n * 21 + 19, 262, Lg(0, 0, 1, 0, (gold, 0, 0), (gold, 0xB0, 0.5), (gold, 0, 1)), 1.2);
        if (compact) return; // on the cards the sparkles would touch the rate and the text
        Sparkle(c, 436, 44, 1, Solid(gold, 0xF0));
        Sparkle(c, 168, 56, 0.6, Solid(rose, 0xD0));
    }

    // Personalizado: a dial with its scale and, in the large panel, three sliders at their own values, on a dotted
    // grid that fades out around them.
    private static void Studio(Canvas c, Color rose, Color gold, Color main, Color surface, bool compact)
    {
        double cx = 300, cy = compact ? 150 : 100, R = compact ? 70 : 60; const int value = 36;
        for (var x = 140; x <= 460; x += 16)
            for (var y = 14; y <= 290; y += 16)
            {
                var d = Math.Sqrt((x - cx) * (x - cx) + (y - 150) * (y - 150) * 1.69) / 190;
                if (d < 1) Disc(c, x, y, 0.9, Solid(main, (byte)(0x30 * (1 - d))));
            }
        Disc(c, cx, cy, R + 20, Rg(rose, 0x40));
        Disc(c, cx, cy, R, Solid(surface, 0xC0), Solid(gold, 0x60), 1.2);
        for (var i = 0; i < 55; i++)
        {
            var a = (135 + i * 5) * Math.PI / 180; var major = i % 9 == 0; var r1 = R - 6; var r0 = r1 - (major ? 10 : 5);
            Line(c, cx + r0 * Math.Cos(a), cy + r0 * Math.Sin(a), cx + r1 * Math.Cos(a), cy + r1 * Math.Sin(a), i <= value ? Solid(rose, 0xE0) : Solid(main, 0x40), major ? 1.6 : 1);
        }
        double a0 = 135 * Math.PI / 180, a1 = (135 + value * 5) * Math.PI / 180, ar = R - 22;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        c.Children.Add(new Path { Stroke = Lg(0, 0, 1, 0, (rose, 255, 0), (gold, 255, 1)), StrokeThickness = 4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Data = Geo(string.Format(inv, "M{0:0.0},{1:0.0} A{2},{2} 0 1 1 {3:0.0},{4:0.0}", cx + ar * Math.Cos(a0), cy + ar * Math.Sin(a0), ar, cx + ar * Math.Cos(a1), cy + ar * Math.Sin(a1))) });
        Line(c, cx, cy, cx + (ar - 8) * Math.Cos(a1), cy + (ar - 8) * Math.Sin(a1), Solid(gold, 255), 2.5, round: true);
        Disc(c, cx, cy, 8, Lg(0, 0, 0, 1, (Mix(main, gold, 0.5), 255, 0), (gold, 255, 1)));
        Disc(c, cx, cy, 3, Solid(surface, 255));
        if (compact) return;
        foreach (var (y, v) in new (double, double)[] { (200, 0.72), (234, 0.38), (268, 0.86) })
        {
            const double x0 = 186, x1 = 414; var kx = x0 + (x1 - x0) * v;
            for (var k = 0; k <= 16; k++) { var tx = x0 + k * (x1 - x0) / 16; Line(c, tx, y + 9, tx, y + (k % 4 == 0 ? 14 : 12), Solid(main, 0x38), 1); }
            Line(c, x0, y, x1, y, Solid(main, 0x2C), 3, round: true);
            Line(c, x0, y, kx, y, Lg(0, 0, 1, 0, (rose, 0xC0, 0), (gold, 0xF0, 1)), 3, round: true);
            Disc(c, kx, y, 14, Rg(rose, 0x55));
            Put(c, new Rectangle { Width = 18, Height = 18, RadiusX = 6, RadiusY = 6, Stroke = Solid(rose, 0xB0), StrokeThickness = 1,
                Fill = Lg(0, 0, 0, 1, (Mix(main, gold, 0.55), 255, 0), (gold, 255, 0.6), (Mix(gold, rose, 0.5), 255, 1)) }, kx - 9, y - 9);
            Line(c, kx - 3, y - 5, kx + 3, y - 5, Solid(main, 0xC0), 1.2, round: true);
        }
    }
}
