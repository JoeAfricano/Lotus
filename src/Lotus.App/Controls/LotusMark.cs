using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Lotus.App.Controls;

// The Lotus mark, drawn from one place: the same geometry, layers and colors in the sidebar, Modo Lotus and the opening
// intro (docs\brand\lotus-mark.svg is the vector file). It follows the app icon (docs\brand\lotus-icone.png, the master
// art for the .ico, installer and README): a 64-unit square with a wide outer pair of petals, a tall side pair, the
// front petal and a small inner pair crossing in front of it, all crimson with a thin gold rim; a golden flame glows at
// the heart, a fine gold ring circles the flower and three gold sparks sit above it.
// Depth: one light from the top left. Every petal is folded along its middle (lit half, shaded half), casts a soft
// shadow on the petals behind it, and the flower rests on a faint shadow of its own.
internal static class LotusMark
{
    public const string BackLeft = "M31,44.5 C21,44.8 12,39 7.7,31 C16,29.6 25.5,34 31,44.5 Z", BackRight = "M33,44.5 C43,44.8 52,39 56.3,31 C48,29.6 38.5,34 33,44.5 Z";
    public const string MidLeft = "M31.5,44.3 C20.5,41 14.8,30 18.1,20 C27,23 32,32 31.5,44.3 Z", MidRight = "M32.5,44.3 C43.5,41 49.2,30 45.9,20 C37,23 32,32 32.5,44.3 Z";
    public const string InnerLeft = "M32,44.4 C24.5,40.5 21.6,31.5 22.9,24.2 C29.8,27.6 33,35 32,44.4 Z", InnerRight = "M32,44.4 C39.5,40.5 42.4,31.5 41.1,24.2 C34.2,27.6 31,35 32,44.4 Z";
    public const string Back = BackLeft + " " + BackRight;
    public const string Mid = MidLeft + " " + MidRight;
    public const string Inner = InnerLeft + " " + InnerRight;
    public const string Front = "M32,12.3 C39,19 41.5,30 32,44.4 C22.5,30 25,19 32,12.3 Z";
    public const string Outline = Back + " " + Mid + " " + Front + " " + Inner;
    public const string Light = "M32,15 C35.5,19.5 37,24 36,28.5 C34.5,25 33.2,20.5 32,15 Z";
    public const string Core = "M32,22.4 C32.9,25.6 34.5,28.6 34.5,31.1 C34.5,32.7 33.4,33.8 32,33.8 C30.6,33.8 29.5,32.7 29.5,31.1 C29.5,28.6 31.1,25.6 32,22.4 Z";
    public const string Glint = "M31.3,27.8 C31.6,28.5 31.6,30 31,31.2 C30.7,30.2 30.8,28.8 31.3,27.8 Z";
    public const string FlameGlow = "M24,31 A8,8 0 1,0 40,31 A8,8 0 1,0 24,31 Z";
    public const string Ring = "M11.4,31.8 A20.6,20.6 0 1,0 52.6,31.8 A20.6,20.6 0 1,0 11.4,31.8 Z";
    public const string Ground = "M16,46 C23,43.5 41,43.5 48,46 C41,48.5 23,48.5 16,46 Z";
    public const string SparkTop = "M32,6.6 L33.1,9 L32,11.4 L30.9,9 Z", SparkLeft = "M13.6,18.3 L14.3,19.8 L13.6,21.3 L12.9,19.8 Z", SparkRight = "M50.4,18.3 L51.1,19.8 L50.4,21.3 L49.7,19.8 Z";
    public const string Sparks = SparkTop + " " + SparkLeft + " " + SparkRight;
    public const double RingWidth = 0.45;

    // Each petal, back to front: its outline, its color, whether it folds across (most) or along its length (outer pair).
    // The first five keep the order of the Modo Lotus opening slots (outer, side, front); the inner pair goes last.
    public static readonly (string Data, string Fill, bool Vertical)[] Petals =
    [
        (BackLeft, "LotusMarkBack", true), (BackRight, "LotusMarkBack", true),
        (MidLeft, "LotusMarkMid", false), (MidRight, "LotusMarkMid", false),
        (Front, "LotusMarkFront", false),
        (InnerLeft, "LotusMarkInner", false), (InnerRight, "LotusMarkInner", false),
    ];

