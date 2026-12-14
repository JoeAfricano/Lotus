using Lotus.Core.Brand;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Lotus.App.Controls;

// Opening intro drawn with shapes and storyboards (no video file): two rings of petals open from a closed bud, a gold
// halo pulses, sparks rise and the name appears, then everything fades into the app. The short version runs the same
// scene faster. Lotus loads behind it; once closed, the shapes are removed and nothing keeps running.
public sealed partial class IntroView : UserControl
{
    private Storyboard? story;
    private DispatcherTimer? limit;
    private bool closing;
    private double speed = 1; // scene times below are divided by this (see Play)
    public event EventHandler? Finished;

    public IntroView()
    {
        InitializeComponent();
        var esc = new KeyboardAccelerator { Key = Windows.System.VirtualKey.Escape };
        esc.Invoked += (_, e) => { e.Handled = true; Close(); };
        KeyboardAccelerators.Add(esc);
    }

    public void Play(IntroKind kind, string skipHint, double volume)
    {
        if (kind == IntroKind.None) return;
        try
        {
            speed = kind == IntroKind.Full ? 1.55 : 3.3; // about 3 s full, 1.4 s short
            Visibility = Visibility.Visible; Opacity = 1; SkipHint.Text = skipHint;
            Title.Foreground = (Brush)Application.Current.Resources["BrandGoldGradientBrush"];
            story = new Storyboard();
            BuildFlower(story);
            BuildSparks(story);
            Anim(story, Glow, "Opacity", 0, 1, 0, 1.2);
            Anim(story, GlowTransform, "ScaleX", 0.7, 1.05, 0, 4.8, Soft()); Anim(story, GlowTransform, "ScaleY", 0.7, 1.05, 0, 4.8, Soft());
            Anim(story, FlowerTransform, "ScaleX", 0.94, 1, 0, 3.2, Soft()); Anim(story, FlowerTransform, "ScaleY", 0.94, 1, 0, 3.2, Soft());
            Anim(story, Title, "Opacity", 0, 1, 1.7, 0.7); Anim(story, TitleShift, "Y", 18, 0, 1.7, 0.8, Spring());
            Anim(story, Tagline, "Opacity", 0, 1, 2.3, 0.7);
            Anim(story, SkipHint, "Opacity", 0, 1, 0.6, 0.4);
            story.Begin();
            if (volume > 0) UiSound.Play(UiSound.Cue.Welcome);
            Focus(FocusState.Programmatic);
            limit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.6 / speed) };
            limit.Tick += (_, _) => Close(); limit.Start();
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Intro not played"); Close(); }
    }

    // The Lotus mark itself (Controls\LotusMark.cs, the same flower as the icon, the sidebar and Modo Lotus) unfolds from
    // the back to the front: the outer pair, then the inner pair open outward with a little spring, the front petal grows
    // up from its base, then its light, the gold core and the sparks; a gold halo rings out once the bloom is complete.
    private void BuildFlower(Storyboard sb)
    {
        const double size = 260;
        var canvas = new Canvas { Width = 64, Height = 64 };
        T Add<T>(T element, double cx = 32, double cy = 48) where T : UIElement
        {
            element.Opacity = 0; element.RenderTransform = new CompositeTransform { CenterX = cx, CenterY = cy };
            canvas.Children.Add(element); return element;
        }
        var ground = Add(LotusMark.Layer(LotusMark.Ground, "LotusMarkGround"));
        var petals = new[]
        {
            (Path: Add(LotusMark.Petal(LotusMark.BackLeft, "LotusMarkBack", true, 1.3), 31, 50), Angle: 46.0, At: 0.25),
            (Path: Add(LotusMark.Petal(LotusMark.BackRight, "LotusMarkBack", true, 1.3), 33, 50), Angle: -46.0, At: 0.25),
            (Path: Add(LotusMark.Petal(LotusMark.MidLeft, "LotusMarkMid", false, 1.3), 30, 48), Angle: 28.0, At: 0.55),
            (Path: Add(LotusMark.Petal(LotusMark.MidRight, "LotusMarkMid", false, 1.3), 34, 48), Angle: -28.0, At: 0.55),
        };
        var front = Add(LotusMark.Petal(LotusMark.Front, "LotusMarkFront", false, 1.3));
        var light = Add(LotusMark.Layer(LotusMark.Light, "LotusMarkLight"));
        var core = Add(LotusMark.Layer(LotusMark.Core, "LotusMarkCore"));
        var glint = Add(LotusMark.CoreGlint());
        var sparks = Add(LotusMark.Layer(LotusMark.Sparks, "LotusMarkRim"));
        Anim(sb, ground, "Opacity", 0, 1, 0.25, 0.8);
        foreach (var (path, angle, at) in petals)
        {
            var tf = (CompositeTransform)path.RenderTransform;
            Anim(sb, path, "Opacity", 0, 1, at, 0.35);
            Anim(sb, tf, "Rotation", angle, 0, at, 1.1, Spring());
            Anim(sb, tf, "ScaleX", 0.6, 1, at, 1.0); Anim(sb, tf, "ScaleY", 0.6, 1, at, 1.0);
        }
        var ft = (CompositeTransform)front.RenderTransform;
        Anim(sb, front, "Opacity", 0, 1, 0.85, 0.35);
        Anim(sb, ft, "ScaleY", 0.15, 1, 0.85, 1.0, Spring()); Anim(sb, ft, "ScaleX", 0.55, 1, 0.85, 1.0, Spring());
        Anim(sb, light, "Opacity", 0, 1, 1.3, 0.45);
        Anim(sb, core, "Opacity", 0, 1, 1.25, 0.45);
        Anim(sb, glint, "Opacity", 0, 0.7, 1.5, 0.4);
        Anim(sb, sparks, "Opacity", 0, 1, 1.45, 0.45);
        var mark = new Viewbox { Width = size, Height = size, Child = canvas };
        Place(mark, size); Flower.Children.Add(mark);

        var halo = new Ellipse { Width = 300, Height = 300, Stroke = Gradient("#F5D7C4", "#8F5E16"), StrokeThickness = 1.5, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new CompositeTransform() };
        Place(halo, 300); Flower.Children.Insert(0, halo);
        Anim(sb, halo, "Opacity", 0.9, 0, 1.45, 1.3);
        Anim(sb, halo.RenderTransform, "ScaleX", 0.4, 1.35, 1.45, 1.3, Soft()); Anim(sb, halo.RenderTransform, "ScaleY", 0.4, 1.35, 1.45, 1.3, Soft());
    }
    // Small gold and rose sparks that drift up around the flower (fixed seed: the same scene every time).
    private void BuildSparks(Storyboard sb)
    {
        var random = new Random(7);
        for (var i = 0; i < 22; i++)
        {
            var size = 2.5 + random.NextDouble() * 3.5;
            var spark = new Ellipse { Width = size, Height = size, Fill = new SolidColorBrush(i % 3 == 0 ? Windows.UI.Color.FromArgb(255, 240, 122, 156) : Windows.UI.Color.FromArgb(255, 245, 215, 196)), Opacity = 0 };
            var shift = new TranslateTransform(); spark.RenderTransform = shift;
            var x = (random.NextDouble() - 0.5) * 760; var y = (random.NextDouble() - 0.3) * 420;
            Canvas.SetLeft(spark, x); Canvas.SetTop(spark, y);
            Sparks.Children.Add(spark);
            var at = 0.4 + random.NextDouble() * 2.2; var life = 1.6 + random.NextDouble() * 1.4;
            Anim(sb, shift, "Y", 0, -60 - random.NextDouble() * 70, at, life, Soft());
            // One animation per property: fade in, hold, fade out.
            var glow = new DoubleAnimationUsingKeyFrames { BeginTime = Time(at / speed) };
            foreach (var (t, v) in new[] { (0.0, 0.0), (life * 0.3, 0.9), (life * 0.55, 0.9), (life, 0.0) })
                glow.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(Time(t / speed)), Value = v });
            Storyboard.SetTarget(glow, spark); Storyboard.SetTargetProperty(glow, "Opacity"); sb.Children.Add(glow);
        }
    }

    private static void Place(FrameworkElement element, double size) { Canvas.SetLeft(element, -size / 2); Canvas.SetTop(element, -size / 2); }

    private void OnSkip(object sender, TappedRoutedEventArgs e) { e.Handled = true; Close(); }

    private void Close()
    {
        if (closing || Visibility == Visibility.Collapsed) return;
        closing = true; limit?.Stop();
        var fade = new Storyboard();
        Add(fade, this, "Opacity", Opacity, 0, 0, 0.4, Soft());
        Add(fade, FlowerTransform, "ScaleX", 1, 1.08, 0, 0.4, Soft()); Add(fade, FlowerTransform, "ScaleY", 1, 1.08, 0, 0.4, Soft());
        fade.Completed += (_, _) =>
        {
            Visibility = Visibility.Collapsed;
            story?.Stop(); story = null;
            Flower.Children.Clear(); Sparks.Children.Clear();
            Finished?.Invoke(this, EventArgs.Empty);
        };
        fade.Begin();
    }

    // Scene times are written for the full intro; the short one divides them by its speed.
    private void Anim(Storyboard sb, DependencyObject target, string property, double from, double to, double at, double duration, EasingFunctionBase? ease = null)
        => Add(sb, target, property, from, to, at / speed, duration / speed, ease);
    private static void Add(Storyboard sb, DependencyObject target, string property, double from, double to, double at, double duration, EasingFunctionBase? ease = null)
    {
        var a = new DoubleAnimation { From = from, To = to, BeginTime = Time(at), Duration = new Duration(Time(duration)), EasingFunction = ease ?? new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(a, target); Storyboard.SetTargetProperty(a, property); sb.Children.Add(a);
    }
    private static TimeSpan Time(double seconds) => TimeSpan.FromSeconds(seconds);
    private static EasingFunctionBase Spring() => new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut };
    private static EasingFunctionBase Soft() => new SineEase { EasingMode = EasingMode.EaseInOut };
    private static LinearGradientBrush Gradient(string from, string to) => new()
    {
        StartPoint = new Point(0, 0), EndPoint = new Point(1, 1),
        GradientStops = { new GradientStop { Color = Hex(from), Offset = 0 }, new GradientStop { Color = Hex(to), Offset = 1 } },
    };
    private static Windows.UI.Color Hex(string hex)
    {
        hex = hex.TrimStart('#');
        return Windows.UI.Color.FromArgb(255, Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16));
    }
}
