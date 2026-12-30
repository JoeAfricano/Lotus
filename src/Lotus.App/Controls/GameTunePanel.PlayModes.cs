using Lotus.Core.Games;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Lotus.App.Controls;

// "Escolha seu tipo de jogo" (José, 28/11/2026): Modo PC, Modo Console and Personalizado as large cards in the style of the
// welcome screen, each saying what it changes. "Desejo usar FrameGen neste jogo" redraws the cards for frame generation.
// Personalizado opens the detailed Modo Console settings in their own view ("aba") inside the panel.
public sealed partial class GameTunePanel
{
    private bool customOpen;
    private string? previewMode; // the mode shown in the large panel above the cards; set again each time the window opens

    // Premium concept (José, 29/11/2026): a header with a quick switch, a large panel for the mode in focus (screen rate,
    // RivaTuner, the frame-time target drawn from the cap) and three compact cards below. Looking at a mode changes nothing;
    // only the card buttons apply. The frame-time line is the target computed from the cap, never a forecast or a measurement.
    private async Task<UIElement> PlayModesAsync(GamesViewModel.GameTune t)
    {
        var model = vm!; var game = card!.Game; var text = model.Text; var info = t.LowLatency;
        var vrr = t.Settings.Recommendation.AdaptiveSync; var nvidia = info?.Nvidia == true;
        var (maxHz, maxRate) = await model.MaxRateAsync();
        var current = PlayModes.Current(model.PrefsFor(game));
        previewMode ??= current ?? PlayModes.Pc;
        var rose = A(C("RoseBrush"), 255); var main = A(C("MainTextBrush"), 255);
        var root = new StackPanel { Spacing = 16 };
        var header = new Grid { ColumnSpacing = 16, RowSpacing = 10 };
        header.ColumnDefinitions.Add(new ColumnDefinition()); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var dot = new Grid { Width = 22, Height = 22, VerticalAlignment = VerticalAlignment.Center };
        dot.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Fill = new RadialGradientBrush { GradientStops = { new GradientStop { Color = A(rose, 0x88), Offset = 0 }, new GradientStop { Color = A(rose, 0), Offset = 1 } } } });
        dot.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 9, Height = 9, Fill = new SolidColorBrush(rose) });
        var titles = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = text["PmHeaderEyebrow"].ToUpperInvariant(), FontSize = 11, CharacterSpacing = 180, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(A(rose, 0xCC)) });
        titles.Children.Add(new TextBlock { Text = text["PmHeading"], FontSize = 21, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; titleRow.Children.Add(dot); titleRow.Children.Add(titles);
        header.Children.Add(titleRow);
        var segHost = new Border { VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(segHost, 1); header.Children.Add(segHost);
        header.SizeChanged += (_, e) =>
        {
            // On a narrow window the switch goes under the title.
            var narrow = e.NewSize.Width < 620;
            Grid.SetColumn(segHost, narrow ? 0 : 1); Grid.SetRow(segHost, narrow ? 1 : 0);
        };
        root.Children.Add(header);
        root.Children.Add(Caption(text["PmIntro"]));
        var heroHost = new Border();
        AutomationProperties.SetAutomationId(heroHost, "tune-mode-hero");
        root.Children.Add(heroHost);
        var grid = new Grid { ColumnSpacing = 14 };
        for (var i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        var fgBox = new CheckBox { Content = text["PmUseFrameGen"], IsChecked = model.PrefsFor(game).UseFrameGen, IsEnabled = !t.Running };
        AutomationProperties.SetAutomationId(fgBox, "tune-mode-framegen");
        var fgNote = new TextBlock { Visibility = Visibility.Collapsed, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Res("RoseBrush"), TextWrapping = TextWrapping.Wrap };
        void Fill()
        {
            grid.Children.Clear();
            var fg = fgBox.IsChecked == true;
            string[] modes = [PlayModes.Pc, PlayModes.Console, PlayModes.Custom];
            var plans = modes.ToDictionary(m => m, m => CardPlan(m, current == m, fg, nvidia, vrr, maxHz, maxRate));
            for (var i = 0; i < modes.Length; i++)
            {
                var mode = modes[i];
                var tile = ModeCard(t, mode, plans[mode], current == mode, previewMode == mode, fg, vrr, () => { previewMode = mode; Fill(); }, on => _ = SwitchFrameGenAsync(mode, on));
                Grid.SetColumn(tile, i); grid.Children.Add(tile);
            }
            segHost.Child = Segmented(modes, m => { previewMode = m; Fill(); });
            heroHost.Child = Hero(previewMode!, plans, current);
        }
        // The on/off switch on the Modo PC/Console cards (José, 30/12/2026): the same choice as the box below. On the card in
        // use the mode is applied again with the new choice (with the usual confirmation); a "no" puts the switch back.
        async Task SwitchFrameGenAsync(string mode, bool on)
        {
            fgBox.IsChecked = on; SaveFrameGen();
            if (current == mode && !await ChooseModeAsync(mode, on)) { fgBox.IsChecked = !on; SaveFrameGen(); }
        }
        void SaveFrameGen()
        {
            // Only the choice is saved here; the cards redraw and nothing in RivaTuner or the screen changes until a card is chosen.
            model.SetUseFrameGen(game, fgBox.IsChecked == true);
            info = info is null ? null : info with { UsesFrameGen = fgBox.IsChecked == true };
            if (tune is not null) tune = tune with { LowLatency = info };
            Fill();
            // A mode already in use keeps its RivaTuner/driver plan until it is applied again with the new choice.
            fgNote.Text = current is not null ? text["PmFrameGenReapply"] : "";
            fgNote.Visibility = fgNote.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        fgBox.Click += (_, _) => SaveFrameGen();
        Fill();
        Motion.SetStagger(grid, true);
        root.Children.Add(grid);
        if (t.Tech.FrameGen || model.PrefsFor(game).UseFrameGen)
        {
            // A strip under the cards (José's sketch): the FrameGen choice with what it does.
            var strip = new Grid { ColumnSpacing = 14 };
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); strip.ColumnDefinitions.Add(new ColumnDefinition());
            strip.Children.Add(new FontIcon { Glyph = "", FontSize = 18, Foreground = Res("RoseBrush"), VerticalAlignment = VerticalAlignment.Center });
            var words = new StackPanel { Spacing = 2 }; words.Children.Add(fgBox); words.Children.Add(Caption(text["PmFrameGenHint"])); words.Children.Add(fgNote);
            Grid.SetColumn(words, 1); strip.Children.Add(words);
            root.Children.Add(new Border { Padding = new Thickness(18, 12, 18, 12), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1),
                Background = Res("AccentSoftBrush"), BorderBrush = Res("CardBorderBrush"), Child = strip });
        }
        if (t.Running) root.Children.Add(Caption(text["GpCloseFirst"]));
        return root;
    }

    // What each card shows: rate, cap and pacing for Modo PC/Console; the saved plan (or nothing) for Personalizado.
    private sealed record CardView(PlayModes.Plan? Plan, GamePresentationPrefs? Saved, string? Pacing)
    {
        public double Cap => Plan?.Cap ?? (Saved is { Cap: > 0 } s ? s.Cap : 0);
    }
    private CardView CardPlan(string mode, bool inUse, bool frameGen, bool nvidia, bool vrr, int maxHz, double maxRate)
    {
        var prefs = vm!.PrefsFor(card!.Game);
        if (mode == PlayModes.Custom)
        {
            // An automatic cap shows the cap RivaTuner really got when Personalizado is in use (same number as the window's top).
            var saved = GamesViewModel.SavedCustom(prefs);
            if (saved is { Cap: <= 0 } && inUse && prefs.Presentation.Cap > 0) saved = saved with { Cap = prefs.Presentation.Cap };
            return new(null, saved, prefs.CustomPacing);
        }
        var plan = PlayModes.For(mode, maxHz, maxRate, frameGen, nvidia, vrr);
        // The card in use describes the limiter really saved for this game (a game set before 1.0.7 may keep front edge).
        if (inUse && prefs.Presentation.AppliedLimiter is { Length: > 0 } applied)
            plan = plan with { Pacing = applied switch { "responsive" => "reflex", "fgvsync" => "vsync-reflex", "fluid" => "front-edge", _ => plan.Pacing } };
        return new(plan.Hz > 0 ? plan : plan with { Cap = 0 }, null, null);
    }

    private System.Globalization.CultureInfo Culture => System.Globalization.CultureInfo.GetCultureInfo(vm!.Text.Language);
    private string Num(double v, string format = "0.##") => v.ToString(format, Culture);
    private string PacingText(CardView v)
    {
        var text = vm!.Text;
        if (v.Plan is { } p) return text["PmSync_" + p.Pacing switch { "reflex" => "responsive", "vsync-reflex" => "fgvsync", _ => "fluid" }];
        return v.Saved is { } s ? text["PmLim_" + (s.Limiter is "fluid" or "back" or "async" or "responsive" ? s.Limiter : "auto")] : text["PmHeroCustomSub"];
    }

    // The quick switch (segmented control): shows a mode in the large panel, applies nothing.
    private UIElement Segmented(string[] modes, Action<string> show)
    {
        var text = vm!.Text; var rose = A(C("RoseBrush"), 255); var main = A(C("MainTextBrush"), 255);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var m in modes)
        {
            var on = previewMode == m;
            var b = new Button { Content = text["PmTitle_" + m], FontSize = 12.5, Padding = new Thickness(14, 6, 14, 7), CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(on ? A(rose, 0x33) : A(main, 0)), BorderBrush = new SolidColorBrush(on ? A(rose, 0x5A) : A(main, 0)),
                Foreground = new SolidColorBrush(on ? main : A(main, 0xA6)), FontWeight = on ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal };
            AutomationProperties.SetAutomationId(b, "tune-mode-tab-" + m);
            b.Click += (_, _) => show(m);
            row.Children.Add(b);
        }
        return new Border { Padding = new Thickness(4), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(A(main, 0x08)), BorderBrush = new SolidColorBrush(A(main, 0x16)), Child = row };
    }

    // The large panel: the mode in focus on the left (in use or only a preview), its frame-time target on the right.
    private UIElement Hero(string mode, IReadOnlyDictionary<string, CardView> plans, string? current)
    {
        var text = vm!.Text; var v = plans[mode];
        var rose = A(C("RoseBrush"), 255); var gold = A(C("GoldBrush"), 255); var window = A(C("WindowBrush"), 255); var main = A(C("MainTextBrush"), 255);
        var dark = Luma(window) < 0.5;
        var surface = Mix(window, rose, 0.10);
        var left = new StackPanel { Spacing = 14, VerticalAlignment = VerticalAlignment.Center };
        var inUse = current == mode;
        var pill = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        pill.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(inUse ? rose : A(main, 0x80)), VerticalAlignment = VerticalAlignment.Center });
        pill.Children.Add(new TextBlock { Text = (inUse ? text.Format("PmHeroInUse", text["PmEyebrow_" + mode]) : text["PmHeroPreview"]).ToUpperInvariant(), FontSize = 11, CharacterSpacing = 60,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(inUse ? Mix(rose, main, 0.45) : A(main, 0xB0)) });
        left.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 14, 5), BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(inUse ? A(rose, 0x26) : A(main, 0x0A)), BorderBrush = new SolidColorBrush(inUse ? A(rose, 0x5A) : A(main, 0x1F)), Child = pill });
        var names = new StackPanel { Spacing = 6 };
        names.Children.Add(new TextBlock { Text = text["PmTitle_" + mode], FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        names.Children.Add(new TextBlock { Text = text["PmWhat_" + mode], FontSize = 13.5, Foreground = Res("MutedBrush"), TextWrapping = TextWrapping.Wrap });
        left.Children.Add(names);
        // The rate as a large metal-gradient number, RivaTuner's cap and pacing beside it.
        var metrics = new Grid { ColumnSpacing = 22, Margin = new Thickness(0, 4, 0, 0) };
        metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); metrics.ColumnDefinitions.Add(new ColumnDefinition());
        var screen = new StackPanel { Spacing = 0 };
        screen.Children.Add(Label11(text["PmScreen"]));
        var big = new TextBlock { FontSize = 54, FontWeight = Microsoft.UI.Text.FontWeights.Bold, LineHeight = 58,
            Foreground = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(0, 1),
                GradientStops = { new GradientStop { Color = main, Offset = 0.15 }, new GradientStop { Color = Mix(main, gold, 0.6), Offset = 0.7 }, new GradientStop { Color = rose, Offset = 1 } } } };
        var (rate, unit) = v.Plan is { Hz: > 0 } p ? (Num(p.Rate), " Hz")
            : v.Plan is not null ? ("—", " Hz")
            : v.Saved is { Hz: > 0 } s ? (Num(s.Hz), " Hz") : v.Saved is not null ? (text["PmAuto"], "") : (text["PmFree"], "");
        big.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = rate });
        if (unit.Length > 0) big.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = unit, FontSize = 18, Foreground = new SolidColorBrush(Mix(rose, main, 0.4)) });
        screen.Children.Add(big);
        metrics.Children.Add(screen);
        var divider = new Border { Width = 1, Height = 46, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 6), Background = new SolidColorBrush(A(main, 0x1A)) };
        Grid.SetColumn(divider, 1); metrics.Children.Add(divider);
        var riva = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 6) };
        riva.Children.Add(Label11("RivaTuner"));
        riva.Children.Add(new TextBlock { Text = v.Cap > 0 ? text.Format("PmFps", Num(v.Cap)) : v.Saved is not null ? text["PmAuto"] : text["PmTailored"], FontSize = 21, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        riva.Children.Add(new TextBlock { Text = PacingText(v), FontSize = 12, Foreground = new SolidColorBrush(Mix(rose, main, 0.25)), TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(riva, 2); metrics.Children.Add(riva);
        left.Children.Add(metrics);

        // Right: frame-time target on a faint grid, with the other modes as dashed reference lines.
        var panel = new StackPanel { Spacing = 10 };
        var top = new Grid { ColumnSpacing = 10 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); top.ColumnDefinitions.Add(new ColumnDefinition());
        top.Children.Add(new TextBlock { Text = text["PmPaceTitle"].ToUpperInvariant(), FontSize = 11, CharacterSpacing = 80, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(A(main, 0xA0)), VerticalAlignment = VerticalAlignment.Center });
        var tag = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 3), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(A(gold, 0x1F)), BorderBrush = new SolidColorBrush(A(gold, 0x45)),
            Child = new TextBlock { Text = v.Cap > 0 ? text.Format("PmPaceTag", Num(1000 / v.Cap, "0.00")) : text["PmPaceManual"], FontSize = 11.5, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Foreground = new SolidColorBrush(gold) } };
        Grid.SetColumn(tag, 1); top.Children.Add(tag);
        // José (29/11/2026): an illustration of what each mode aims for, clearly marked as a preview, not a measurement.
        var badge = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 3), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(A(main, 0x0C)), BorderBrush = new SolidColorBrush(A(main, 0x26)),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new FontIcon { Glyph = "\uE946", FontSize = 11, Foreground = new SolidColorBrush(A(main, 0xB0)) },
                new TextBlock { Text = text["PmPreviewBadge"], FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(A(main, 0xB0)) } } } };
        AutomationProperties.SetAutomationId(badge, "tune-mode-preview-badge");
        Grid.SetColumn(badge, 2); top.Children.Add(badge);
        panel.Children.Add(top);
        var chart = new Canvas { Height = 110 };
        AutomationProperties.SetAutomationId(chart, "tune-mode-chart");
        // A saved Personalizado with a fixed cap aims for a steady line like the other modes; the wavy shape is for "você decide".
        var art = mode == PlayModes.Custom && v.Cap > 0 ? PreviewArt[PlayModes.Console].Path : PreviewArt[mode].Path;
        chart.SizeChanged += (_, e) => DrawPreview(chart, e.NewSize.Width, art, rose, gold, main);
        panel.Children.Add(chart);
        // Three bars from the concept: what the mode favors, in words (no percentages: it is a preview, not a measurement).
        var stats = new Grid { ColumnSpacing = 18, Padding = new Thickness(0, 12, 0, 0), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = new SolidColorBrush(A(main, 0x14)) };
        for (var i = 0; i < 3; i++) stats.ColumnDefinitions.Add(new ColumnDefinition());
        var bars = Preview[mode];
        string[] barNames = ["PmBarFluency", "PmBarStability", "PmBarHeadroom"];
        for (var i = 0; i < 3; i++)
        {
            var c = new StackPanel { Spacing = 6 };
            var line = new Grid(); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(new TextBlock { Text = text[barNames[i]], FontSize = 11.5, Foreground = new SolidColorBrush(A(main, 0x8C)) });
            var level = new TextBlock { Text = text["PmLevel_" + bars[i].Level], FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }; Grid.SetColumn(level, 1); line.Children.Add(level);
            c.Children.Add(line);
            var track = new Grid { Height = 6, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(A(main, 0x12)) };
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(bars[i].Fill, GridUnitType.Star) }); track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - bars[i].Fill, GridUnitType.Star) });
            track.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = Gradient((Mix(rose, Microsoft.UI.Colors.Black, 0.25), 0), (rose, 1)) });
            c.Children.Add(track);
            Grid.SetColumn(c, i); stats.Children.Add(c);
        }
        panel.Children.Add(stats);
        panel.Children.Add(new TextBlock { Text = text["PmPreviewNote"], FontSize = 11, Foreground = new SolidColorBrush(A(main, 0x80)), TextWrapping = TextWrapping.Wrap });
        var panelBack = dark ? Mix(window, Microsoft.UI.Colors.Black, 0.45) : Mix(window, rose, 0.05);
        var telemetry = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 16, 18, 16), BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(A(panelBack, 0xE6)), BorderBrush = new SolidColorBrush(A(main, 0x12)), Child = panel };

        var layout = new Grid { ColumnSpacing = 26, RowSpacing = 20 };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star) }); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        // The art of the mode in focus, behind the left column and fading toward the text (José, 29/11/2026).
        // The whole drawing sits in the free space before the frame-time panel (it fades out before its own edges).
        var heroArt = new Grid { IsHitTestVisible = false };
        heroArt.Children.Add(ModeArt(mode, surface, 0.5)); heroArt.Children.Add(ArtFade(surface));
        layout.Children.Add(heroArt); layout.Children.Add(left); layout.Children.Add(telemetry);
        void Arrange(double width)
        {
            var wide = width >= 860;
            layout.RowSpacing = wide ? 0 : 20; // the empty second row must not add space under the panel
            Grid.SetColumn(telemetry, wide ? 1 : 0); Grid.SetRow(telemetry, wide ? 0 : 1);
            Grid.SetColumnSpan(left, wide ? 1 : 2); Grid.SetColumnSpan(heroArt, wide ? 1 : 2);
            heroArt.Margin = new Thickness(-28, -18, 0, -18); Grid.SetColumnSpan(telemetry, wide ? 1 : 2);
        }
        layout.SizeChanged += (_, e) => Arrange(e.NewSize.Width);
        Arrange(1200);
        var layers = new Grid();
        layers.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 560, Height = 360, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-160, -200, 0, 0), IsHitTestVisible = false,
            Fill = new RadialGradientBrush { GradientStops = { new GradientStop { Color = A(rose, 0x3A), Offset = 0 }, new GradientStop { Color = A(rose, 0), Offset = 1 } } } });
        layers.Children.Add(new Border { Padding = new Thickness(28, 26, 26, 26), Child = layout });
        layers.Children.Add(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(18, 0, 18, 0), IsHitTestVisible = false,
            Background = Gradient((A(main, 0), 0), (A(main, 0x30), 0.5), (A(main, 0), 1)) });
        return new Border { CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(A(gold, 0x30)),
            Background = Gradient((Mix(surface, rose, 0.10), 0), (surface, 0.55), (Mix(surface, window, 0.7), 1)), Child = layers };
    }

    private static TextBlock Label11(string text) => new() { Text = text.ToUpperInvariant(), FontSize = 11, CharacterSpacing = 80, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Opacity = 0.6 };
    private static double Luma(Windows.UI.Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;

    // The concept's preview (José, 29/11/2026): the shape of the frame-time line each mode aims for and three bars in words.
    // Illustrative only; the panel says so. Paths are in a 500 × 90 box and scaled to the chart.
    private static readonly Dictionary<string, (string Path, (double Fill, string Level)[] Bars)> PreviewArt = new()
    {
        [PlayModes.Pc] = ("M0,32 Q60,28 120,34 T240,30 T360,35 T500,31", [(0.98, "max"), (0.82, "good"), (0.48, "moderate")]),
        [PlayModes.Console] = ("M0,46 L500,46", [(0.72, "high"), (0.98, "max"), (0.85, "great")]),
        [PlayModes.Custom] = ("M0,54 C90,22 160,66 250,38 C330,16 410,58 500,34", [(0.90, "yours"), (0.90, "yours"), (0.75, "yours")]),
    };
    private static readonly Dictionary<string, (double Fill, string Level)[]> Preview = PreviewArt.ToDictionary(kv => kv.Key, kv => kv.Value.Bars);
    private static void DrawPreview(Canvas chart, double width, string path, Windows.UI.Color rose, Windows.UI.Color gold, Windows.UI.Color main)
    {
        chart.Children.Clear();
        if (width <= 0) return;
        const double h = 110;
        var faint = new SolidColorBrush(A(main, 0x0E));
        for (double x = 0; x <= width; x += 24) chart.Children.Add(new Microsoft.UI.Xaml.Shapes.Line { X1 = x, X2 = x, Y1 = 0, Y2 = h, Stroke = faint, StrokeThickness = 1 });
        for (double y = 0; y <= h; y += 24) chart.Children.Add(new Microsoft.UI.Xaml.Shapes.Line { X1 = 0, X2 = width, Y1 = y, Y2 = y, Stroke = faint, StrokeThickness = 1 });
        Geometry Shape(string data)
        {
            var g = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), data);
            g.Transform = new ScaleTransform { ScaleX = width / 500, ScaleY = h / 90 };
            return g;
        }
        chart.Children.Add(new Microsoft.UI.Xaml.Shapes.Path { Data = Shape(path + " L500,90 L0,90 Z"),
            Fill = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(0, 1),
                GradientStops = { new GradientStop { Color = A(rose, 0x48), Offset = 0 }, new GradientStop { Color = A(rose, 0), Offset = 1 } } } });
        chart.Children.Add(new Microsoft.UI.Xaml.Shapes.Path { Data = Shape(path), StrokeThickness = 2.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Stroke = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 0),
                GradientStops = { new GradientStop { Color = Mix(rose, Microsoft.UI.Colors.Black, 0.15), Offset = 0 }, new GradientStop { Color = rose, Offset = 0.5 }, new GradientStop { Color = Mix(rose, gold, 0.6), Offset = 1 } } } });
    }

    // Colors come from the theme the player uses (rosé, escuro, grafite, sistema or a custom one), read when the cards are built.
    private static Windows.UI.Color C(string key) => Application.Current.Resources[key] is SolidColorBrush b ? b.Color : Microsoft.UI.Colors.Gray;
    private static Windows.UI.Color A(Windows.UI.Color c, byte alpha) => Windows.UI.Color.FromArgb(alpha, c.R, c.G, c.B);
    private static Windows.UI.Color Mix(Windows.UI.Color a, Windows.UI.Color b, double t) =>
        Windows.UI.Color.FromArgb(255, (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    private static Brush Gradient(params (Windows.UI.Color Color, double At)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1) };
        foreach (var s in stops) b.GradientStops.Add(new GradientStop { Color = s.Color, Offset = s.At });
        return b;
    }

    // Compact card (concept 29/11/2026): icon, eyebrow, name and rate on one line, a short summary, three points (or the
    // saved Personalizado values) and the actions. The card in focus gets a glowing bar on the left; the one in use, "Em uso".
    // Tapping the card shows it in the large panel; only the buttons apply.
    private Border ModeCard(GamesViewModel.GameTune t, string mode, CardView v, bool inUse, bool focused, bool frameGen, bool vrr, Action show, Action<bool> switchFrameGen)
    {
        var text = vm!.Text;
        var rose = A(C("RoseBrush"), 255); var gold = A(C("GoldBrush"), 255); var window = A(C("WindowBrush"), 255); var main = A(C("MainTextBrush"), 255);
        var surface = Mix(window, rose, focused ? 0.14 : 0.08);
        var s = new StackPanel { Spacing = 12, Padding = new Thickness(20, 20, 20, 0) };
        var head = new Grid { ColumnSpacing = 12 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var glyph = mode switch { PlayModes.Pc => "", PlayModes.Console => "", _ => "" };
        head.Children.Add(new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            BorderBrush = new SolidColorBrush(A(rose, (byte)(focused ? 0x5A : 0x40))), Background = new SolidColorBrush(A(rose, (byte)(focused ? 0x33 : 0x22))),
            Child = new FontIcon { Glyph = glyph, FontSize = 17, Foreground = new SolidColorBrush(Mix(rose, main, 0.3)) } });
        var names = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(new TextBlock { Text = text["PmEyebrow_" + mode].ToUpperInvariant(), FontSize = 10, CharacterSpacing = 140, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(A(rose, 0xD0)) });
        names.Children.Add(new TextBlock { Text = text["PmTitle_" + mode], FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(names, 1); head.Children.Add(names);
        var side = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        if (v.Plan is { } plan)
        {
            var rate = new TextBlock { FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right };
            rate.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = plan.Hz > 0 ? Num(plan.Rate) : "—" });
            rate.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = " Hz", FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = new SolidColorBrush(Mix(rose, main, 0.4)) });
            side.Children.Add(rate);
        }
        else if (!inUse) side.Children.Add(new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 3), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right,
            Background = new SolidColorBrush(A(rose, 0x1A)), BorderBrush = new SolidColorBrush(A(rose, 0x33)),
            Child = new TextBlock { Text = text["PmAdvanced"], FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(Mix(rose, main, 0.4)) } });
        if (inUse)
            side.Children.Add(new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 3, 9, 2), HorizontalAlignment = HorizontalAlignment.Right, Background = Gradient((rose, 0), (gold, 1)),
                Child = new TextBlock { Text = text["PmSelected"], FontSize = 10.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(window) } });
        Grid.SetColumn(side, 2); head.Children.Add(side);
        s.Children.Add(head);
        s.Children.Add(new TextBlock { Text = text["PmWhat_" + mode], FontSize = 12.5, Foreground = new SolidColorBrush(A(main, 0xB8)), TextWrapping = TextWrapping.Wrap });
        if (v.Plan is { } p)
        {
            var points = new List<string>
            {
                p.Hz > 0 ? text.Format(vrr ? "PmLineHzVrr" : "PmLineHz", Num(p.Rate)) : text["PmLineHzUnknown"],
                p.Pacing == "vsync-reflex" ? text["PmLineFgVsync"] : text.Format(p.Pacing == "reflex" ? "PmLineReflex" : "PmLineFrontEdge", Num(p.Cap)),
                text[frameGen ? "PmLineFrameGen" : mode == PlayModes.Console ? "PmLineConsoleGraphics" : "PmLinePcGraphics"],
            };
            var list = new StackPanel { Spacing = 7 };
            foreach (var point in points)
            {
                var row = new Grid { ColumnSpacing = 10 }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(rose), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 0, 0) });
                var tb = new TextBlock { Text = point, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(A(main, 0xD8)) }; Grid.SetColumn(tb, 1); row.Children.Add(tb);
                list.Children.Add(row);
            }
            s.Children.Add(list);
            // Frame generation on/off on the card itself (José, 30/12/2026). Off while the game runs, like the buttons.
            var fgRow = new Grid { ColumnSpacing = 10, Padding = new Thickness(12, 4, 8, 4), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(A(main, 0x08)), BorderBrush = new SolidColorBrush(A(main, 0x14)) };
            fgRow.ColumnDefinitions.Add(new ColumnDefinition()); fgRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var fgWords = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
            fgWords.Children.Add(new TextBlock { Text = text["PmFrameGenSwitch"], FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            fgWords.Children.Add(new TextBlock { Text = text["PmFrameGenSwitchHint"], FontSize = 11, Foreground = new SolidColorBrush(A(main, 0x99)), TextWrapping = TextWrapping.Wrap });
            fgRow.Children.Add(fgWords);
            var toggle = new ToggleSwitch { IsOn = frameGen, OnContent = "", OffContent = "", MinWidth = 0, IsEnabled = !t.Running, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(toggle, text["PmFrameGenSwitch"]);
            AutomationProperties.SetAutomationId(toggle, "tune-mode-fg-" + mode);
            toggle.Toggled += (_, _) => { if (toggle.IsOn != frameGen) switchFrameGen(toggle.IsOn); };
            Grid.SetColumn(toggle, 1); fgRow.Children.Add(toggle);
            s.Children.Add(fgRow);
        }
        else
        {
            // Personalizado: the three choices as structured rows, with the saved values when there is a saved plan.
            var saved = v.Saved;
            var rateValue = saved is null ? text["PmParamRateAny"]
                : $"{(saved.Hz > 0 ? Num(saved.Hz) + " Hz" : text["PmAuto"])} · {(saved.Cap > 0 ? text.Format("PmFps", Num(saved.Cap)) : text["PmAuto"])}";
            (string Label, string Value)[] rows =
            [
                (text["PmParamRate"], rateValue),
                (text["PmParamLimiter"], saved is null ? text["PmParamLimiterAny"] : PacingText(v)),
                (text["PmParamLatency"], saved is null ? text["PmParamLatencyAny"] : text[v.Pacing == PacingPresets.LowLatency ? "PmParamLatencyLow" : "PmParamLatencyStraight"]),
            ];
            var list = new StackPanel { Spacing = 6 };
            foreach (var (label, value) in rows)
            {
                // Label above, value under it: nothing is cut when the window is narrow.
                var row = new StackPanel { Spacing = 1 };
                row.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = new SolidColorBrush(A(main, 0x99)), TextWrapping = TextWrapping.Wrap });
                row.Children.Add(new TextBlock { Text = value, FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                list.Children.Add(new Border { Padding = new Thickness(12, 6, 12, 7), CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
                    Background = new SolidColorBrush(A(main, 0x08)), BorderBrush = new SolidColorBrush(A(main, 0x12)), Child = row });
            }
            s.Children.Add(list);
        }
        var action = new Button { Content = Label(text[mode == PlayModes.Custom ? "PmOpenCustom" : inUse ? "PmApplyAgain" : "PmChoose"]), Padding = new Thickness(8, 5, 8, 6), HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 40,
            Style = (Style)Application.Current.Resources[inUse || mode == PlayModes.Custom ? "SoftButtonStyle" : "PrimaryButtonStyle"], IsEnabled = mode == PlayModes.Custom || !t.Running };
        Motion.SetPress(action, true);
        AutomationProperties.SetAutomationId(action, "tune-mode-" + mode);
        action.Click += async (_, _) => await ChooseModeAsync(mode, frameGen);
        var foot = new StackPanel { Padding = new Thickness(20, 16, 20, 20) };
        if (mode == PlayModes.Custom)
        {
            // "Usar este modo" beside "Personalizar" (José, 29/11/2026): brings back the plan saved in Personalizado and moves
            // the badge to this card. Off until something was saved there.
            var use = new Button { Content = Label(text[inUse ? "PmApplyAgain" : "PmChoose"]), Padding = new Thickness(8, 5, 8, 6), HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 40,
                Style = (Style)Application.Current.Resources[inUse ? "SoftButtonStyle" : "PrimaryButtonStyle"], IsEnabled = v.Saved is not null && !t.Running };
            if (v.Saved is null) ToolTipService.SetToolTip(use, text["PmCustomNothingSaved"]);
            Motion.SetPress(use, true);
            AutomationProperties.SetAutomationId(use, "tune-mode-custom-use");
            use.Click += async (_, _) => await UseCustomAsync();
            var pair = new Grid { ColumnSpacing = 10 };
            pair.ColumnDefinitions.Add(new ColumnDefinition()); pair.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(action, 1); pair.Children.Add(use); pair.Children.Add(action);
            foot.Children.Add(pair);
        }
        else foot.Children.Add(action);
        // The buttons sit at the bottom of every card, on the same line across the three cards.
        var body = new Grid();
        body.RowDefinitions.Add(new RowDefinition()); body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.Children.Add(s); Grid.SetRow(foot, 1); body.Children.Add(foot);
        var layers = new Grid();
        layers.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 220, Height = 220, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -100, -80, 0), IsHitTestVisible = false,
            Fill = new RadialGradientBrush { GradientStops = { new GradientStop { Color = A(rose, (byte)(focused ? 0x55 : 0x26)), Offset = 0 }, new GradientStop { Color = A(rose, 0), Offset = 1 } } } });
        // Background art of the mode (José, 29/11/2026), stronger on the card in focus, with the card color over the text side.
        // Between the card's top line (name and rate) and its buttons, so the drawing is never cut by them.
        var cardArt = ModeArt(mode, surface, focused ? 0.5 : 0.34, compact: true);
        cardArt.Margin = new Thickness(0, 64, 12, 68);
        layers.Children.Add(cardArt);
        layers.Children.Add(ArtFade(surface));
        layers.Children.Add(body);
        // Specular line on top and, on the card in focus, the glowing bar on the left.
        layers.Children.Add(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16, 0, 16, 0), IsHitTestVisible = false,
            Background = Gradient((A(main, 0), 0), (A(main, (byte)(focused ? 0x40 : 0x20)), 0.5), (A(main, 0), 1)) });
        if (focused)
            layers.Children.Add(new Border { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 30, 0, 30), CornerRadius = new CornerRadius(2), IsHitTestVisible = false,
                Background = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(0, 1),
                    GradientStops = { new GradientStop { Color = A(rose, 0), Offset = 0 }, new GradientStop { Color = rose, Offset = 0.3 }, new GradientStop { Color = Mix(rose, gold, 0.6), Offset = 0.5 }, new GradientStop { Color = rose, Offset = 0.7 }, new GradientStop { Color = A(rose, 0), Offset = 1 } } } });
        var cardBorder = new Border
        {
            CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(focused ? A(rose, 0x73) : A(gold, 0x30)),
            Background = Gradient((Mix(surface, rose, 0.06), 0), (surface, 0.55), (Mix(surface, window, 0.6), 1)), Child = layers,
        };
        cardBorder.Tapped += (_, e) => { if (!InsideButton(e.OriginalSource as DependencyObject, cardBorder)) show(); };
        Motion.SetHover(cardBorder, 1.015);
        AutomationProperties.SetAutomationId(cardBorder, "tune-mode-card-" + mode);
        return cardBorder;
    }
    private static bool InsideButton(DependencyObject? node, DependencyObject stop)
    {
        for (; node is not null && node != stop; node = VisualTreeHelper.GetParent(node)) if (node is ButtonBase) return true;
        return false;
    }

    // A button label that wraps instead of being cut when the card is narrow ("Usar este modo" beside "Personalizar").
    private static TextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private async Task<bool> ChooseModeAsync(string mode, bool frameGen)
    {
        if (vm is null || card is null || tune is null) return false;
        if (mode == PlayModes.Custom) { customOpen = true; await Reload(); return true; }
        var text = vm.Text;
        if (XamlRoot is { } root)
        {
            var dialog = new ContentDialog { XamlRoot = root, Title = text["PmConfirmTitle_" + mode], Content = new TextBlock { Text = text["PmConfirmBody"], TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = text["PmChoose"], CloseButtonText = text["DlgCancel"], DefaultButton = ContentDialogButton.Primary };
            if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary) return false;
        }
        var info = tune.LowLatency is { } i ? i with { UsesFrameGen = frameGen } : null;
        var vrr = tune.Settings.Recommendation.AdaptiveSync;
        var ok = mode == PlayModes.Console ? await vm.UseConsoleModeAsync(card.Game, info, vrr) : await vm.UsePcModeAsync(card.Game, info, vrr);
        Serilog.Log.Information("Play mode {Mode} for {Game}: {Result} {Status}", mode, card.Game.Name, ok ? "set" : "not set", vm.PresentationStatus);
        UiSound.Play(ok ? UiSound.Cue.Done : UiSound.Cue.Fail);
        await Reload();
        return ok;
    }

    private async Task UseCustomAsync()
    {
        if (vm is null || card is null || tune is null) return;
        var text = vm.Text;
        if (XamlRoot is { } root)
        {
            var dialog = new ContentDialog { XamlRoot = root, Title = text["PmConfirmTitle_custom"], Content = new TextBlock { Text = text["PmConfirmBody"], TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = text["PmChoose"], CloseButtonText = text["DlgCancel"], DefaultButton = ContentDialogButton.Primary };
            if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary) return;
        }
        var ok = await vm.UseCustomModeAsync(card.Game, tune.LowLatency, tune.Settings.Recommendation.AdaptiveSync);
        Serilog.Log.Information("Play mode custom for {Game}: {Result} {Status}", card.Game.Name, ok ? "set" : "not set", vm.PresentationStatus);
        UiSound.Play(ok ? UiSound.Cue.Done : UiSound.Cue.Fail);
        await Reload();
    }

    // Personalizado: the detailed Modo Console settings in their own view, with a way back to the cards.
    private async Task<UIElement> CustomViewAsync(GamesViewModel.GameTune t)
    {
        var s = new StackPanel { Spacing = 16 };
        var back = new Button { Style = (Style)Application.Current.Resources["SoftButtonStyle"],
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new FontIcon { Glyph = "", FontSize = 13 }, new TextBlock { Text = vm!.Text["PmBack"] } } } };
        AutomationProperties.SetAutomationId(back, "tune-mode-back");
        back.Click += async (_, _) => { customOpen = false; await Reload(); };
        s.Children.Add(back);
        s.Children.Add(Section(vm.Text["PmTitle_custom"], await PresentationAsync(t)));
        return s;
    }

    // Right of the recommendations: the game itself (cover, name, what was detected, last measurement).
    private Border GameBox(GamesViewModel.GameTune t)
    {
        var text = vm!.Text; var game = card!.Game;
        var s = new StackPanel { Spacing = 8 };
        var url = game.Store == GameStores.Steam ? Lotus.Core.Catalog.CatalogText.Portrait(game.Id) : card.CoverPath;
        var art = new Border { CornerRadius = new CornerRadius(12), Height = 300, Background = Res("AccentSoftBrush") };
        if (url is not null && Uri.TryCreate(url, UriKind.Absolute, out var u))
            art.Child = new Image { Stretch = Stretch.UniformToFill, Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(u) { DecodePixelWidth = 520 } };
        s.Children.Add(art);
        s.Children.Add(new TextBlock { Text = game.Name, FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (t.TechChips.Count > 0) s.Children.Add(Caption(string.Join(" · ", t.TechChips)));
        if (t.Last is { AverageFps: > 0 } last)
            s.Children.Add(Caption(text.Format("PmLastMeasured", Math.Round(last.AverageFps), Math.Round(last.Low1Fps)) + vm.LatencyText(last.LatencyMs, null)));
        var box = new Border { Padding = new Thickness(14), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Background = Res("CardBrush"), BorderBrush = Res("CardBorderBrush"), Child = s, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetAutomationId(box, "tune-game-box");
        return box;
    }
}