    public static Brush Resource(string key) => (Brush)Application.Current.Resources[key];

    // A Path with its own geometry (XAML geometries cannot be shared between two paths).
    public static Path Layer(string data, string? fill, string? rim = null, double rimWidth = 0, double opacity = 1) => new()
    {
        Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), data),
        Fill = fill is null ? null : Resource(fill),
        Stroke = rim is null ? null : Resource(rim),
        StrokeThickness = rimWidth,
        StrokeLineJoin = PenLineJoin.Round,
        Opacity = opacity,
    };

    // One petal with its depth, into a 64-unit canvas: the shadow it casts behind, its color, the fold, the rim.
    public static void AddPetal(Canvas canvas, string data, string fill, bool vertical, double rim, bool shadow = true)
    {
        if (shadow)
        {
            var cast = Layer(data, "LotusMarkShadow", opacity: 0.5);
            var (cx, cy, turn) = ShadowPivot(data);
            cast.RenderTransform = new RotateTransform { CenterX = cx, CenterY = cy, Angle = turn };
            canvas.Children.Add(cast);
        }
        canvas.Children.Add(Layer(data, fill));
        canvas.Children.Add(Layer(data, vertical ? "LotusMarkFoldDown" : "LotusMarkFold"));
        canvas.Children.Add(Layer(data, null, "LotusMarkRim", rim));
    }

    // The shadow turns a little around the petal's base, so it falls to the lower right of the tip and edges while the
    // base stays where the petals meet (a plain offset showed as a dark tick between the bases).
    public static (double X, double Y, double Angle) ShadowPivot(string data) => data switch
    {
        BackLeft => (31, 44.5, -2.5), BackRight => (33, 44.5, 2.5),
        MidLeft => (31.5, 44.3, 2.5), MidRight => (32.5, 44.3, 2.5),
        InnerLeft => (32, 44.4, -2), InnerRight => (32, 44.4, 2),
        _ => (32, 44.4, 2.5),
    };

    // The same petal as its own 64-unit canvas, so an opening can move it as one piece.
    public static Canvas Petal(string data, string fill, bool vertical, double rim)
    {
        var canvas = new Canvas { Width = 64, Height = 64 };
        AddPetal(canvas, data, fill, vertical, rim);
        return canvas;
    }

    // The small white glint that makes the golden flame read as a polished drop.
    public static Path CoreGlint() => Layer(Glint, "LotusMarkGlint", opacity: 0.7);

    // The ring around the flower, a thin gold line (left out at small sizes, where it would only blur the edge).
    public static Path RingLayer(double width = RingWidth) => Layer(Ring, null, "LotusMarkRing", width);

    // The whole mark in a 64-unit canvas. Small = the shape for 24 px and below: no ring, sparks, shadows or inner light,
    // a bolder rim. The first layer is the silhouette rim used as the glow mask (BrandPulse); the petals cover its lines.
    public static Canvas Build(bool small = false)
    {
        var rim = small ? 1.6 : 0.8;
        var canvas = new Canvas { Width = 64, Height = 64 };
        var glow = Layer(Outline, "LotusMarkTransparent", "LotusMarkRim", rim); glow.Tag = "glow";
        canvas.Children.Add(glow);
        if (!small) { canvas.Children.Add(RingLayer()); canvas.Children.Add(Layer(Ground, "LotusMarkGround")); }
        foreach (var (data, fill, vertical) in Petals) AddPetal(canvas, data, fill, vertical, rim, shadow: !small);
        if (!small) { canvas.Children.Add(Layer(Light, "LotusMarkLight")); canvas.Children.Add(Layer(FlameGlow, "LotusMarkFlameGlow")); }
        canvas.Children.Add(Layer(Core, "LotusMarkCore"));
        if (!small) { canvas.Children.Add(CoreGlint()); canvas.Children.Add(Layer(Sparks, "LotusMarkRim")); }
        return canvas;
    }

    // Puts the mark in an existing Viewbox (the sidebar, compact pane and Modo Lotus logo slots keep their names/motion).
    public static void Fill(Viewbox box, bool small = false) => box.Child = Build(small);
}
