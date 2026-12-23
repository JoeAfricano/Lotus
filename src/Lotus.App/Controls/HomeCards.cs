using System.Numerics;
using Lotus.Core;
using Lotus.Core.Games;
using Lotus.Core.Themes;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Lotus.App.Controls;

// Home, part 1: "Continue playing" — the last game the player opened, big art, one click to play.
public sealed partial class ContinueCard : UserControl
{
    private readonly Grid root = new() { CornerRadius = new CornerRadius(22), MinHeight = 200 };
    public event EventHandler<GameEntry>? DetailsRequested;
    // Bleed: Home's edge-to-edge hero (no corners, art fades into the page, greeting on top).
    // Compact: the "Último jogado" band at the top of Meus Jogos (smaller title, no note).
    public bool Bleed { get; set; }
    public bool Compact { get; set; }
    public string? Greeting { get; set; }
    // Tight: narrow Home, where the readiness card sits right under the art; less empty band under the buttons.
    public bool Tight { get => tight; set { tight = value; if (heroText is not null) heroText.Margin = TextMargin(); } }
    private bool tight;
    private StackPanel? heroText;
    // Where the page's content starts, from the edge of the art: words and cards share the same line at any window width.
    public double Edge { get => edge; set { if (edge == value) return; edge = value; if (heroText is not null) heroText.Margin = TextMargin(); if (hello is not null) hello.Margin = HelloMargin(); if (poster is not null) poster.Margin = PosterMargin(); } }
    private double edge = 32;
    private TextBlock? hello;
    private Thickness HelloMargin() => new(edge, 28, edge, 0);
    private Thickness TextMargin() => Bleed ? new Thickness(edge, 0, edge, tight ? 28 : 104) : new Thickness(32, 0, 32, 28);
    public ContinueCard()
    {
        // Under the words: the Lotus art, then the game's pictures. They stay when the words are drawn again.
        host.Background = (Brush)Application.Current.Resources["HeroBrush"];
        lotus.Source = new BitmapImage(new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Concept", "lotus-ambient.png"))) { DecodePixelWidth = 1400 };
        host.Children.Add(lotus); host.Children.Add(stage); host.Children.Add(root);
        stage.Shown += () => lotus.Visibility = Visibility.Collapsed;
        stage.Failed += ShowCover;
        WhileShown.Hook(this, () =>
        {
            // The store did not answer last time (no internet at startup): ask again on a later visit.
            if (coverShown && DateTime.UtcNow - askedAt > TimeSpan.FromMinutes(5) && shown is { } vm) { picturesOf = drawn = null; Show(vm); }
            StartSlides();
        }, StopSlides);
        Content = host; RequestedTheme = ElementTheme.Dark; // photo hero: white text and dark buttons in both themes
        // The art's slow push-in (Drift, up to 8%) is a compositor scale that ignores layout bounds: without a
        // clip the photo spills past the hero (Home's edge-to-edge hero has no rounded corners to clip it).
        // A note written elsewhere (diary, end-of-session notice, player panel) shows up here right away.
        WhileShown.Hook(this, () => { if (MainWindow.Shell?.Resume is { } n) n.Changed += OnNotes; }, () => { if (MainWindow.Shell?.Resume is { } n) n.Changed -= OnNotes; });
        host.SizeChanged += (_, e) => host.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
    }

    public void Show(SectionViewModel vm)
    {
        shown = vm;
        var t = vm.Text; var games = vm.Games;
        var game = games?.LastPlayed();
        // Home is kept between visits and calls this on every visit: redrawing decodes the art again (~20 MB of native
        // memory each time that the GC never got back). Draw again only when what the card shows has changed.
        var drawing = string.Join("|", game?.Id, game?.LastPlayed, game?.CoverPath, game is null ? null : MainWindow.Shell?.Resume.Get(Lotus.Core.Diary.DiaryGames.KeyFor(game)), Greeting, ActualWidth is > 0 and < 760, t.Language, Application.Current.Resources["WindowBrush"] is SolidColorBrush w ? w.Color.ToString() : "");
        if (drawing == drawn && root.Children.Count > 0) return;
        drawn = drawing;
        root.Children.Clear(); hello = null;
        root.CornerRadius = host.CornerRadius = new CornerRadius(Bleed ? 0 : 16);
        root.Children.Add(new Rectangle { Fill = HomeMotion.Gradient(new(0, 0), new(1, 0), (0, Color.FromArgb(0xF2, 18, 9, 15)), (0.4, Color.FromArgb(0xB3, 18, 9, 15)), (0.72, Color.FromArgb(0x26, 18, 9, 15)), (1, Color.FromArgb(0x1A, 18, 9, 15))) }); // dark behind the text, the picture clear on the right
        // Bleed: the art melts into the page background instead of ending on a hard edge.
        var page = PageColor(); // Home paints this same solid color behind the page, so the fade has no edge
        var fade = new Rectangle();
        root.Children.Add(fade);
        fade.Fill = Bleed
            ? Fade(page)
            : HomeMotion.Gradient(new(0, 0), new(0, 1), (0.5, Color.FromArgb(0, 18, 9, 15)), (1, Color.FromArgb(0xB3, 18, 9, 15)));
        if (Bleed && !string.IsNullOrWhiteSpace(Greeting))
            root.Children.Add(hello = new TextBlock { Text = Greeting, FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = HelloMargin(), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Foreground = new SolidColorBrush(Color.FromArgb(0xF2, 255, 244, 248)) });

        var text = heroText = new StackPanel { Spacing = Compact ? 8 : 12, VerticalAlignment = VerticalAlignment.Bottom, Margin = TextMargin(), MaxWidth = 820, HorizontalAlignment = HorizontalAlignment.Left };
        var eyebrowRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var ink = new SolidColorBrush(Color.FromArgb(255, 0xF5, 0x8B, 0xB7)); // takes the color of the game's art
        eyebrowRow.Children.Add(new Rectangle { Width = 24, Height = 2, VerticalAlignment = VerticalAlignment.Center, Fill = ink });
        var eyebrowText = t[game is null ? "HcEmptyEyebrow" : Compact ? "GmSpotlight" : "HcEyebrow"].ToUpperInvariant();
        if (Compact && game?.LastPlayed is not null) eyebrowText += " · " + When(t, game.LastPlayed).ToUpperInvariant();
        eyebrowRow.Children.Add(new TextBlock { Text = eyebrowText, FontSize = 12, CharacterSpacing = 160, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = ink }); // rose eyebrow on the dark photo
        text.Children.Add(eyebrowRow);
        // The whole name always fits: long names get a smaller size, never "...".
        var name = game?.Name ?? t["HcEmptyTitle"];
        var big = Compact ? (name.Length > 30 ? 34 : 44) : (name.Length switch { <= 16 => 76, <= 30 => 60, <= 48 => 48, _ => 40 }) * (ActualWidth is > 0 and < 760 ? 0.68 : 1);
        var title = new TextBlock { Text = name, FontSize = big, LineHeight = big + 4, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, CharacterSpacing = -30, FontWeight = Microsoft.UI.Text.FontWeights.Bold, TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = new SolidColorBrush(Colors.White) };
        title.IsTextTrimmedChanged += (_, _) => ToolTipService.SetToolTip(title, title.IsTextTrimmed ? title.Text : null); // full name on hover only when cut
        text.Children.Add(title);
        // "Onde você parou": the player's own note for this game replaces the tagline (no empty space without a note).
        var note = game is null ? null : MainWindow.Shell?.Resume.Get(Lotus.Core.Diary.DiaryGames.KeyFor(game));
        if (Compact) { }
        else if (note is not null) text.Children.Add(ResumeBlock(t, note));
        else if (game is null) text.Children.Add(new TextBlock { Text = t["HcEmptyBody"], FontSize = 18, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromArgb(0xE6, 255, 240, 246)) });
        if (game is { LastPlayed: not null } && !Compact) // when it was last played and for how long (only what is known)
            text.Children.Add(new TextBlock { Text = When(t, game.LastPlayed) + (GameCard.HoursOf?.Invoke(game) is { } hours ? "  ·  " + hours : ""), FontSize = 17, Foreground = new SolidColorBrush(Color.FromArgb(0xE6, 255, 240, 246)) });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, Compact ? 4 : 10, 0, 0) };
        Button? play = null;
        if (game is not null && games is not null)
        {
            buttons.Children.Add(HomeMotion.Big(HomeMotion.Button(t[note is null || Compact ? "GiPlay" : "RnContinue"], "", primary: true, () => { UiSound.Play(UiSound.Cue.Open); games.Play(game); }), primary: true));
            if (game.CanLaunch || Compact) play = (Button)buttons.Children[0];
            var details = HomeMotion.Button(t["GiDetails"], "", primary: false, () => DetailsRequested?.Invoke(this, game)); HomeMotion.Big(details, primary: false); HomeMotion.OnPhoto(details); Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(details, "continue-details"); buttons.Children.Add(details);
            if (note is not null && !Compact)
            {
                Button? view = null;
                view = HomeMotion.Button(t["RnView"], "\uE8A4", primary: false, () => ShowNote(view!, t, game, note));
                HomeMotion.Big(view, primary: false); HomeMotion.OnPhoto(view);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(view, "continue-resume");
                buttons.Children.Add(view);
            }
        }
        else if (games is not null)
            buttons.Children.Add(HomeMotion.Button(t["HomeRescan"], "", primary: true, async () => { await games.RefreshAsync(); Show(vm); }));
        text.Children.Add(buttons);
        root.Children.Add(text);
        HomeMotion.Rise(text);
        if (picturesOf != (game?.Key ?? "")) finding = FindPicturesAsync(game);
        if (game is not null) _ = WearAsync(drawing, finding, game.CoverPath, ink, play, fade);
        else if (Bleed) PageChanged?.Invoke(this, page);
    }
    private static LinearGradientBrush Fade(Color page) => ThemePalette.Element == ElementTheme.Light
        // Light page: the pale color starts under the words and buttons, which stay on the dark photo.
        ? HomeMotion.Gradient(new(0, 0), new(0, 1), (0.82, Color.FromArgb(0, page.R, page.G, page.B)), (0.95, Color.FromArgb(0xD9, page.R, page.G, page.B)), (1, page))
        : HomeMotion.Gradient(new(0, 0), new(0, 1), (0.4, Color.FromArgb(0, page.R, page.G, page.B)), (0.78, Color.FromArgb(0xD9, page.R, page.G, page.B)), (1, page));
    // ---- The game's pictures behind the words ----
    // Its wide key art, then the screenshots the Game list shows, one at a time (the next is loaded only when its turn
    // comes and the last one is freed). They stop when Home is off screen, Lotus is not in front or motion is reduced.
    private readonly Grid host = new();
    private readonly Image lotus = new() { Stretch = Stretch.UniformToFill };
    private readonly ArtStage stage = new() { Full = true, FadeMs = 900 };
    private static readonly TimeSpan SlideTime = TimeSpan.FromSeconds(10);
    private string? picturesOf; // the game whose pictures are on stage
    private Task<string?> finding = Task.FromResult<string?>(null); // its first picture, which gives the page its color
    private IReadOnlyList<string> slides = [];
    private int slide;
    private bool coverShown;
    private DateTime askedAt;
    private Image? poster;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? slideTimer;

    private async Task<string?> FindPicturesAsync(GameEntry? game)
    {
        var key = picturesOf = game?.Key ?? ""; askedAt = DateTime.UtcNow;
        StopSlides(); slides = []; slide = 0; coverShown = false; stage.SoftPixels = 0;
        if (poster is not null) { host.Children.Remove(poster); poster = null; }
        if (game is null) { lotus.Visibility = Visibility.Visible; stage.Show(null, false); return null; }
        IReadOnlyList<string> found = [];
        try
        {
            if (MainWindow.Shell?.Catalog is { } catalog)
                found = await Task.Run(async () => await Lotus.Core.Catalog.GamePictures.FindAsync(catalog, game, await Lotus.Infrastructure.Games.StoreArt.BannerAsync(game.Key, game.Store == GameStores.Steam ? game.Id : null)));
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Home pictures"); }
        if (picturesOf != key) return null; // another game took the page meanwhile
        slides = found;
        if (slides.Count == 0) { ShowCover(); return null; }
        slide = Motion.Enabled ? 0 : DateTime.Today.DayOfYear % slides.Count; // reduced motion: one picture a day, still
        stage.SetDrifting(!Compact && Motion.Active);
        ShowSlide();
        StartSlides();
        return slides[slide];
    }
    private void ShowSlide() => stage.Show(slides[slide], Motion.Enabled, [.. slides.Skip(slide + 1), .. slides.Take(slide)]);

    // No big picture anywhere: the cover is small, so it is never stretched. A soft wash of its colors fills the
    // background and the cover itself stands on the right at its real size.
    private void ShowCover()
    {
        if (coverShown) return;
        coverShown = true; StopSlides(); slides = [];
        if (shown?.Games?.LastPlayed()?.CoverPath is not { Length: > 0 } cover) { lotus.Visibility = Visibility.Visible; return; }
        stage.SoftPixels = 96; stage.Show(cover, Motion.Enabled);
        if (Compact || !Uri.TryCreate(cover, UriKind.Absolute, out var uri)) return;
        poster = new Image { Width = 230, Height = 345, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = PosterMargin(), IsHitTestVisible = false, Source = new BitmapImage(uri) { DecodePixelWidth = 460 } };
        poster.Visibility = ActualWidth is > 0 and < 1000 ? Visibility.Collapsed : Visibility.Visible; // narrow: the words need the room
        host.Children.Add(poster);
    }
    private Thickness PosterMargin() => new(0, 60, edge + 24, 0);

    private void StartSlides()
    {
        StopSlides();
        if (Compact || slides.Count < 2 || !Motion.Enabled || !IsLoaded) return;
        slideTimer = DispatcherQueue.CreateTimer(); slideTimer.Interval = SlideTime; slideTimer.Tick += OnSlide; slideTimer.Start();
    }
    private void StopSlides()
    {
        if (slideTimer is null) return;
        slideTimer.Stop(); slideTimer.Tick -= OnSlide; slideTimer = null;
    }
    private void OnSlide(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        if (MainWindow.Shell?.InFront != true || slides.Count < 2) return;
        slide = (slide + 1) % slides.Count;
        ShowSlide();
    }

    // The page wears the color of the game's art: the eyebrow, Jogar and (on Home) the background behind everything.
    // Grey or missing art keeps the theme's colors; high contrast is never touched.
    public event EventHandler<Color>? PageChanged;
    private async Task WearAsync(string drawing, Task<string?> picture, string? cover, SolidColorBrush ink, Button? play, Rectangle fade)
    {
        try
        {
            if (!ArtColor.Allowed) return;
            var art = await picture;
            var color = await ArtColor.OfAsync(art) ?? (cover != art ? await ArtColor.OfAsync(cover) : null);
            if (drawing != drawn) return; // another game is on screen by now
            if (color is not { } c) { if (Bleed) PageChanged?.Invoke(this, PageColor()); return; }
            ink.Color = ArtPalette.OnArt(c).ToColor();
            if (play is not null) ArtColor.Dress(play, c);
            if (!Bleed) return;
            var text = ((SolidColorBrush)Application.Current.Resources["MainTextBrush"]).Color.ToTheme();
            var page = ArtPalette.Page(c, PageColor().ToTheme(), text, ThemePalette.Element == ElementTheme.Light).ToColor();
            fade.Fill = Fade(page);
            PageChanged?.Invoke(this, page);
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Art color on Home"); }
    }

    // The opaque page color under Home (the theme canvas); SectionPage uses it as Home's background.
    public static Color PageColor() => Application.Current.Resources["WindowBrush"] is SolidColorBrush b ? Color.FromArgb(255, b.Color.R, b.Color.G, b.Color.B) : Color.FromArgb(255, 18, 9, 15);
    private SectionViewModel? shown;
    private string? drawn;
    private void OnNotes(object? sender, string key) => DispatcherQueue.TryEnqueueSafe(() => { if (shown is { } v && IsLoaded) Show(v); });

    // Compact "Onde você parou" block on the photo hero: two lines at most, the full note in "Ver anotação".
    private static FrameworkElement ResumeBlock(ITextCatalog t, Lotus.Core.Diary.ResumeNote note)
    {
        var box = new StackPanel { Spacing = 3 };
        box.Children.Add(new TextBlock { Text = t["RnHomeEyebrow"].ToUpperInvariant(), FontSize = 12, CharacterSpacing = 120, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromArgb(255, 0xF5, 0x8B, 0xB7)) });
        box.Children.Add(new TextBlock { Text = "\u201C" + note.Text.ReplaceLineEndings(" ") + "\u201D", FontSize = 18, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = new SolidColorBrush(Color.FromArgb(0xF2, 255, 244, 248)) });
        return new Border { Child = box, Padding = new Thickness(14, 8, 14, 10), CornerRadius = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Left,
            Background = new SolidColorBrush(Color.FromArgb(0x66, 18, 9, 15)), BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, 0xF5, 0x8B, 0xB7)), BorderThickness = new Thickness(1.5, 0, 0, 0) };
    }

    // The whole note without leaving Home, with a shortcut to edit it in the diary.
    private static void ShowNote(FrameworkElement anchor, ITextCatalog t, GameEntry game, Lotus.Core.Diary.ResumeNote note)
    {
        var panel = new StackPanel { Spacing = 8, MaxWidth = 380, Padding = new Thickness(4) };
        panel.Children.Add(new TextBlock { Text = t["RnTitle"], FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 14 });
        panel.Children.Add(new TextBlock { Text = note.Text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 14 });
        panel.Children.Add(new TextBlock { Text = t.Format("RnUpdated", note.Updated.LocalDateTime.ToString("g", System.Globalization.CultureInfo.GetCultureInfo(t.Language))), FontSize = 12, Opacity = 0.7 });
        var flyout = new Flyout { Content = panel };
        var edit = new Button { Content = t["RnEdit"], Style = (Style)Application.Current.Resources["SoftButtonStyle"], Margin = new Thickness(0, 4, 0, 0) };
        edit.Click += (_, _) => { flyout.Hide(); if (MainWindow.Shell is { } shell) shell.OpenDiaryEditor(shell.Diary.Get(Lotus.Core.Diary.DiaryGames.KeyFor(game)) ?? Lotus.Core.Diary.DiaryGames.FromGame(game)); };
        panel.Children.Add(edit);
        flyout.ShowAt(anchor);
    }

    // "hoje", "ontem", "há 3 dias" for the middle of a sentence.
    public static string Ago(ITextCatalog t, DateTimeOffset at)
    {
        var days = (DateTimeOffset.Now.Date - at.ToLocalTime().Date).Days;
        return days <= 0 ? t["HsToday"] : days == 1 ? t["HsYesterday"] : t.Format("HsDaysAgo", days);
    }
    private static string When(ITextCatalog t, DateTimeOffset? at)
    {
        if (at is not { } d) return t["HcNeverDate"];
        var days = (DateTimeOffset.Now.Date - d.ToLocalTime().Date).Days;
        return days <= 0 ? t["HcToday"] : days == 1 ? t["HcYesterday"] : t.Format("HcDaysAgo", days);
    }
}

