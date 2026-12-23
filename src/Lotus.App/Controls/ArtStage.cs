using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Lotus.App.Controls;

// The big screen's key art: the focused game's art fills the screen behind the page and dissolves into the universe
// (a real alpha fade through a radial mask, so the stars show through the edges instead of a flat plum veil).
// Two layers cross-fade when the art changes, and the art drifts very slowly (a 30 s "Ken Burns" zoom) while motion is
// allowed. Everything runs on the compositor: no frame timer, no UI-thread work after the image is decoded.
public sealed class ArtStage : FrameworkElement
{
    private Compositor? compositor;
    private ContainerVisual? root;
    private readonly Layer[] layers = new Layer[2];
    private int front;
    private string? shown;
    private float strength = 1;
    private bool drifting;
    private int token;

    private sealed class Layer
    {
        public required SpriteVisual Visual { get; init; }
        public required CompositionSurfaceBrush Art { get; init; }
        public LoadedImageSurface? Surface { get; set; }
        public CompositionRadialGradientBrush? Mask { get; init; } // null = the picture fills the whole stage (Home)
        public float Ratio { get; set; } // width / height of the picture shown (0 = unknown)
    }

    public ArtStage()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => { Build(); if (root is not null && waiting is { } go) { waiting = null; go(); } };
        Unloaded += (_, _) => { if (!Full) Release(); }; // Home's page is kept between visits, and so is its picture: no blank hero on the way back
        SizeChanged += (_, _) => Layout();
    }

    // Full: one picture edge to edge, no radial dissolve (Home's hero, which has its own shade and fade).
    public bool Full { get; set; }
    // Above 0, the picture is decoded this small on purpose: a soft color wash behind a sharp cover.
    public double SoftPixels { get; set; }
    public event Action? Shown, Failed;
    private LoadedImageSurface? loading; // held until it answers: nothing else keeps it, and a collected surface never reports back
    private Action? waiting; // asked before the stage was on screen

    // How much of the art shows (0..1): full on Home and on a game page, a faint tint on lists.
    // How long one picture takes to cross-fade into the next (the slideshow uses a slower one).
    public int FadeMs { get; set; } = 520;

    public void SetStrength(float value, bool animate)
    {
        strength = Math.Clamp(value, 0, 1);
        if (root is null) return;
        var target = layers[front]?.Visual;
        if (target is null) return;
        Fade(target, shown is null ? 0 : strength, animate ? 420 : 0);
    }

    // Shows a picture (local file or https), or the next fallback when it cannot be loaded. Null hides the art.
    // The same picture twice does nothing.
    public void Show(string? path, bool animate, params string?[] fallbacks) =>
        Show(path, animate, fallbacks.OfType<string>().Where(f => !string.Equals(f, path, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), 0);

    private async void Show(string? path, bool animate, string[] fallbacks, int depth)
    {
        if (root is null || compositor is null) { if (Full) waiting = () => Show(path, animate, fallbacks, depth); return; }
        string? fallback = fallbacks.Length > 0 ? fallbacks[0] : null;
        string[] rest = fallbacks.Length > 1 ? fallbacks[1..] : [];
        if (string.Equals(shown, path, StringComparison.OrdinalIgnoreCase)) return;
        shown = path;
        var mine = ++token;
        var next = layers[1 - front]; var old = layers[front];
        if (path is null) { Fade(old.Visual, 0, animate ? 360 : 0); return; }
        LoadedImageSurface? surface = null;
        // Decoded at the screen's real width (never more): a wide picture keeps its sharpness and nothing is decoded too big.
        var px = Math.Max(1280, Math.Min(3840, ActualWidth * (XamlRoot?.RasterizationScale ?? 1)));
        if (SoftPixels > 0) px = SoftPixels;
        var decode = new Windows.Foundation.Size(px, px);
        try
        {
            if (path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) surface = LoadedImageSurface.StartLoadFromUri(new Uri(path), decode);
            else if (File.Exists(path))
            {
                var bytes = await File.ReadAllBytesAsync(path);
                if (mine != token) return;
                var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream(); // stays open: the surface decodes it after this returns
                using (var writer = new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0))) { writer.WriteBytes(bytes); await writer.StoreAsync(); await writer.FlushAsync(); writer.DetachStream(); }
                surface = LoadedImageSurface.StartLoadFromStream(stream, decode);
            }
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Art stage: load"); }
        if (surface is null || mine != token || root is null)
        {
            surface?.Dispose();
            if (surface is null && mine == token && root is not null)
            {
                if (fallback is not null) { shown = null; Show(fallback, animate, rest, depth + 1); }
                else GiveUp(path, old, animate);
            }
            return;
        }
        // Detached once it answers: a surface kept by this stage whose handler reaches the stage is a cycle the GC cannot see.
        Windows.Foundation.TypedEventHandler<LoadedImageSurface, LoadedImageSourceLoadCompletedEventArgs>? done = null;
        done = (s, e) =>
        {
            s.LoadCompleted -= done;
            if (ReferenceEquals(loading, s)) loading = null;
            if (mine != token || root is null) { s.Dispose(); return; }
            if (e.Status != LoadedImageSourceLoadStatus.Success)
            {
                s.Dispose();
                Serilog.Log.Debug("Art stage: {Path} did not load ({Status})", path, e.Status);
                if (fallback is not null) { shown = null; Show(fallback, animate, rest, depth + 1); }
                else GiveUp(path, old, animate);
                return;
            }
            next.Surface?.Dispose();
            next.Surface = s;
            next.Art.Surface = s;
            next.Ratio = s.DecodedSize.Height > 0 ? (float)(s.DecodedSize.Width / s.DecodedSize.Height) : 0;
            Place(next);
            next.Visual.Opacity = 0;
            root.Children.Remove(next.Visual); root.Children.InsertAtTop(next.Visual); // the new art comes in over the old
            Fade(next.Visual, strength, animate ? FadeMs : 0);
            if (Full) FadeOut(old, animate ? FadeMs : 0);
            else Fade(old.Visual, 0, animate ? FadeMs : 0);
            front = 1 - front;
            if (drifting) Drift(next.Visual);
            Shown?.Invoke();
        };
        surface.LoadCompleted += done;
        loading = surface;
    }

    // No picture of this game loaded: the previous game's art leaves (it must not stay behind another game's page), and
    // the same request may try again later (a failed path is not remembered as shown).
    private void GiveUp(string path, Layer old, bool animate)
    {
        Serilog.Log.Information("Art stage: no picture loaded for {Path}", path);
        shown = null;
        Fade(old.Visual, 0, animate ? 360 : 0);
        Failed?.Invoke();
    }

    // The picture that left is freed as soon as the new one covers it: only one stays in memory.
    private void FadeOut(Layer old, double ms)
    {
        var gone = old.Surface;
        void Free() { if (gone is not null && ReferenceEquals(old.Surface, gone)) { old.Art.Surface = null; old.Surface = null; gone.Dispose(); } }
        if (ms <= 0 || compositor is null) { Fade(old.Visual, 0, 0); Free(); return; }
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        Fade(old.Visual, 0, ms);
        batch.End();
        batch.Completed += (_, _) => Free();
    }

    public void SetDrifting(bool on)
    {
        if (drifting == on) return;
        drifting = on;
        foreach (var l in layers.Where(l => l is not null))
        {
            if (on) Drift(l.Visual);
            else { l.Visual.StopAnimation("Scale"); l.Visual.Scale = Vector3.One; }
        }
    }

    public void Release()
    {
        token++; loading = null;
        foreach (var l in layers.Where(l => l is not null)) { l.Surface?.Dispose(); l.Surface = null; l.Art.Surface = null; }
        ElementCompositionPreview.SetElementChildVisual(this, null);
        root?.Dispose(); root = null;
        layers[0] = null!; layers[1] = null!;
        shown = null;
    }

    private void Build()
    {
        if (root is not null) return;
        try
        {
            compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
            var c = compositor;
            root = c.CreateContainerVisual();
            for (var i = 0; i < 2; i++)
            {
                var art = c.CreateSurfaceBrush();
                art.Stretch = CompositionStretch.UniformToFill;
                art.HorizontalAlignmentRatio = 0.5f; art.VerticalAlignmentRatio = 0.25f; // faces and logos sit high in key art
                var v = c.CreateSpriteVisual();
                CompositionRadialGradientBrush? dissolve = null;
                if (Full) v.Brush = art;
                else
                {
                    var mask = c.CreateMaskBrush();
                    mask.Source = art;
                    mask.Mask = dissolve = Dissolve(c);
                    v.Brush = mask;
                }
                v.Opacity = 0;
                root.Children.InsertAtTop(v);
                layers[i] = new Layer { Visual = v, Art = art, Mask = dissolve };
            }
            ElementCompositionPreview.SetElementChildVisual(this, root);
            Layout();
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Art stage"); root = null; }
    }

    // Opaque around the upper right (where key art keeps the character), gone toward the left (text) and the bottom (shelf).
    private static CompositionRadialGradientBrush Dissolve(Compositor c)
    {
        var g = c.CreateRadialGradientBrush();
        g.MappingMode = CompositionMappingMode.Relative;
        g.EllipseCenter = new Vector2(0.70f, 0.26f);
        g.EllipseRadius = new Vector2(0.70f, 0.80f);
        void Stop(float at, byte alpha) => g.ColorStops.Add(c.CreateColorGradientStop(at, Color.FromArgb(alpha, 255, 255, 255)));
        Stop(0f, 255); Stop(0.42f, 245); Stop(0.62f, 170); Stop(0.80f, 70); Stop(1f, 0);
        return g;
    }

    private void Layout()
    {
        if (root is null) return;
        foreach (var l in layers.Where(l => l is not null)) Place(l);
    }

    // Wide key art (Steam's hero is about 3:1) is drawn as a band across the top at its own proportions, never stretched
    // to the screen's height: no upscaling, so it stays sharp; its lower edge dissolves into the universe. Pictures closer
    // to the screen's shape still fill it.
    private void Place(Layer l)
    {
        var w = (float)ActualWidth; var h = (float)ActualHeight;
        if (w <= 0 || h <= 0) return;
        var band = l.Mask is not null && l.Ratio > 0 && l.Ratio > w / h * 1.15f;
        var size = band ? new Vector2(w, Math.Min(h, w / l.Ratio)) : new Vector2(w, h);
        l.Visual.Size = size;
        l.Visual.CenterPoint = new Vector3(size.X * 0.7f, size.Y * 0.3f, 0);
        if (l.Mask is null) return;
        l.Mask.EllipseCenter = band ? new Vector2(0.64f, 0.30f) : new Vector2(0.70f, 0.26f);
        l.Mask.EllipseRadius = band ? new Vector2(0.78f, 0.72f) : new Vector2(0.70f, 0.80f);
    }

    private void Fade(Visual target, float to, double ms)
    {
        if (compositor is null) return;
        if (ms <= 0) { target.StopAnimation("Opacity"); target.Opacity = to; return; }
        var a = compositor.CreateScalarKeyFrameAnimation();
        a.InsertKeyFrame(1, to, compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0), new Vector2(0, 1)));
        a.Duration = TimeSpan.FromMilliseconds(ms);
        target.StartAnimation("Opacity", a);
    }

    private void Drift(Visual target)
    {
        if (compositor is null) return;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.45f, 0), new Vector2(0.55f, 1));
        var a = compositor.CreateVector3KeyFrameAnimation();
        a.InsertKeyFrame(0, Vector3.One);
        a.InsertKeyFrame(0.5f, new Vector3(1.04f, 1.04f, 1), ease); // small enough to stay sharp
        a.InsertKeyFrame(1, Vector3.One, ease);
        a.Duration = TimeSpan.FromSeconds(60);
        a.IterationBehavior = AnimationIterationBehavior.Forever;
        target.StartAnimation("Scale", a);
    }
}
