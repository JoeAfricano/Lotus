using System.Globalization;
using System.Numerics;
using Lotus.Core.Games;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Lotus.App.Controls;

// Building blocks of the big screen: one look for every focusable thing (a white ring, a rosé halo, a small lift with a
// real shadow), pill buttons with the controller letter inside, covers, titles drawn with the game's own logo, and the
// entrance motion. Focus and lift use WinUI's implicit transitions (they run on the compositor, off the UI thread).
public sealed partial class BigScreenView
{
    private static readonly SolidColorBrush Ink = Solid(0xFF, 0xF6, 0xEA, 0xF0), Muted = Solid(0xFF, 0xCD, 0xB6, 0xC3), Faint = Solid(0xFF, 0x9C, 0x86, 0x94),
        EyebrowInk = Solid(0xFF, 0xE9, 0xA9, 0xC6), Glass = Solid(0x24, 0xFF, 0xFF, 0xFF), GlassEdge = Solid(0x2E, 0xFF, 0xFF, 0xFF),
        Dark = Solid(0xFF, 0x2A, 0x14, 0x24), RoseInk = Solid(0xFF, 0xFF, 0xD9, 0xE8), Panel = Solid(0x99, 0x16, 0x0C, 0x16), Gold = Solid(0xFF, 0xF3, 0xC8, 0x60);
    private static readonly FontFamily Display = new("Segoe UI Variable Display");
    private readonly ThemeShadow shadow = new();
    private string? defaultFocus; // the tag a page wants focused first (its main action or first game)

    private static SolidColorBrush Solid(byte a, byte r, byte g, byte b) => new(Color.FromArgb(a, r, g, b));
    private TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(Moving ? ms : 0);

