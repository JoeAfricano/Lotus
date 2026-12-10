using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Lotus.App.Controls;

// The Lotus mark, drawn from one place: the same geometry, layers and colors in the sidebar, Modo Lotus, the opening
// intro and every raster copy (tools\LotusMark.ps1 renders the app icon, tray, installer and README logo from the same
// numbers; docs\brand\lotus-mark.svg is the vector file). A 64-unit square: back petals deeper, the middle pair, the
// front petal lit from the top with a soft highlight and a gold core, a rose-gold rim on every petal and four sparks.
internal static class LotusMark
{
    public const string BackLeft = "M31,50 C18,50 7,43 2,31 C14,30 25,37 31,50 Z", BackRight = "M33,50 C46,50 57,43 62,31 C50,30 39,37 33,50 Z";
    public const string MidLeft = "M30,48 C19,42 13,30 16,17 C25,23 30,34 30,48 Z", MidRight = "M34,48 C45,42 51,30 48,17 C39,23 34,34 34,48 Z";
    public const string Back = BackLeft + " " + BackRight;
    public const string Mid = MidLeft + " " + MidRight;
    public const string Front = "M32,7 C41,17 44,32 32,48 C20,32 23,17 32,7 Z";
    public const string Light = "M32,11.5 C36.5,17.5 38,24 35.5,31 C34,26 33,20 32,11.5 Z";
    public const string Core = "M32,19 C35.6,24.5 36.2,31 32,37.5 C27.8,31 28.4,24.5 32,19 Z";
    public const string Sparks = "M32,0.5 L33.6,3.6 L32,6 L30.4,3.6 Z M32,51 L34,55 L32,62.5 L30,55 Z M9,14 L10.4,16.5 L9,19 L7.6,16.5 Z M55,14 L56.4,16.5 L55,19 L53.6,16.5 Z";

    public static Brush Resource(string key) => (Brush)Application.Current.Resources[key];

    // A Path with its own geometry (XAML geometries cannot be shared between two paths).
    public static Path Layer(string data, string fill, string? rim = null, double rimWidth = 0, double opacity = 1) => new()
    {
        Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), data),
        Fill = Resource(fill),
        Stroke = rim is null ? null : Resource(rim),
        StrokeThickness = rimWidth,
        StrokeLineJoin = PenLineJoin.Round,
        Opacity = opacity,
    };

    // The whole mark in a 64-unit canvas. Small = the shape for 24 px and below: no sparks or inner light, a bolder rim.
    // The first layer is the silhouette rim used as the glow mask (BrandPulse); the petals cover its inner lines.
    public static Canvas Build(bool small = false)
    {
        var rim = small ? 3.0 : 2.2;
        var canvas = new Canvas { Width = 64, Height = 64 };
        var glow = Layer(Back + " " + Mid + " " + Front, "LotusMarkTransparent", "LotusMarkRim", rim); glow.Tag = "glow";
        canvas.Children.Add(glow);
        canvas.Children.Add(Layer(Back, "LotusMarkBack", "LotusMarkRim", rim));
        canvas.Children.Add(Layer(Mid, "LotusMarkMid", "LotusMarkRim", rim));
        canvas.Children.Add(Layer(Front, "LotusMarkFront", "LotusMarkRim", rim));
        if (!small) canvas.Children.Add(Layer(Light, "LotusMarkLight"));
        canvas.Children.Add(Layer(Core, "LotusMarkCore"));
        if (!small) canvas.Children.Add(Layer(Sparks, "LotusMarkRim"));
        return canvas;
    }

    // Puts the mark in an existing Viewbox (the sidebar, compact pane and Modo Lotus logo slots keep their names/motion).
    public static void Fill(Viewbox box, bool small = false) => box.Child = Build(small);
}
