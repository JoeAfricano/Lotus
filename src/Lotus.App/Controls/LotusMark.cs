using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Lotus.App.Controls;

// The Lotus mark, drawn from one place: the same geometry, layers and colors in the sidebar, Modo Lotus, the opening
// intro and every raster copy (tools\LotusMark.ps1 renders the app icon, tray, installer and README logo from the same
// numbers; docs\brand\lotus-mark.svg is the vector file). A 64-unit square: back petals deeper, the middle pair, the
// front petal lit from the top with a soft highlight and a gem-like gold core, a polished rose-gold rim and four sparks.
// Depth: one light from the top left. Every petal is folded along its middle (lit half, shaded half), casts a soft
// shadow on the petals behind it, and the flower rests on a faint shadow of its own.
internal static class LotusMark
{
    public const string BackLeft = "M31,50 C18,50 7,43 2,31 C14,30 25,37 31,50 Z", BackRight = "M33,50 C46,50 57,43 62,31 C50,30 39,37 33,50 Z";
    public const string MidLeft = "M30,48 C19,42 13,30 16,17 C25,23 30,34 30,48 Z", MidRight = "M34,48 C45,42 51,30 48,17 C39,23 34,34 34,48 Z";
    public const string Back = BackLeft + " " + BackRight;
    public const string Mid = MidLeft + " " + MidRight;
    public const string Front = "M32,7 C41,17 44,32 32,48 C20,32 23,17 32,7 Z";
    public const string Light = "M32,11.5 C36.5,17.5 38,24 35.5,31 C34,26 33,20 32,11.5 Z";
    public const string Core = "M32,19 C35.6,24.5 36.2,31 32,37.5 C27.8,31 28.4,24.5 32,19 Z";
    public const string Glint = "M30.9,21.8 C31.8,22.6 32,25 31.1,27 C30.2,25.5 30.2,23.2 30.9,21.8 Z";
    public const string Ground = "M14,52 C22,48.5 42,48.5 50,52 C42,55.5 22,55.5 14,52 Z";
    public const string Sparks = "M32,0.5 L33.6,3.6 L32,6 L30.4,3.6 Z M32,51 L34,55 L32,62.5 L30,55 Z M9,14 L10.4,16.5 L9,19 L7.6,16.5 Z M55,14 L56.4,16.5 L55,19 L53.6,16.5 Z";

    // Each petal: its outline, its color, whether it folds across (front and middle) or along its length (back).
    public static readonly (string Data, string Fill, bool Vertical)[] Petals =
    [
        (BackLeft, "LotusMarkBack", true), (BackRight, "LotusMarkBack", true),
        (MidLeft, "LotusMarkMid", false), (MidRight, "LotusMarkMid", false),
        (Front, "LotusMarkFront", false),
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
        BackLeft => (31, 50, -2.5), BackRight => (33, 50, 2.5),
        MidLeft => (30, 48, 2.5), MidRight => (34, 48, 2.5),
        _ => (32, 48, 2.5),
    };

    // The same petal as its own 64-unit canvas, so an opening can move it as one piece.
    public static Canvas Petal(string data, string fill, bool vertical, double rim)
    {
        var canvas = new Canvas { Width = 64, Height = 64 };
        AddPetal(canvas, data, fill, vertical, rim);
        return canvas;
    }

    // The small white glint that makes the gold core read as a polished stone.
    public static Path CoreGlint() => Layer(Glint, "LotusMarkGlint", opacity: 0.7);

    // The whole mark in a 64-unit canvas. Small = the shape for 24 px and below: no sparks, shadows or inner light, a
    // bolder rim. The first layer is the silhouette rim used as the glow mask (BrandPulse); the petals cover its lines.
    public static Canvas Build(bool small = false)
    {
        var rim = small ? 3.0 : 2.2;
        var canvas = new Canvas { Width = 64, Height = 64 };
        var glow = Layer(Back + " " + Mid + " " + Front, "LotusMarkTransparent", "LotusMarkRim", rim); glow.Tag = "glow";
        canvas.Children.Add(glow);
        if (!small) canvas.Children.Add(Layer(Ground, "LotusMarkGround"));
        foreach (var (data, fill, vertical) in Petals) AddPetal(canvas, data, fill, vertical, rim, shadow: !small);
        if (!small) canvas.Children.Add(Layer(Light, "LotusMarkLight"));
        canvas.Children.Add(Layer(Core, "LotusMarkCore"));
        if (!small) { canvas.Children.Add(CoreGlint()); canvas.Children.Add(Layer(Sparks, "LotusMarkRim")); }
        return canvas;
    }

    // Puts the mark in an existing Viewbox (the sidebar, compact pane and Modo Lotus logo slots keep their names/motion).
    public static void Fill(Viewbox box, bool small = false) => box.Child = Build(small);
}