    // ---------------- Focus ----------------
    // Wraps a visual body in a focusable button: the body lifts (shadow) and grows a little, a white ring and a soft rosé
    // halo appear around it, the footer caption names it. The mouse focuses what it hovers, like the controller would.
    private Button Focusable(FrameworkElement body, CornerRadius radius, double scale, Action run, string tag, Func<(string Title, string Meta)>? caption = null, Action? onFocus = null)
    {
        var ring = new Border { CornerRadius = Grow(radius, 6), Margin = new Thickness(-7), BorderThickness = new Thickness(3), BorderBrush = new SolidColorBrush(Colors.White), Opacity = 0, IsHitTestVisible = false };
        var halo = new Border { CornerRadius = Grow(radius, 13), Margin = new Thickness(-14), BorderThickness = new Thickness(7), BorderBrush = Solid(0x55, 0xF2, 0x7B, 0xA8), Opacity = 0, IsHitTestVisible = false };
        var holder = new Grid { Children = { body, halo, ring } };
        holder.SizeChanged += (_, e) => holder.CenterPoint = new Vector3((float)e.NewSize.Width / 2, (float)e.NewSize.Height / 2, 0);
        body.Shadow = shadow;
        // A click does not take the focus (the mouse only points, see BigScreenView.Pointer): nothing moves under the cursor.
        var b = new Button { Content = holder, Style = (Style)Resources["BsBare"], Tag = tag, AllowFocusOnInteraction = false };
        var lit = false;
        void Light(bool on)
        {
            if (on == lit) return;
            lit = on;
            if (holder.XamlRoot is null) return; // left the screen (a page rebuilt): no animation on an element that is gone
            FocusTransitions(holder, ring, halo, body);
            if (on) holder.CenterPoint = new Vector3((float)holder.ActualWidth / 2, (float)holder.ActualHeight / 2, 0); // grows from its middle
            holder.Scale = on ? new Vector3((float)scale, (float)scale, 1) : Vector3.One;
            body.Translation = on ? new Vector3(0, 0, 36) : Vector3.Zero;
            ring.Opacity = on ? 1 : 0; halo.Opacity = on ? 1 : 0;
        }
        void Settle()
        {
            if (caption is not null) { var (t, m) = caption(); SetCaption(t, m); } else SetCaption(null, null);
            onFocus?.Invoke();
        }
        looks.AddOrUpdate(b, new Look(Light, Settle));
        b.Click += (_, _) => { ProbeNote(tag); run(); };
        b.GotFocus += (_, _) =>
        {
            if (pointerMode) return; // the mouse is pointing: the light stays with what it points at
            Light(true);
            b.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = Moving, VerticalAlignmentRatio = 0.5, HorizontalAlignmentRatio = 0.5 });
            Settle();
        };
        b.LostFocus += (_, _) => { if (!(pointerMode && ReferenceEquals(hovered, b))) Light(false); };
        b.PointerEntered += (_, e) => Hover(b, e);
        b.PointerExited += (_, _) => Unhover(b);
        b.PointerCanceled += (_, _) => Unhover(b);
        return b;
    }

    private void FocusTransitions(UIElement holder, UIElement ring, UIElement halo, UIElement body)
    {
        holder.ScaleTransition = new Vector3Transition { Duration = Ms(240) };
        body.TranslationTransition = new Vector3Transition { Duration = Ms(240) };
        ring.OpacityTransition = new ScalarTransition { Duration = Ms(160) };
        halo.OpacityTransition = new ScalarTransition { Duration = Ms(320) };
    }

    private static CornerRadius Grow(CornerRadius r, double by) => new(r.TopLeft + by, r.TopRight + by, r.BottomRight + by, r.BottomLeft + by);

    private string? captionKey;
    private void SetCaption(string? title, string? meta)
    {
        var key = title + "|" + meta;
        if (key == captionKey) return;
        captionKey = key;
        CaptionTitle.Text = title ?? ""; CaptionMeta.Text = meta ?? "";
        CaptionMeta.Visibility = string.IsNullOrEmpty(meta) ? Visibility.Collapsed : Visibility.Visible;
        if (!string.IsNullOrEmpty(title)) Rise(Caption, 10, 0, 240, axisX: true);
    }

    // ---------------- Buttons ----------------
    // A pill with the controller letter inside it. Primary: rosé gradient; secondary: frosted glass.
    private Button Pill(string badge, string label, bool primary, Action run, string? glyph = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(Badge(badge));
        if (glyph is not null) row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 18, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = label, FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = primary ? new SolidColorBrush(Colors.White) : Ink, VerticalAlignment = VerticalAlignment.Center });
        var body = new Border
        {
            Height = 60, Padding = new Thickness(14, 0, 30, 0), CornerRadius = new CornerRadius(30), Child = row, BorderThickness = new Thickness(1),
            Background = primary ? RoseGradient() : Glass, BorderBrush = primary ? Solid(0x66, 0xFF, 0xFF, 0xFF) : GlassEdge,
        };
        var b = Focusable(body, body.CornerRadius, 1.05, run, "badge:" + badge);
        AutomationProperties.SetName(b, label);
        return b;
    }

    // A full-width action row for sheets: letter, label, a short line under it when useful.
    private Button Row(string badge, string label, bool primary, Action run, string? detail = null, string? glyph = null)
    {
        var grid = new Grid { ColumnSpacing = 16, VerticalAlignment = VerticalAlignment.Center };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(Badge(badge));
        if (glyph is not null) { var icon = new FontIcon { Glyph = glyph, FontSize = 20, Foreground = primary ? new SolidColorBrush(Colors.White) : EyebrowInk, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(icon, 1); grid.Children.Add(icon); }
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = label, FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = primary ? new SolidColorBrush(Colors.White) : Ink });
        if (detail is { Length: > 0 }) text.Children.Add(new TextBlock { Text = detail, FontSize = 14, Foreground = primary ? Solid(0xE6, 0xFF, 0xFF, 0xFF) : Muted, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(text, 2);
        grid.Children.Add(text);
        var body = new Border
        {
            MinHeight = 68, Padding = new Thickness(16, 12, 22, 12), CornerRadius = new CornerRadius(20), Child = grid, BorderThickness = new Thickness(1),
            Background = primary ? RoseGradient() : Glass, BorderBrush = primary ? Solid(0x66, 0xFF, 0xFF, 0xFF) : GlassEdge, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var b = Focusable(body, body.CornerRadius, 1.02, run, "badge:" + badge);
        b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(b, label);
        return b;
    }

    private Button Chip(string label, bool on, Action run, string tag, string? glyph = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        if (glyph is not null) row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 15, Foreground = on ? Dark : EyebrowInk, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = label, FontSize = 16, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = on ? Dark : Ink, VerticalAlignment = VerticalAlignment.Center });
        var body = new Border { Height = 46, Padding = new Thickness(20, 0, 20, 0), CornerRadius = new CornerRadius(23), Background = on ? Ink : Glass, BorderBrush = on ? null : GlassEdge, BorderThickness = new Thickness(on ? 0 : 1), Child = row };
        var b = Focusable(body, body.CornerRadius, 1.05, run, tag);
        AutomationProperties.SetName(b, label);
        return b;
    }

    // Xbox-style button letter: a dark disc with the letter in its color. Bumpers and View/Menu get their own shapes.
    private static FrameworkElement Badge(string text)
    {
        if (text is "LB" or "RB")
            return new Border
            {
                Height = 24, Padding = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center, BorderBrush = Solid(0x80, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1.5),
                CornerRadius = text == "LB" ? new CornerRadius(12, 4, 4, 12) : new CornerRadius(4, 12, 12, 4),
                Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center },
            };
        if (text == "≡" || text == "⧉")
            return new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), VerticalAlignment = VerticalAlignment.Center, Background = Solid(0xD9, 0x0B, 0x07, 0x10), BorderBrush = Solid(0x55, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1),
                Child = new FontIcon { Glyph = text == "≡" ? "" : "", FontSize = 12, Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
        var color = text switch { "A" => Color.FromArgb(255, 0x6C, 0xD8, 0x74), "B" => Color.FromArgb(255, 0xFF, 0x6B, 0x6B), "X" => Color.FromArgb(255, 0x5C, 0xAE, 0xFF), "Y" => Color.FromArgb(255, 0xFF, 0xCE, 0x4A), _ => Colors.White };
        return new Border
        {
            Width = 30, Height = 30, CornerRadius = new CornerRadius(15), VerticalAlignment = VerticalAlignment.Center, Background = Solid(0xD9, 0x0B, 0x07, 0x10), BorderBrush = Solid(0x55, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1),
            Child = new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(color), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) },
        };
    }

    private void SetHints(IReadOnlyList<(string Badge, string Key)> hints)
    {
        Hints.Children.Clear();
        foreach (var (badge, key) in hints)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            row.Children.Add(Badge(badge));
            row.Children.Add(new TextBlock { Text = T[key], FontSize = 16, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center });
            // With the mouse the hints are buttons too (B goes back, LB/RB change tab, X/Y run their action). "A" only
            // names what a click already does.
            PadCommand? command = badge switch { "B" => PadCommand.Back, "X" => PadCommand.Secondary, "Y" => PadCommand.Option, "LB" => PadCommand.TabRight, "≡" => PadCommand.Menu, _ => null };
            if (command is not { } c) { Hints.Children.Add(row); continue; }
            var cell = new Grid { Background = new SolidColorBrush(Colors.Transparent), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(-6, -4, -6, -4), CornerRadius = new CornerRadius(14), Children = { row } };
            cell.PointerEntered += (_, _) => { cell.Background = Solid(0x1F, 0xFF, 0xFF, 0xFF); SetHand(true); };
            cell.PointerExited += (_, _) => { cell.Background = new SolidColorBrush(Colors.Transparent); SetHand(false); };
            cell.Tapped += (_, e) => { e.Handled = true; ProbeNote("hint:" + badge); RunHint(c); };
            AutomationProperties.SetName(cell, T[key]);
            Hints.Children.Add(cell);
        }
    }

    // ---------------- Text ----------------
    private static TextBlock Eyebrow(string text) => new() { Text = text.ToUpper(CultureInfo.CurrentCulture), FontSize = 13, FontWeight = FontWeights.SemiBold, CharacterSpacing = 200, Foreground = EyebrowInk };

    private static TextBlock PageTitle(string text) => new() { Text = text, FontFamily = Display, FontSize = 46, FontWeight = FontWeights.Bold, CharacterSpacing = -20, Foreground = Ink };

    // A status pill (paused, playing): rosé glass, glyph and short uppercase text.
    private static Border Status(string glyph, string text) => new()
    {
        Padding = new Thickness(12, 6, 16, 6), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left,
        Background = Solid(0x4D, 0xD6, 0x30, 0x6F), BorderBrush = Solid(0x99, 0xF5, 0x8B, 0xB7),
        Child = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            Children =
            {
                new FontIcon { Glyph = glyph, FontSize = 13, Foreground = RoseInk, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = text.ToUpper(CultureInfo.CurrentCulture), FontSize = 13, FontWeight = FontWeights.SemiBold, CharacterSpacing = 120, Foreground = RoseInk, VerticalAlignment = VerticalAlignment.Center },
            },
        },
    };

    // "Steam  •  Jogado hoje  •  12 h no diário": quiet facts in one line, separated by small dots.
    private static StackPanel MetaLine(IEnumerable<string?> parts, double size = 17)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var first = true;
        foreach (var p in parts.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (!first) row.Children.Add(new Ellipse { Width = 4, Height = 4, Fill = Faint, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = p, FontSize = size, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
            first = false;
        }
        return row;
    }

    // The game's name as its logo when the store has one (transparent art), the name in big type otherwise.
    private Grid TitleArt(string name, Func<Task<string?>>? logo, double size = 68, double maxLogoHeight = 150)
    {
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        var text = new TextBlock { Text = name, FontFamily = Display, FontSize = size, FontWeight = FontWeights.Bold, CharacterSpacing = -30, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, LineHeight = size * 1.08, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, MaxWidth = 900 };
        grid.Children.Add(text);
        if (logo is null) return grid;
        var image = new Image { MaxHeight = maxLogoHeight, MaxWidth = 620, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0 };
        AutomationProperties.SetAccessibilityView(image, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        image.ImageOpened += (_, _) =>
        {
            text.Opacity = 0; // kept for screen readers
            image.OpacityTransition = new ScalarTransition { Duration = Ms(260) };
            image.Opacity = 1;
        };
        grid.Children.Add(image);
        _ = LoadLogoAsync(image, logo);
        return grid;
    }
    private static async Task LoadLogoAsync(Image image, Func<Task<string?>> logo)
    {
        try { if (await logo() is { } path) image.Source = Source(path, 900); }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen logo"); }
    }

    private static Border InfoCard(string glyph, string title, UIElement content, double width = 440)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 0, 0, 12) };
        head.Children.Add(new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Solid(0x40, 0xD6, 0x30, 0x6F), Child = new FontIcon { Glyph = glyph, FontSize = 15, Foreground = RoseInk } });
        head.Children.Add(new TextBlock { Text = title.ToUpper(CultureInfo.CurrentCulture), FontSize = 13, FontWeight = FontWeights.SemiBold, CharacterSpacing = 160, Foreground = EyebrowInk, VerticalAlignment = VerticalAlignment.Center });
        var stack = new StackPanel { Children = { head, content } };
        return new Border { Width = width, Padding = new Thickness(24, 20, 24, 22), CornerRadius = new CornerRadius(22), Background = Panel, BorderBrush = Solid(0x26, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1), Child = stack, VerticalAlignment = VerticalAlignment.Stretch };
    }

    private static TextBlock Body(string text, double size = 16, bool muted = false) => new() { Text = text, FontSize = size, Foreground = muted ? Muted : Ink, TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.5, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };

    private static Grid CheckLine(string text)
    {
        var g = new Grid { ColumnSpacing = 10, Margin = new Thickness(0, 0, 0, 6) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
        g.Children.Add(new FontIcon { Glyph = "", FontSize = 13, Foreground = Solid(0xFF, 0x8A, 0xD6, 0xB3), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) });
        var t = Body(text, 15); Grid.SetColumn(t, 1); g.Children.Add(t);
        return g;
    }

    private static Border Warning(string title, string body)
    {
        var text = new StackPanel { Spacing = 4 };
        text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 16, Foreground = Gold });
        text.Children.Add(Body(body, 15));
        var row = new Grid { ColumnSpacing = 14 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(new FontIcon { Glyph = "", FontSize = 20, Foreground = Gold, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) });
        Grid.SetColumn(text, 1); row.Children.Add(text);
        return new Border { Padding = new Thickness(18, 16, 18, 16), CornerRadius = new CornerRadius(18), Background = Solid(0x1F, 0xD9, 0xA5, 0x20), BorderBrush = Solid(0x5A, 0xD9, 0xA5, 0x20), BorderThickness = new Thickness(1), Child = row };
    }

    // ---------------- Art ----------------
    // A portrait cover (2:3). Without art (or when it fails) a drawn card with the initials and the name.
    private Border CoverBody(string name, string? path, double width, double height, string? steamId = null)
    {
        var grid = new Grid();
        var placeholder = new Grid { Background = CoverGradient() };
        placeholder.Children.Add(new TextBlock { Text = GamesViewModel.Initials(name), FontFamily = new FontFamily("Georgia"), FontSize = width * 0.24, Foreground = Solid(0xCC, 0xF6, 0xD2, 0xBC), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, height * 0.12) });
        placeholder.Children.Add(new TextBlock { Text = name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 14, 56) }); // above the status badge in the corner
        grid.Children.Add(placeholder);
        if (Source(path, Px(width)) is { } source)
        {
            var image = new Image { Source = source, Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
            // A Steam cover asks the store for its exact path at once (batched and cached): whichever comes first is shown,
            // and the exact one replaces a guessed path that has not loaded yet or failed.
            var opened = false;
            image.ImageOpened += (_, _) => opened = true;
            image.ImageFailed += (_, _) => image.Visibility = Visibility.Collapsed;
            grid.Children.Add(image);
            if (steamId is { Length: > 0 }) ExactCover(image, steamId, path, Px(width), () => !opened);
        }
        else if (steamId is { Length: > 0 })
        {
            var image = new Image { Stretch = Stretch.UniformToFill, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            grid.Children.Add(image);
            ExactCover(image, steamId, null, Px(width));
        }
        return new Border { Width = width, Height = height, CornerRadius = new CornerRadius(14), BorderBrush = Solid(0x1F, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1), Child = grid, Background = Dark };
    }

    // Pictures are decoded at the size they are drawn on this screen (plus the focus lift), not at twice it: a page of
    // 100 covers then holds about a third of the pixels.
    private int Px(double width) => (int)Math.Ceiling(width * (XamlRoot?.RasterizationScale ?? 1) * 1.1);

    private static LinearGradientBrush CoverGradient()
    {
        var g = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1) };
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0x4A, 0x1E, 0x40), Offset = 0 });
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0x1E, 0x10, 0x24), Offset = 1 });
        return g;
    }

    private static Border Corner(UIElement child, HorizontalAlignment h, VerticalAlignment v) => new() { Margin = new Thickness(10), HorizontalAlignment = h, VerticalAlignment = v, Child = child };
    private static Border SmallBadge(string glyph, string text, bool rose) => new()
    {
        Padding = new Thickness(9, 4, 11, 4), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1),
        Background = rose ? Solid(0xE6, 0xB8, 0x2A, 0x62) : Solid(0xD9, 0x0B, 0x07, 0x10), BorderBrush = Solid(0x55, 0xFF, 0xFF, 0xFF),
        Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new FontIcon { Glyph = glyph, FontSize = 11, Foreground = new SolidColorBrush(Colors.White) }, new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Colors.White) } } },
    };

    private static ImageSource? Source(string? path, int width)
    {
        if (path is not { Length: > 0 }) return null;
        try
        {
            if (path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return new BitmapImage(new Uri(path)) { DecodePixelWidth = width };
            return File.Exists(path) ? new BitmapImage(new Uri(path)) { DecodePixelWidth = width } : null;
        }
        catch (Exception ex) when (ex is UriFormatException or ArgumentException) { return null; }
    }

    private static LinearGradientBrush RoseGradient()
    {
        var g = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1) };
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0xF2, 0x7B, 0xA8), Offset = 0 });
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0xC8, 0x2A, 0x66), Offset = 1 });
        return g;
    }

    // ---------------- Motion ----------------
    // A page arrives: it fades in and slides a little from the side it comes from (compositor only).
    private void EnterPage(UIElement pageRoot) => Rise(pageRoot, 28, 0, 380);

    // Items of a grid or shelf come in one after another (first 16; the rest are off screen anyway).
    private bool entering; // a page is arriving (not a quiet refresh while a game runs): items cascade in
    private void Cascade(IEnumerable<UIElement> items, int step = 26, int start = 60)
    {
        if (!Moving || !entering) return;
        var i = 0;
        foreach (var e in items.Take(16)) Rise(e, 26, start + step * i++, 420);
    }

    private void Rise(UIElement element, float distance, int delayMs, int durationMs, bool axisX = false)
    {
        if (!Moving) return;
        try
        {
            ElementCompositionPreview.SetIsTranslationEnabled(element, true);
            var v = ElementCompositionPreview.GetElementVisual(element);
            var c = v.Compositor;
            var ease = c.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));
            var fade = c.CreateScalarKeyFrameAnimation(); fade.InsertKeyFrame(0, 0); fade.InsertKeyFrame(1, 1, ease);
            fade.Duration = TimeSpan.FromMilliseconds(durationMs); fade.DelayTime = TimeSpan.FromMilliseconds(delayMs); fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            var move = c.CreateVector3KeyFrameAnimation(); move.InsertKeyFrame(0, axisX ? new Vector3(distance, 0, 0) : new Vector3(0, distance, 0)); move.InsertKeyFrame(1, Vector3.Zero, ease);
            move.Duration = fade.Duration; move.DelayTime = fade.DelayTime; move.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            v.StartAnimation("Opacity", fade); v.StartAnimation("Translation", move);
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen motion"); }
    }

    // Cover → game page: WinUI's connected animation carries the cover across the screen into its place on the page.
    private const string FlightKey = "bsCover";
    private void PrepareFlight(FrameworkElement? from)
    {
        if (from is null || !Moving) return;
        try { ConnectedAnimationService.GetForCurrentView().PrepareToAnimate(FlightKey, from); }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen flight"); }
    }
    private void Land(FrameworkElement to)
    {
        DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            try
            {
                if (ConnectedAnimationService.GetForCurrentView().GetAnimation(FlightKey) is { } flight)
                {
                    flight.Configuration = new BasicConnectedAnimationConfiguration();
                    flight.TryStart(to);
                }
            }
            catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen flight"); }
        });
    }
}
