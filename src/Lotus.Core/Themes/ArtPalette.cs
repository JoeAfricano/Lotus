namespace Lotus.Core.Themes;

// The color of a game's art, so its page can wear it. Read from a tiny copy of the picture (32 px wide is enough).
public static class ArtPalette
{
    private const int Hues = 24;

    // The strongest vivid color of the picture (BGRA pixels), or null when it is grey, black or white: then the theme's
    // own color stays, instead of an invented one.
    public static ThemeColor? Dominant(ReadOnlySpan<byte> bgra)
    {
        Span<double> weight = stackalloc double[Hues], r = stackalloc double[Hues], g = stackalloc double[Hues], b = stackalloc double[Hues];
        var count = 0;
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            count++;
            var c = new ThemeColor(bgra[i + 2], bgra[i + 1], bgra[i]);
            var (h, s, l) = c.Hsl;
            if (s < 0.22 || l is < 0.12 or > 0.9) continue;
            var w = s * (1 - Math.Abs(l - 0.5) * 1.4); // clear, saturated pixels speak louder than murky ones
            if (w <= 0) continue;
            var bin = (int)(((h % 360 + 360) % 360) / 360 * Hues) % Hues;
            weight[bin] += w; r[bin] += c.R * w; g[bin] += c.G * w; b[bin] += c.B * w;
        }
        int best = 0; double top = 0;
        for (var i = 0; i < Hues; i++)
        {
            // A color often straddles two neighbours: they count together.
            var near = weight[i] + 0.6 * (weight[(i + 1) % Hues] + weight[(i + Hues - 1) % Hues]);
            if (near > top) { top = near; best = i; }
        }
        if (count == 0 || weight[best] <= 0 || top < count * 0.02) return null;
        return new((byte)(r[best] / weight[best]), (byte)(g[best] / weight[best]), (byte)(b[best] / weight[best]));
    }

    // Button with white text, and light text for eyebrows over dark art. Both keep the readable contrast of the themes.
    public static ThemeColor Button(ThemeColor art)
    {
        var (h, s, _) = art.Hsl;
        var c = ThemeColor.FromHsl(h, Math.Clamp(s, 0.45, 0.8), 0.46);
        for (var i = 0; i < 20 && ThemeColor.White.Contrast(c) < ThemeEngine.ColorContrast; i++) c = c.Darken(0.06);
        return c;
    }
    public static ThemeColor OnArt(ThemeColor art) { var (h, s, _) = art.Hsl; return ThemeColor.FromHsl(h, Math.Clamp(s, 0.45, 0.85), 0.78); }
    // The page behind the art: the theme's own background with a breath of the game's color; the theme's text keeps
    // reading on it.
    public static ThemeColor Page(ThemeColor art, ThemeColor canvas, ThemeColor text, bool light)
    {
        var (h, s, _) = art.Hsl;
        var tint = ThemeColor.FromHsl(h, Math.Clamp(s, 0.25, 0.5), light ? 0.9 : 0.12);
        for (var k = 0.7; k > 0; k -= 0.1) { var page = canvas.Mix(tint, k); if (text.Contrast(page) >= ThemeEngine.TextContrast) return page; }
        return canvas;
    }
}
