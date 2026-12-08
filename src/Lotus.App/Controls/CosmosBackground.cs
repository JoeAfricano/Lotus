using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI;

namespace Lotus.App.Controls;

// "Cosmos Lotus": the big-screen universe. Rosé and plum nebulae drifting, three layers of stars that twinkle and shift a
// little when the player moves with the controller (parallax), shooting stars now and then, and a constellation drawn
// in the shape of the lotus flower that slowly breathes. Everything is a compositor visual: no bitmaps, no frame timer,
// nothing on the UI thread. Animations run only while the big screen is open and Lotus is in front; with Reduce
// motion (or Windows animations off) the sky is still drawn, just still.
public sealed class CosmosBackground : FrameworkElement
{
    private Compositor? compositor;
    private ContainerVisual? root, nebulaLayer, constellationLayer;
    private readonly ContainerVisual?[] starLayers = new ContainerVisual?[3];
    private readonly List<(SpriteVisual Visual, Vector2 Unit, float Size)> stars = [];
    private readonly List<(SpriteVisual Visual, Vector2 Unit, Vector2 SizeUnit)> nebulae = [];
    private readonly List<(SpriteVisual Visual, Vector2 From, Vector2 To)> meteors = [];
    private readonly List<(CompositionObject Target, string Property, CompositionAnimation Animation)> running = [];
    private ShapeVisual? constellationLines;
    private readonly List<(SpriteVisual Visual, Vector2 Unit)> constellationStars = [];
    private Vector2 parallax;
    private bool animating;
    private static readonly Color Rose = Color.FromArgb(255, 0xF2, 0x7B, 0xA8), Plum = Color.FromArgb(255, 0x5B, 0x1F, 0x4A), Violet = Color.FromArgb(255, 0x4A, 0x2E, 0x8C),
        Magenta = Color.FromArgb(255, 0xD6, 0x30, 0x6F), Gold = Color.FromArgb(255, 0xF6, 0xD2, 0xBC), Deep = Color.FromArgb(255, 0x1B, 0x3A, 0x6B);

    // Lotus outline in the 64×64 brand drawing: the constellation's stars, then the lines between them (indexes).
    private static readonly Vector2[] LotusPoints =
    [
        new(32, 7), new(39, 18), new(41, 31), new(32, 48), new(23, 31), new(25, 18),          // center petal 0-5
        new(48, 17), new(50, 30), new(34, 48), new(16, 17), new(14, 30), new(30, 48),          // inner side petals 6-11
        new(62, 31), new(52, 44), new(2, 31), new(12, 44), new(32, 56),                        // outer petals 12-16
    ];
    private static readonly (int A, int B)[] LotusLines =
    [
        (0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 0),
        (3, 8), (8, 7), (7, 6), (3, 11), (11, 10), (10, 9),
        (3, 13), (13, 12), (3, 15), (15, 14), (3, 16),
    ];