// Home, part 2: "PC readiness" — a live 0–100 ring, the one thing holding the PC back, and where to fix it.
public sealed partial class ReadinessCard : UserControl
{
    private readonly Border card;
    private readonly Microsoft.UI.Xaml.Shapes.Path arc = new() { StrokeThickness = Stroke - 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    private readonly RadialGradientBrush glow = new();
    private readonly Ellipse tip = new() { Width = 12, Height = 12, Fill = new SolidColorBrush(Color.FromArgb(255, 255, 250, 252)) };
    private readonly Ellipse tipHalo = new() { Width = 30, Height = 30 };
    private int colorState = -1; private Color colorKey;
    private readonly TextBlock score = new() { FontSize = 76, FontWeight = Microsoft.UI.Text.FontWeights.Black, CharacterSpacing = -40, HorizontalAlignment = HorizontalAlignment.Center, LineHeight = 74, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
    private readonly TextBlock eyebrow = new() { FontSize = 12, CharacterSpacing = 160, FontWeight = Microsoft.UI.Text.FontWeights.Bold };
    private readonly TextBlock headline = new() { FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap };
    private int pillState = -1;
    private readonly TextBlock advice = new() { FontSize = 14, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock facts = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock summary = new() { FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
    private readonly Button action = new();
    private SectionViewModel? vm;
    private double shown = -1;
    private static bool scanned; // the Tools scan feeds this card once per session, not on every visit
    private string target = "optimize";
    public event EventHandler<string>? NavigateRequested;
    private const double Ring = 196, Stroke = 14;

    // Visual 3.0: the readiness number is the centerpiece of Home — a big ring in the state's color
    // beside one short sentence and what to do. It follows the theme.
    public ReadinessCard()
    {
        var res = Application.Current.Resources;
        advice.Foreground = facts.Foreground = summary.Foreground = (Brush)res["MutedBrush"];
        // Premium ring (visual 3.0): thin translucent track, the arc in the state's gradient, a bright dot at its tip and a radial glow behind the number. Colors follow the theme and the state.
        var ring = new Grid { Width = Ring, Height = Ring, HorizontalAlignment = HorizontalAlignment.Center };
        glow.GradientStops.Add(new GradientStop { Offset = 0 }); glow.GradientStops.Add(new GradientStop { Offset = 1 });
        ring.Children.Add(new Ellipse { Fill = glow, Margin = new Thickness(14) });
        ring.Children.Add(new Ellipse { Stroke = (Brush)res["SubtleBrush"], StrokeThickness = Stroke - 4, Margin = new Thickness(2) });
        ring.Children.Add(arc);
        var tipLayer = new Canvas { Width = Ring, Height = Ring, IsHitTestVisible = false };
        tipLayer.Children.Add(tipHalo); tipLayer.Children.Add(tip);
        ring.Children.Add(tipLayer);
        var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 2 };
        center.Children.Add(score);
        ring.Children.Add(center);
        ApplyColors(0);
        eyebrow.Foreground = (Brush)res["MutedBrush"];
        action.Style = (Style)res["SoftButtonStyle"]; action.HorizontalAlignment = HorizontalAlignment.Left; action.MinHeight = 40; // one main button on Home: Jogar
        action.Click += (_, _) => NavigateRequested?.Invoke(this, target);
        // The ring sits in a Viewbox so the compact layout (narrow window) can shrink it whole, text included.
        ringBox = new Viewbox { Child = ring, Width = Ring, Height = Ring, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        headline.FontSize = 22; headline.FontWeight = Microsoft.UI.Text.FontWeights.Bold; headline.TextWrapping = TextWrapping.Wrap;
        details.Children.Add(headline); details.Children.Add(advice); details.Children.Add(facts); details.Children.Add(action);
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); body.ColumnDefinitions.Add(new ColumnDefinition());
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.Children.Add(eyebrow); body.Children.Add(ringBox); body.Children.Add(details);
        SetCompact(false);
        card = new Border
        {
            Padding = new Thickness(24), CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(1), Child = body,
            Background = (Brush)res["CardBrush"], BorderBrush = (Brush)res["CardBorderBrush"],
        };
        Motion.SetHover(card, 1.01);
        Content = card;
        Unloaded += (_, _) => { if (vm?.Monitoring is { } m) m.Updated -= OnUpdated; };
    }

    private readonly Grid body = new() { RowSpacing = 16, ColumnSpacing = 20 };
    private readonly StackPanel details = new() { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
    private readonly Viewbox ringBox;
    // The ring stays beside the words; a narrow window only makes it smaller.
    public void SetCompact(bool compact)
    {
        ringBox.Width = ringBox.Height = compact ? 112 : 148;
        Grid.SetColumnSpan(eyebrow, 2); Grid.SetRow(ringBox, 1); Grid.SetRow(details, 1); Grid.SetColumn(details, 1);
        ringBox.VerticalAlignment = VerticalAlignment.Center;
    }

    public async void Attach(SectionViewModel model)
    {
        vm = model;
        eyebrow.Text = model.Text["RdEyebrow"].ToUpperInvariant();
        if (model.Monitoring is { } m) { m.Updated -= OnUpdated; m.Updated += OnUpdated; }
        Render();
        // Heavy apps and disk space come from Ferramentas (read-only scan), once per session.
        if (!scanned && model.Tools is { Busy: false } tools) { scanned = true; try { await tools.RefreshAsync(); } catch (Exception ex) { Serilog.Log.Warning(ex, "Readiness tools scan"); } Render(); }
    }

    // Live and cheap: the shared telemetry loop (~1 s, only while Home is visible) drives the card; every 5th sample the
    // heavy app's memory is re-read from its known process ids (no full scan). The card repaints only on a real change.
    private int ticks;
    private (string Name, long Bytes)? heavyLive;
    private string lastSignature = "";
    private void OnUpdated(object? sender, EventArgs e)
    {
        if (++ticks % 5 == 0 && vm?.Tools?.Apps.OrderByDescending(a => a.App.Bytes).FirstOrDefault() is { } top)
        {
            var pids = top.App.Pids; var name = top.Name;
            _ = Task.Run(() =>
            {
                long bytes = 0;
                foreach (var pid in pids) { try { using var proc = System.Diagnostics.Process.GetProcessById(pid); bytes += proc.WorkingSet64; } catch (ArgumentException) { } catch (InvalidOperationException) { } }
                DispatcherQueue.TryEnqueueSafe(() => { heavyLive = bytes > 0 ? (name, bytes) : (name, 0); Render(); });
            });
        }
        DispatcherQueue.TryEnqueueSafe(Render);
    }
    // Called after Liberar memória / Check-up / applying a profile: read again now instead of waiting for the cycle.
    public void RefreshNow() { heavyLive = null; lastSignature = ""; Render(); }

    private void Pill(ITextCatalog t, int state)
    {
        headline.Text = t[state switch { 0 => "RdPillReady", 1 => "RdPillAlmost", _ => "RdPillAttention" }];
        if (state == pillState) return;
        pillState = state;
        headline.Foreground = (Brush)Application.Current.Resources[state switch { 0 => "SuccessBrush", 1 => "WarningBrush", _ => "ErrorBrush" }];
    }

    private void Render()
    {
        if (vm is null) return;
        var t = vm.Text;
        var heavy = heavyLive is { } live ? (live.Bytes > 0 ? live : null) : vm.Tools?.Apps.OrderByDescending(a => a.App.Bytes).Select(a => ((string Name, long Bytes)?)(a.Name, a.App.Bytes)).FirstOrDefault();
        var r = PcReadiness.From(vm.Monitoring?.Snapshot, heavy, vm.Tools?.DiskTip.Length > 0);
        // Repaint only when something visible changes (score, issue, 1% steps, 100 MB steps, language or theme).
        var theme = Application.Current.Resources["RoseBrush"] is SolidColorBrush tb ? tb.Color : default;
        var signature = $"{r.Score}|{r.Issue}|{Math.Round(r.MemoryPercent ?? -1)}|{Math.Round(r.CpuPercent ?? -1)}|{Math.Round(r.GpuTemp ?? -1)}|{r.HeavyApp}|{r.HeavyBytes / (100L << 20)}|{t.Language}|{theme}";
        if (signature == lastSignature) return;
        lastSignature = signature;
        var state = r.Score >= 85 ? 0 : r.Score >= 65 ? 1 : 2;
        Pill(t, state);
        ApplyColors(state);
        (advice.Text, target, action.Content) = r.Issue switch
        {
            ReadinessIssue.Memory => (t["RdMemory"], "tools:checkup", t["RdFreeMemory"]),
            ReadinessIssue.HeavyApps => (t.Format("RdHeavy", r.HeavyApp ?? "?", vm.Tools?.Size(r.HeavyBytes) ?? ""), "tools:checkup", t["RdFreeMemory"]),
            ReadinessIssue.Cpu => (t["RdCpu"], "performance", t["RdSeeLive"]),
            ReadinessIssue.GpuHot => (t["RdGpuHot"], "performance", t["RdSeeLive"]),
            ReadinessIssue.Disk => (t["RdDisk"], "tools", t["RdCleanDisk"]),
            _ => (t["RdAllClear"], "tools:checkup", t["RdDetails"]),
        };
        var parts = new List<string>();
        if (r.MemoryPercent is { } mem) parts.Add(t.Format("RdFactMem", Math.Round(mem)));
        if (r.CpuPercent is { } cpu) parts.Add(t.Format("RdFactCpu", Math.Round(cpu)));
        if (r.GpuTemp is { } temp) parts.Add(t.Format("RdFactGpu", Math.Round(temp)));
        facts.Text = parts.Count == 0 ? t["RdWaiting"] : string.Join("   ·   ", parts);
        summary.Text = vm.Guided?.ReadySummary ?? "";
        var more = string.Join("\n", new[] { facts.Text, summary.Text }.Where(x => x.Length > 0));
        ToolTipService.SetToolTip(card, more.Length > 0 ? more : null);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(card, more);
        Animate(r.Score);
    }

    // The ring sweeps and the number counts to the new score.
    private void Animate(int value)
    {
        if (Math.Abs(shown - value) < 1) return;
        var from = shown < 0 ? 0 : shown; shown = value;
        void Step(double p)
        {
            var v = from + (value - from) * p;
            score.Text = Math.Round(v).ToString();
            arc.Data = ArcGeometry(v / 100);
            PlaceTip(v / 100);
        }
        Step(0);
        Motion.Tween(arc, TimeSpan.FromMilliseconds(700), Step, Motion.EaseOutQuart);
    }
    // The bright dot rides the end of the arc.
    private void PlaceTip(double fraction)
    {
        fraction = Math.Clamp(fraction, 0.001, 0.999);
        const double r = (Ring - Stroke) / 2, c = Ring / 2; var angle = fraction * 2 * Math.PI - Math.PI / 2;
        double x = c + r * Math.Cos(angle), y = c + r * Math.Sin(angle);
        Canvas.SetLeft(tip, x - tip.Width / 2); Canvas.SetTop(tip, y - tip.Height / 2);
        Canvas.SetLeft(tipHalo, x - tipHalo.Width / 2); Canvas.SetTop(tipHalo, y - tipHalo.Height / 2);
    }
    // Arc, glow, number and tip take the theme's colors when ready; amber when almost; rose-crimson when it needs attention.
    private void ApplyColors(int state)
    {
        var res = Application.Current.Resources;
        var rose = res["RoseBrush"] is SolidColorBrush rb ? rb.Color : Color.FromArgb(255, 0xF2, 0x7B, 0xA8);
        static Color Tone(string key, double k) => Application.Current.Resources[key] is SolidColorBrush b ? Color.FromArgb(255, (byte)(b.Color.R * k), (byte)(b.Color.G * k), (byte)(b.Color.B * k)) : Color.FromArgb(255, 0x7F, 0xD1, 0xA8);
        if (state == colorState && rose == colorKey) return;
        colorState = state; colorKey = rose;
        var (a, b, c) = state switch
        {
            0 => (Tone("SuccessBrush", 0.72), Tone("SuccessBrush", 0.88), Tone("SuccessBrush", 1)),
            1 => (Color.FromArgb(255, 0xE0, 0x8A, 0x3C), Color.FromArgb(255, 0xF0, 0xB0, 0x5E), Color.FromArgb(255, 0xF7, 0xD3, 0x8E)),
            _ => (Color.FromArgb(255, 0xC2, 0x18, 0x5B), Color.FromArgb(255, 0xE5, 0x48, 0x7E), Color.FromArgb(255, 0xF2, 0x7B, 0xA8)),
        };
        arc.Stroke = HomeMotion.Gradient(new(0, 0), new(1, 1), (0, a), (0.55, b), (1, c));
        glow.GradientStops[0].Color = Color.FromArgb(0x59, b.R, b.G, b.B); glow.GradientStops[1].Color = Color.FromArgb(0, b.R, b.G, b.B);
        tipHalo.Fill = new RadialGradientBrush { GradientStops = { new GradientStop { Color = Color.FromArgb(0xB3, c.R, c.G, c.B), Offset = 0 }, new GradientStop { Color = Color.FromArgb(0, c.R, c.G, c.B), Offset = 1 } } };
        score.Foreground = (Brush)res["MainTextBrush"];
    }
    private static Geometry ArcGeometry(double fraction)
    {
        fraction = Math.Clamp(fraction, 0.001, 0.999);
        const double r = (Ring - Stroke) / 2, c = Ring / 2; var angle = fraction * 2 * Math.PI - Math.PI / 2;
        var end = new Windows.Foundation.Point(c + r * Math.Cos(angle), c + r * Math.Sin(angle));
        var figure = new PathFigure { StartPoint = new Windows.Foundation.Point(c, c - r), IsClosed = false };
        figure.Segments.Add(new ArcSegment { Point = end, Size = new Windows.Foundation.Size(r, r), IsLargeArc = fraction > 0.5, SweepDirection = SweepDirection.Clockwise });
        var g = new PathGeometry(); g.Figures.Add(figure); return g;
    }
}

// Shared bits for the Home cards (compositor animations, all off with Reduce motion).
internal static class HomeMotion
{
    public static Button Button(string label, string glyph, bool primary, Action onClick)
    {
        var b = new Button { Style = (Style)Application.Current.Resources[primary ? "PrimaryButtonStyle" : "SoftButtonStyle"], MinHeight = 44 };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 14 }); row.Children.Add(new TextBlock { Text = label });
        b.Content = row; b.Click += (_, _) => onClick();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, label); // screen readers read the label, not the icon
        return b;
    }
    // Secondary buttons over the dark cover art: the same dark glass in every theme (a light theme's soft
    // button would put white-on-pale or dark-on-dark text on the photo).
    public static void OnPhoto(Button b)
    {
        static SolidColorBrush B(byte a, byte r, byte g, byte bl) => new(Color.FromArgb(a, r, g, bl));
        b.Resources["ButtonBackground"] = B(0x8C, 0x14, 0x0C, 0x12);
        b.Resources["ButtonBackgroundPointerOver"] = B(0xB3, 0x2A, 0x18, 0x24);
        b.Resources["ButtonBackgroundPressed"] = B(0xCC, 0x0E, 0x08, 0x0C);
        b.Resources["ButtonBackgroundDisabled"] = B(0x59, 0x14, 0x0C, 0x12);
        b.Resources["ButtonForeground"] = b.Resources["ButtonForegroundPointerOver"] = b.Resources["ButtonForegroundPressed"] = B(0xFF, 0xFF, 0xF4, 0xF8);
        b.Resources["ButtonForegroundDisabled"] = B(0x99, 0xFF, 0xF4, 0xF8);
        b.Resources["ButtonBorderBrush"] = b.Resources["ButtonBorderBrushPointerOver"] = b.Resources["ButtonBorderBrushPressed"] = B(0x40, 0xFF, 0xFF, 0xFF);
        b.Foreground = (SolidColorBrush)b.Resources["ButtonForeground"];
    }
    // Hero buttons: taller, rounder; the primary one a little larger.
    public static Button Big(Button b, bool primary)
    {
        b.MinHeight = 52; b.CornerRadius = new CornerRadius(14);
        if (primary) { b.Padding = new Thickness(28, 10, 28, 10); b.FontSize = 16; }
        return b;
    }
    public static void Fade(UIElement e, double to, int ms)
    {
        if (!Motion.Active) { e.Opacity = to; return; }
        var a = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation { To = to, Duration = TimeSpan.FromMilliseconds(ms) };
        var sb = new Microsoft.UI.Xaml.Media.Animation.Storyboard(); Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(a, e); Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(a, "Opacity"); sb.Children.Add(a); sb.Begin();
    }
    // Slow push-in on the art, origin bound to the real size.
    public static void Drift(UIElement e)
    {
        if (!Motion.Active) return;
        var v = ElementCompositionPreview.GetElementVisual(e); var c = v.Compositor;
        v.StartAnimation("CenterPoint", c.CreateExpressionAnimation("Vector3(this.Target.Size.X * 0.65, this.Target.Size.Y * 0.5, 0)"));
        var a = c.CreateVector3KeyFrameAnimation(); a.InsertKeyFrame(0, new(1.0f, 1.0f, 1)); a.InsertKeyFrame(1, new(1.08f, 1.08f, 1));
        a.Duration = TimeSpan.FromSeconds(20); a.Direction = Microsoft.UI.Composition.AnimationDirection.Alternate; a.IterationBehavior = Microsoft.UI.Composition.AnimationIterationBehavior.Forever;
        v.StartAnimation("Scale", a);
    }
    public static void Rise(UIElement e)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(e, true);
        if (!Motion.Active) return;
        var v = ElementCompositionPreview.GetElementVisual(e); var c = v.Compositor;
        var ease = c.CreateCubicBezierEasingFunction(new(0.05f, 0.7f), new(0.1f, 1f));
        var a = c.CreateVector3KeyFrameAnimation(); a.InsertKeyFrame(0, new(0, 18, 0)); a.InsertKeyFrame(1, Vector3.Zero, ease); a.Duration = TimeSpan.FromMilliseconds(600);
        var f = c.CreateScalarKeyFrameAnimation(); f.InsertKeyFrame(0, 0); f.InsertKeyFrame(1, 1, ease); f.Duration = TimeSpan.FromMilliseconds(600);
        v.StartAnimation("Translation", a); v.StartAnimation("Opacity", f);
    }
    public static LinearGradientBrush Gradient(Windows.Foundation.Point from, Windows.Foundation.Point to, params (double Offset, Color Color)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = from, EndPoint = to };
        foreach (var (o, col) in stops) b.GradientStops.Add(new GradientStop { Offset = o, Color = col });
        return b;
    }
}
