using Lotus.Core.Themes;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Lotus.App;

// Reads the color of a game's art once per picture (a 32 px copy, in the background) and remembers it for the session.
public static class ArtColor
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Task<ThemeColor?>> known = new();

    public static Task<ThemeColor?> OfAsync(string? art) => string.IsNullOrEmpty(art) ? Task.FromResult<ThemeColor?>(null) : known.GetOrAdd(art, a => Task.Run(() => ReadAsync(a)));

    private static async Task<ThemeColor?> ReadAsync(string art)
    {
        try
        {
            var web = Uri.TryCreate(art, UriKind.Absolute, out var uri) && !uri.IsFile;
            using var stream = web ? await RandomAccessStreamReference.CreateFromUri(uri).OpenReadAsync()
                : (IRandomAccessStream)File.OpenRead(uri is { IsFile: true } ? uri.LocalPath : Path.GetFullPath(art)).AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var height = (uint)Math.Clamp(32.0 * decoder.PixelHeight / Math.Max(1, decoder.PixelWidth), 8, 64);
            var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
                new BitmapTransform { ScaledWidth = 32, ScaledHeight = height, InterpolationMode = BitmapInterpolationMode.Fant }, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            return ArtPalette.Dominant(data.DetachPixelData());
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Art color"); known.TryRemove(art, out _); return null; } // no picture now: the theme's color stays, and the next visit tries again
    }

    // Jogar in the color of the game's art, always with readable white text.
    public static void Dress(Microsoft.UI.Xaml.Controls.Button play, ThemeColor art)
    {
        static Microsoft.UI.Xaml.Media.SolidColorBrush Paint(ThemeColor c) => new(c.ToColor());
        var fill = ArtPalette.Button(art);
        play.Resources["ButtonForeground"] = play.Resources["ButtonForegroundPointerOver"] = play.Resources["ButtonForegroundPressed"] = Paint(ThemeColor.White);
        play.Resources["ButtonBackgroundPointerOver"] = Paint(fill.Mix(ThemeColor.White, 0.1));
        play.Resources["ButtonBackgroundPressed"] = Paint(fill.Darken(0.12));
        play.Foreground = Paint(ThemeColor.White); play.Background = Paint(fill); play.BorderBrush = Paint(fill.Mix(ThemeColor.White, 0.25));
    }
    public static void Undress(Microsoft.UI.Xaml.Controls.Button play)
    {
        play.Resources.Clear();
        play.ClearValue(Microsoft.UI.Xaml.Controls.Control.ForegroundProperty); play.ClearValue(Microsoft.UI.Xaml.Controls.Control.BackgroundProperty); play.ClearValue(Microsoft.UI.Xaml.Controls.Control.BorderBrushProperty);
    }
    public static bool Allowed => !new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;

    public static Windows.UI.Color ToColor(this ThemeColor c) => Windows.UI.Color.FromArgb(255, c.R, c.G, c.B);
    public static ThemeColor ToTheme(this Windows.UI.Color c) => new(c.R, c.G, c.B);
}
