using Lotus.Core.Themes;
using Xunit;

namespace Lotus.Tests;

public sealed class ArtPaletteTests
{
    private static byte[] Picture(params (string Hex, int Count)[] parts)
    {
        var bytes = new List<byte>();
        foreach (var (hex, count) in parts) { var c = ThemeColor.Parse(hex); for (var i = 0; i < count; i++) bytes.AddRange([c.B, c.G, c.R, 255]); }
        return [.. bytes];
    }

    [Fact]
    public void TheVividColorWinsOverADarkBackground()
    {
        var c = ArtPalette.Dominant(Picture(("#0A0A0C", 700), ("#D97A2B", 200), ("#8C8C8C", 100)))!.Value;
        Assert.InRange(c.Hsl.H, 15, 40);
    }

    [Fact]
    public void GreyOrEmptyArtInventsNoColor()
    {
        Assert.Null(ArtPalette.Dominant(Picture(("#202020", 500), ("#C0C0C0", 500))));
        Assert.Null(ArtPalette.Dominant([]));
    }

    [Theory] [InlineData("#F4E04D")] [InlineData("#1B2B8F")] [InlineData("#E0243F")] [InlineData("#34E0A1")]
    public void EverythingStaysReadable(string hex)
    {
        var art = ThemeColor.Parse(hex);
        Assert.True(ThemeColor.White.Contrast(ArtPalette.Button(art)) >= ThemeEngine.ColorContrast);
        foreach (var spec in ThemeGallery.All.Select(p => p.Spec))
        {
            var k = ThemeEngine.Derive(spec);
            Assert.True(k.Text.Contrast(ArtPalette.Page(art, k.Canvas, k.Text, k.Light)) >= ThemeEngine.TextContrast - 0.01, spec.Name);
        }
    }
}