    public CosmosBackground()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => Build();
        Unloaded += (_, _) => Release();
        SizeChanged += (_, _) => Layout();
    }

    // Starts or freezes the motion (the sky stays drawn either way).
    public void SetAnimating(bool on)
    {
        if (on == animating) return;
        animating = on;
        Serilog.Log.Information("Cosmos background {State}", on ? "animating" : "still");
        if (root is null) return;
        if (on) StartAnimations(); else StopAnimations();
    }

    // The controller moved the focus: the star layers slide a little the other way (nearer layers more).
    public void Nudge(float dx, float dy)
    {
        if (root is null) return;
        parallax = Vector2.Clamp(parallax - new Vector2(dx, dy) * 14, new Vector2(-60, -36), new Vector2(60, 36));
        for (var i = 0; i < starLayers.Length; i++)
            if (starLayers[i] is { } layer) layer.Offset = new Vector3(parallax * (0.35f + 0.45f * i), 0);
        if (nebulaLayer is not null) nebulaLayer.Offset = new Vector3(parallax * 0.15f, 0);
        if (constellationLayer is not null) constellationLayer.Offset = new Vector3(parallax * 0.25f, 0);
    }

    public void Release()
    {
        StopAnimations();
        ElementCompositionPreview.SetElementChildVisual(this, null);
        root?.Dispose(); root = null;
        stars.Clear(); nebulae.Clear(); meteors.Clear(); constellationStars.Clear(); running.Clear();
        animating = false;
    }

    private void Build()
    {
        if (root is not null) return;
        try
        {
            compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
            var c = compositor;
            root = c.CreateContainerVisual();
            var random = new Random(20261208); // the same sky every time

            // Nebulae: large soft radial gradients, slowly drifting and breathing.
            nebulaLayer = c.CreateContainerVisual();
            nebulaLayer.ImplicitAnimations = ParallaxEase(c);
            root.Children.InsertAtTop(nebulaLayer);
            (Color Color, Vector2 Center, Vector2 Size, float Alpha)[] clouds =
            [
                (Magenta, new(0.80f, 0.16f), new(1.10f, 0.95f), 0.50f), (Violet, new(0.16f, 0.26f), new(1.00f, 0.95f), 0.55f),
                (Plum, new(0.50f, 0.84f), new(1.50f, 0.85f), 0.75f), (Rose, new(0.86f, 0.62f), new(0.75f, 0.65f), 0.30f),
                (Deep, new(0.04f, 0.86f), new(0.85f, 0.75f), 0.50f), (Gold, new(0.64f, 0.36f), new(0.50f, 0.38f), 0.14f),
                (Rose, new(0.32f, 0.55f), new(0.55f, 0.28f), 0.16f), // a thin band of light across the sky
            ];
            foreach (var (color, center, size, alpha) in clouds)
            {
                var brush = c.CreateRadialGradientBrush();
                brush.ColorStops.Add(c.CreateColorGradientStop(0, Color.FromArgb((byte)(alpha * 255), color.R, color.G, color.B)));
                brush.ColorStops.Add(c.CreateColorGradientStop(0.55f, Color.FromArgb((byte)(alpha * 90), color.R, color.G, color.B)));
                brush.ColorStops.Add(c.CreateColorGradientStop(1, Color.FromArgb(0, color.R, color.G, color.B)));
                var v = c.CreateSpriteVisual();
                v.Brush = brush;
                nebulaLayer.Children.InsertAtTop(v);
                nebulae.Add((v, center, size));
            }

            // Stars: three depths. Far = many tiny and dim, near = few, bigger, some rosé or gold.
            var white = Dot(c, Colors.White); var pink = Dot(c, Color.FromArgb(255, 0xFF, 0xC6, 0xDC)); var gold = Dot(c, Color.FromArgb(255, 0xFF, 0xE6, 0xC4));
            int[] counts = [260, 120, 40];
            for (var layer = 0; layer < 3; layer++)
            {
                var container = starLayers[layer] = c.CreateContainerVisual();
                container.ImplicitAnimations = ParallaxEase(c);
                root.Children.InsertAtTop(container);
                for (var i = 0; i < counts[layer]; i++)
                {
                    var size = layer switch { 0 => 1.4f + (float)random.NextDouble() * 1.2f, 1 => 2.2f + (float)random.NextDouble() * 1.6f, _ => 3.4f + (float)random.NextDouble() * 2.6f };
                    var v = c.CreateSpriteVisual();
                    var pick = random.NextDouble();
                    v.Brush = layer == 0 || pick < 0.7 ? white : pick < 0.88 ? pink : gold;
                    v.Opacity = layer == 0 ? 0.35f + (float)random.NextDouble() * 0.35f : 0.6f + (float)random.NextDouble() * 0.4f;
                    v.AnchorPoint = new Vector2(0.5f);
                    container.Children.InsertAtTop(v);
                    stars.Add((v, new((float)random.NextDouble(), (float)random.NextDouble()), size * (layer == 2 ? 2.4f : 2f)));
                }
            }

            // The lotus constellation, on the right, behind the content's art.
            constellationLayer = c.CreateContainerVisual();
            constellationLayer.ImplicitAnimations = ParallaxEase(c);
            root.Children.InsertAtTop(constellationLayer);
            constellationLines = c.CreateShapeVisual();
            constellationLayer.Children.InsertAtTop(constellationLines);
            var glow = Dot(c, Color.FromArgb(255, 0xFF, 0xD9, 0xE8));
            foreach (var p in LotusPoints)
            {
                var v = c.CreateSpriteVisual();
                v.Brush = glow; v.AnchorPoint = new Vector2(0.5f); v.Opacity = 0.9f;
                constellationLayer.Children.InsertAtTop(v);
                constellationStars.Add((v, p / 64f));
            }

            // Shooting stars: a thin bright streak crossing part of the sky, now and then.
            for (var i = 0; i < 2; i++)
            {
                var streak = c.CreateLinearGradientBrush();
                streak.StartPoint = new Vector2(0, 0.5f); streak.EndPoint = new Vector2(1, 0.5f);
                streak.ColorStops.Add(c.CreateColorGradientStop(0, Color.FromArgb(0, 255, 255, 255)));
                streak.ColorStops.Add(c.CreateColorGradientStop(0.85f, Color.FromArgb(200, 255, 220, 235)));
                streak.ColorStops.Add(c.CreateColorGradientStop(1, Color.FromArgb(255, 255, 255, 255)));
                var v = c.CreateSpriteVisual();
                v.Brush = streak; v.Size = new Vector2(190, 2); v.Opacity = 0; v.AnchorPoint = new Vector2(1, 0.5f);
                v.RotationAngleInDegrees = i == 0 ? 24 : 32;
                root.Children.InsertAtTop(v);
                meteors.Add(i == 0 ? (v, new Vector2(0.30f, 0.05f), new Vector2(0.62f, 0.30f)) : (v, new Vector2(0.70f, 0.08f), new Vector2(0.95f, 0.36f)));
            }

            ElementCompositionPreview.SetElementChildVisual(this, root);
            Layout();
            if (animating) StartAnimations();
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Cosmos background unavailable"); root = null; }
    }

    private static CompositionRadialGradientBrush Dot(Compositor c, Color color)
    {
        var b = c.CreateRadialGradientBrush();
        b.ColorStops.Add(c.CreateColorGradientStop(0, color));
        b.ColorStops.Add(c.CreateColorGradientStop(0.35f, Color.FromArgb(150, color.R, color.G, color.B)));
        b.ColorStops.Add(c.CreateColorGradientStop(1, Color.FromArgb(0, color.R, color.G, color.B)));
        return b;
    }

    private static ImplicitAnimationCollection ParallaxEase(Compositor c)
    {
        var move = c.CreateVector3KeyFrameAnimation();
        move.Target = "Offset";
        move.InsertExpressionKeyFrame(1, "this.FinalValue", c.CreateCubicBezierEasingFunction(new Vector2(0.05f, 0.7f), new Vector2(0.1f, 1f)));
        move.Duration = TimeSpan.FromMilliseconds(1100);
        var set = c.CreateImplicitAnimationCollection();
        set["Offset"] = move;
        return set;
    }

    private void Layout()
    {
        if (root is null) return;
        var w = (float)Math.Max(1, ActualWidth); var h = (float)Math.Max(1, ActualHeight);
        root.Size = new Vector2(w, h);
        foreach (var (v, center, size) in nebulae)
        {
            v.Size = new Vector2(size.X * w, size.Y * h);
            v.Offset = new Vector3(center.X * w - v.Size.X / 2, center.Y * h - v.Size.Y / 2, 0);
            v.CenterPoint = new Vector3(v.Size / 2, 0);
        }
        // Stars cover a square larger than the screen: the parallax and the slow rotation never show an empty corner.
        var sky = Math.Max(w, h) * 1.5f;
        foreach (var (v, unit, size) in stars)
        {
            v.Size = new Vector2(size);
            v.Offset = new Vector3(w / 2 + (unit.X - 0.5f) * sky, h / 2 + (unit.Y - 0.5f) * sky, 0);
        }
        var span = Math.Min(h * 0.62f, w * 0.36f);
        var origin = new Vector2(w * 0.80f - span / 2, h * 0.20f);
        foreach (var (v, unit) in constellationStars) { v.Size = new Vector2(14); v.Offset = new Vector3(origin + unit * span, 0); }
        if (constellationLines is not null && compositor is not null)
        {
            constellationLines.Size = new Vector2(w, h);
            constellationLines.Shapes.Clear();
            var stroke = compositor.CreateColorBrush(Color.FromArgb(120, 0xF5, 0x8B, 0xB7));
            foreach (var (a, b) in LotusLines)
            {
                var line = compositor.CreateLineGeometry();
                line.Start = origin + LotusPoints[a] / 64f * span; line.End = origin + LotusPoints[b] / 64f * span;
                var shape = compositor.CreateSpriteShape(line);
                shape.StrokeBrush = stroke; shape.StrokeThickness = 1.1f;
                constellationLines.Shapes.Add(shape);
            }
        }
        if (animating) { StopAnimations(); StartAnimations(); } // meteor paths depend on the size
    }

    private void StartAnimations()
    {
        if (compositor is not { } c || root is null) return;
        var random = new Random(7);
        var w = (float)Math.Max(1, ActualWidth); var h = (float)Math.Max(1, ActualHeight);
        // Nebulae drift and breathe (60–90 s loops).
        foreach (var (v, _, _) in nebulae)
        {
            var drift = c.CreateVector3KeyFrameAnimation();
            var start = v.Offset; var dx = 60 + (float)random.NextDouble() * 80; var dy = 30 + (float)random.NextDouble() * 40;
            drift.InsertKeyFrame(0, start); drift.InsertKeyFrame(0.33f, start + new Vector3(dx, -dy, 0)); drift.InsertKeyFrame(0.66f, start + new Vector3(-dx * 0.6f, dy, 0)); drift.InsertKeyFrame(1, start);
            drift.Duration = TimeSpan.FromSeconds(34 + random.Next(20)); drift.IterationBehavior = AnimationIterationBehavior.Forever;
            Start(v, "Offset", drift);
            var breathe = c.CreateVector3KeyFrameAnimation();
            breathe.InsertKeyFrame(0, Vector3.One); breathe.InsertKeyFrame(0.5f, new Vector3(1.12f, 1.08f, 1)); breathe.InsertKeyFrame(1, Vector3.One);
            breathe.Duration = TimeSpan.FromSeconds(40 + random.Next(25)); breathe.IterationBehavior = AnimationIterationBehavior.Forever;
            Start(v, "Scale", breathe);
        }
        // Twinkle: about a third of the stars, each with its own rhythm.
        for (var i = 0; i < stars.Count; i += 3)
        {
            var v = stars[i].Visual; var o = v.Opacity;
            var twinkle = c.CreateScalarKeyFrameAnimation();
            twinkle.InsertKeyFrame(0, o); twinkle.InsertKeyFrame(0.5f, o * 0.08f); twinkle.InsertKeyFrame(1, o);
            twinkle.Duration = TimeSpan.FromMilliseconds(1600 + random.Next(3200)); twinkle.DelayTime = TimeSpan.FromMilliseconds(random.Next(4000));
            twinkle.IterationBehavior = AnimationIterationBehavior.Forever;
            Start(v, "Opacity", twinkle);
        }
        // The whole sky turns very slowly around the screen's center (far stars slower than near ones).
        for (var i = 0; i < starLayers.Length; i++)
        {
            if (starLayers[i] is not { } layer) continue;
            layer.CenterPoint = new Vector3(w / 2, h / 2, 0);
            var turn = c.CreateScalarKeyFrameAnimation();
            turn.InsertKeyFrame(0, 0); turn.InsertKeyFrame(1, 360, c.CreateLinearEasingFunction());
            turn.Duration = TimeSpan.FromSeconds(900 - i * 220); turn.IterationBehavior = AnimationIterationBehavior.Forever;
            Start(layer, "RotationAngleInDegrees", turn);
        }
        // The constellation breathes, one star after the other.
        for (var i = 0; i < constellationStars.Count; i++)
        {
            var pulse = c.CreateScalarKeyFrameAnimation();
            pulse.InsertKeyFrame(0, 0.45f); pulse.InsertKeyFrame(0.5f, 1f); pulse.InsertKeyFrame(1, 0.45f);
            pulse.Duration = TimeSpan.FromSeconds(5); pulse.DelayTime = TimeSpan.FromMilliseconds(i * 260); pulse.IterationBehavior = AnimationIterationBehavior.Forever;
            Start(constellationStars[i].Visual, "Opacity", pulse);
        }
        if (constellationLines is not null)
        {
            var glow = c.CreateScalarKeyFrameAnimation();
            glow.InsertKeyFrame(0, 0.55f); glow.InsertKeyFrame(0.5f, 1f); glow.InsertKeyFrame(1, 0.55f);
            glow.Duration = TimeSpan.FromSeconds(9); glow.IterationBehavior = AnimationIterationBehavior.Forever;
            Start(constellationLines, "Opacity", glow);
        }
        // Shooting stars: visible for under a second in every 11 s / 17 s cycle.
        for (var i = 0; i < meteors.Count; i++)
        {
            var (v, from, to) = meteors[i];
            var cycle = i == 0 ? 11f : 17f; var visible = 0.9f / cycle;
            var path = c.CreateVector3KeyFrameAnimation();
            path.InsertKeyFrame(0, new Vector3(from.X * w, from.Y * h, 0));
            path.InsertKeyFrame(visible, new Vector3(to.X * w, to.Y * h, 0), c.CreateCubicBezierEasingFunction(new Vector2(0.3f, 0), new Vector2(0.7f, 1)));
            path.InsertKeyFrame(1, new Vector3(to.X * w, to.Y * h, 0));
            path.Duration = TimeSpan.FromSeconds(cycle); path.DelayTime = TimeSpan.FromSeconds(i == 0 ? 3 : 9); path.IterationBehavior = AnimationIterationBehavior.Forever;
            Start(v, "Offset", path);
            var fade = c.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0, 0); fade.InsertKeyFrame(visible * 0.25f, 1); fade.InsertKeyFrame(visible, 0); fade.InsertKeyFrame(1, 0);
            fade.Duration = path.Duration; fade.DelayTime = path.DelayTime; fade.IterationBehavior = AnimationIterationBehavior.Forever;
            Start(v, "Opacity", fade);
        }
    }

    private void Start(CompositionObject target, string property, CompositionAnimation animation)
    {
        target.StartAnimation(property, animation);
        running.Add((target, property, animation));
    }

    private void StopAnimations()
    {
        foreach (var (target, property, _) in running)
        {
            try { target.StopAnimation(property); } catch (ObjectDisposedException) { }
        }
        running.Clear();
        foreach (var m in meteors) m.Visual.Opacity = 0;
    }
}
