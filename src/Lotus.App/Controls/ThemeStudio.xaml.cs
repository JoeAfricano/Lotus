using Lotus.Core;
using Lotus.Core.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;

namespace Lotus.App.Controls;

// Theme Studio (Settings › Appearance): five colors, card transparency and the animated background, previewed live on
// the whole app. The engine keeps every text readable and says what it adjusted. Nothing is saved until "Salvar".
public sealed partial class ThemeStudio : UserControl
{
    private PreferencesViewModel? prefs;
    private bool windowsMotionSync;
    private void OnWindowsMotion(object sender, RoutedEventArgs e) { if (!windowsMotionSync && prefs is not null) prefs.AnimateDespiteWindows = WindowsMotionSwitch.IsOn; }
    private ThemePalette? palette;
    private Action? revert;
    private ITextCatalog? text;
    private ThemeSpec spec = new(), start = new();
    private ThemeColor seed = ThemeColor.Parse("#E04C84");
    private bool filling;
    private readonly DispatcherTimer preview = new() { Interval = TimeSpan.FromMilliseconds(90) };
    public bool IsOpen => Visibility == Visibility.Visible;
    public event EventHandler? Saved;

    private static readonly (string Id, string Glyph)[] KindList =
        [("none", ""), ("gradient", ""), ("petals", ""), ("aurora", ""), ("particles", ""), ("waves", ""), ("lotus", "")];

    public ThemeStudio()
    {
        InitializeComponent();
        preview.Tick += (_, _) => { preview.Stop(); palette?.Preview(spec); PaintReadability(); };
        KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Escape) { e.Handled = true; _ = CancelAsync(); } };
    }

    private string? editing;
    public void Open(ThemeSpec theme, string? savedCode, PreferencesViewModel preferences, ThemePalette themePalette, Action revertTheme)
    {
        editing = savedCode; prefs = preferences; palette = themePalette; revert = revertTheme; text = preferences.Text;
        spec = ThemeEngine.Normalize(theme); start = spec; picked = null;
        if (ThemeColor.TryParse(spec.Accent, out var a)) seed = a;
        Labels();
        Mode.SelectedItem = ModeSimple; ShowMode();
        Fill();
        palette.Preview(spec); PaintReadability();
        Visibility = Visibility.Visible;
        var sb = new Storyboard();
        var anim = new DoubleAnimation { From = 460, To = 0, Duration = TimeSpan.FromMilliseconds(Motion.Active ? 380 : 0), EasingFunction = Motion.Decelerate() };
        Storyboard.SetTarget(anim, SheetShift); Storyboard.SetTargetProperty(anim, "X"); sb.Children.Add(anim); sb.Begin();
        UiSound.Play(UiSound.Cue.Open);
        NameBox.Focus(FocusState.Programmatic);
    }

    private void Close()
    {
        preview.Stop();
        var sb = new Storyboard();
        var anim = new DoubleAnimation { From = 0, To = 460, Duration = TimeSpan.FromMilliseconds(Motion.Active ? 240 : 0), EasingFunction = Motion.Accelerate() };
        Storyboard.SetTarget(anim, SheetShift); Storyboard.SetTargetProperty(anim, "X"); sb.Children.Add(anim);
        sb.Completed += (_, _) => Visibility = Visibility.Collapsed;
        sb.Begin();
        UiSound.Play(UiSound.Cue.Close);
    }

    private string T(string key) => text?[key] ?? key;
    private void Labels()
    {
        Eyebrow.Text = T("TsEyebrow").ToUpperInvariant();
        StartTitle.Text = T("TsStart"); BaseDark.Content = T("TsDark"); BaseLight.Content = T("TsLight");
        SeedTitle.Text = T("TsSeedTitle");
        ColorsTitle.Text = T("TsColors"); AutoColors.Content = T("TsAutoColors"); PickBackground.Content = T("TsPickBackground"); AutoDone.Visibility = Visibility.Collapsed; GlassTitle.Text = T("TsGlass"); CardsTitle.Text = T("TsCards"); TuningTitle.Text = T("TsTuning"); TuningNone.Text = T("TsTuningNone"); AdvancedHint.Text = T("TsAdvancedHint");
        BackdropTitle.Text = T("TsBackdrop"); BackdropColorsTitle.Text = T("TsBackdropColors");
        SpeedTitle.Text = T("TsSpeed"); IntensityTitle.Text = T("TsIntensity"); GrainTitle.Text = T("TsGrain"); GrainHint.Text = T("TsGrainHint");
        WindowsMotionTitle.Text = T("TsAnimateAnyway"); WindowsMotionHint.Text = T("TsAnimateAnywayHint");
        ModeSimple.Text = T("TsSimple"); ModeAdvanced.Text = T("TsAdvanced");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(StudioClose, T("PpClose"));
        CancelButton.Content = T("TsCancel"); SaveLabel.Text = T("TsSave");
    }

    // Sliders answer in words ("Pouco", "Devagar"), not in numbers.
    private string Amount(Slider s) => s.Value <= 0 ? T("TsNone") : T(((s.Value - s.Minimum) / (s.Maximum - s.Minimum)) switch { < 0.34 => "TsLow", < 0.67 => "TsMid", _ => "TsHigh" });
    private string Pace(double percent) => T(percent switch { < 80 => "TsSlow", <= 120 => "TsNormal", _ => "TsFast" });
    // Way back from the fine tuning: the colors that go with the main color, as step 2 builds them.
    private void OnAutoColors(object sender, RoutedEventArgs e)
    {
        Generate(picked is not null ? seed : ThemeColor.TryParse(spec.Accent, out var a) ? a : seed);
        Fill();
        AutoDone.Text = T("TsAutoDone"); AutoDone.Visibility = Visibility.Visible; Motion.Settle(AutoDone);
    }
    private void OnPickBackground(object sender, RoutedEventArgs e) { Mode.SelectedItem = ModeSimple; KindChips.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = Motion.Active }); }

    // Simples and Avançado edit the same theme: going back and forth loses nothing.
    private void OnMode(SelectorBar sender, SelectorBarSelectionChangedEventArgs e) => ShowMode();
    private void ShowMode()
    {
        if (SimplePage is null || AdvancedPage is null) return;
        var advanced = Mode.SelectedItem == ModeAdvanced;
        SimplePage.Visibility = advanced ? Visibility.Collapsed : Visibility.Visible;
        AdvancedPage.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
    }

    // Puts the spec into every control (after open, "Gerar" or a base switch).
    private void Fill()
    {
        filling = true;
        NameBox.Text = spec.Name;
        PaintBase();
        BuildSeeds();
        ColorRows.Children.Clear();
        foreach (var (key, get, set) in new (string, Func<ThemeSpec, string>, Func<ThemeSpec, string, ThemeSpec>)[]
        {
            ("Accent", s => s.Accent, (s, v) => s with { Accent = v }), ("Canvas", s => s.Canvas, (s, v) => s with { Canvas = v }),
            ("Surface", s => s.Surface, (s, v) => s with { Surface = v }), ("Text", s => s.Text, (s, v) => s with { Text = v }),
            ("Detail", s => s.Detail, (s, v) => s with { Detail = v }),
        })
        {
            ColorRows.Children.Add(ColorRow(T("TsColor" + key), T("TsColor" + key + "Hint"), get, hex => Change(set(spec, hex))));
        }
        GlassSlider.Value = Math.Round((1 - spec.CardOpacity) * 100); GlassValue.Text = Amount(GlassSlider);
        SpeedSlider.Value = spec.Backdrop.Speed * 100; SpeedValue.Text = Pace(SpeedSlider.Value);
        IntensitySlider.Value = spec.Backdrop.Intensity * 100; IntensityValue.Text = Amount(IntensitySlider);
        GrainSwitch.IsOn = spec.Backdrop.Grain;
        BuildKinds(); BuildBackdropColors();
        filling = false;
    }

    private void Change(ThemeSpec next, bool now = false)
    {
        spec = next; AutoDone.Visibility = Visibility.Collapsed;
        if (now) { preview.Stop(); palette?.Preview(spec); PaintReadability(); }
        else { preview.Stop(); preview.Start(); }
    }

    // ---- Base and "start from one color" ----
    private void PaintBase()
    {
        foreach (var b in new[] { BaseDark, BaseLight })
        {
            var on = (string)b.Tag == (spec.Light ? "light" : "dark");
            b.Background = (Brush)Application.Current.Resources[on ? "AccentSoftBrush" : "SubtleBrush"];
            b.BorderBrush = (Brush)Application.Current.Resources[on ? "RoseBrush" : "CardBorderBrush"];
            b.BorderThickness = new Thickness(on ? 1.5 : 1);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, (string)b.Content + (on ? " ✓" : ""));
        }
    }
    // Switching dark/light rebuilds the colors from the current accent, so the theme stays coherent.
    private void OnBase(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        var light = tag == "light";
        if (light == spec.Light) return;
        var made = ThemeEngine.FromColor(picked is not null ? seed : ThemeColor.TryParse(spec.Accent, out var a) ? a : seed, light, spec.Name);
        Change(made with { Backdrop = made.Backdrop with { Kind = spec.Backdrop.Kind is "lotus" && light ? "gradient" : spec.Backdrop.Kind, Speed = spec.Backdrop.Speed, Grain = spec.Backdrop.Grain } }, now: true);
        Fill(); UiSound.Play(UiSound.Cue.Toggle);
    }
    // Step 2: one tap on a color builds the whole theme around it; the background type stays, its colors follow.
    private void Generate(ThemeColor color)
    {
        seed = color;
        var made = ThemeEngine.FromColor(seed, spec.Light, spec.Name);
        Change(made with { CardOpacity = spec.CardOpacity, Backdrop = made.Backdrop with { Kind = spec.Backdrop.Kind, Speed = spec.Backdrop.Speed, Grain = spec.Backdrop.Grain } }, now: true);
        UiSound.Play(UiSound.Cue.Toggle);
    }
    private static readonly string[] Seeds = ["#E04C84", "#D8384E", "#F08A3C", "#E3B341", "#4FB477", "#2FB6B0", "#3B8FE8", "#6C6FF0", "#9A63E8", "#D65BC4", "#8E8E98"];
    private string? picked; // the color tapped here (the theme's own accent is a shade of it)
    private void BuildSeeds()
    {
        SeedDots.Children.Clear();
        var other = picked is not null && !Seeds.Contains(picked) ? picked : null;
        for (var i = 0; i < Seeds.Length; i++)
        {
            var hex = Seeds[i];
            var dot = Swatch(hex, picked == hex, T("TsSeed" + i));
            dot.Click += (_, _) => { picked = hex; Generate(ThemeColor.Parse(hex)); Fill(); };
            SeedDots.Children.Add(dot);
        }
        var any = Swatch(other ?? "#00000000", other is not null, T("TsSeedOther"));
        if (other is null) { any.Background = (Brush)Application.Current.Resources["SubtleBrush"]; any.Content = new FontIcon { Glyph = "\uE710", FontSize = 14 }; }
        any.Flyout = PickerFlyout(other ?? seed.Hex, hex => { picked = hex; Generate(ThemeColor.Parse(hex)); SetSwatch(any, hex); });
        any.Flyout.Closed += (_, _) => Fill();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(any, "theme-studio-seed");
        SeedDots.Children.Add(any);
    }
    private static Button Swatch(string hex, bool on, string name)
    {
        var b = new Button { Width = 50, Height = 50, Padding = new Thickness(0), CornerRadius = new CornerRadius(25), BorderThickness = new Thickness(on ? 3 : 1), BorderBrush = (Brush)Application.Current.Resources[on ? "MainTextBrush" : "CardBorderBrush"] };
        SetSwatch(b, hex);
        // The button keeps its color under the pointer instead of turning grey.
        b.Resources["ButtonBackgroundPointerOver"] = b.Resources["ButtonBackgroundPressed"] = b.Background;
        if (on) b.Content = new FontIcon { Glyph = "\uE73E", FontSize = 16, Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)) };
        ToolTipService.SetToolTip(b, name); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, name + (on ? " ✓" : ""));
        return b;
    }

    // ---- Colors ----
    // One line per part of the app: what it paints and its color. A tap offers ready colors that suit that part; the
    // wheel and the code are there too, one tap further.
    private Button ColorRow(string label, string hint, Func<ThemeSpec, string> get, Action<string> set)
    {
        var swatch = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1.5), BorderBrush = (Brush)Application.Current.Resources["MutedBrush"], Background = new SolidColorBrush(ToColor(get(spec))) }; // a border that shows: dark colors on a dark sheet
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        info.Children.Add(new TextBlock { Text = label, FontSize = 14 });
        info.Children.Add(new TextBlock { Text = hint, FontSize = 12, Foreground = (Brush)Application.Current.Resources["MutedBrush"], TextWrapping = TextWrapping.Wrap });
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var change = new TextBlock { Text = T("TsChange"), FontSize = 13, Foreground = (Brush)Application.Current.Resources["RoseBrush"], VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(swatch); Grid.SetColumn(info, 1); row.Children.Add(info); Grid.SetColumn(change, 2); row.Children.Add(change);
        var b = new Button { Content = row, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(6), CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(0) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, label + ". " + hint);
        void Use(string hex) { swatch.Background = new SolidColorBrush(ToColor(hex)); set(hex); }
        b.Click += (_, _) =>
        {
            var panel = new StackPanel { Spacing = 10, Width = 300 };
            // The color in use first, so nobody takes one of the options for it.
            var now = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            now.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1.5), BorderBrush = (Brush)Application.Current.Resources["MutedBrush"], Background = new SolidColorBrush(ToColor(get(spec))) });
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(new TextBlock { Text = label, FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            words.Children.Add(new TextBlock { Text = T("TsNow"), FontSize = 12, Foreground = (Brush)Application.Current.Resources["MutedBrush"] });
            now.Children.Add(words); panel.Children.Add(now);
            var flyout = new Flyout { Content = panel, Placement = FlyoutPlacementMode.LeftEdgeAlignedTop };
            Button? current = null;
            var dots = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 50, ItemHeight = 50, MaximumRowsOrColumns = 6 };
            // The same part of the theme that each easy color would build: every option suits its place.
            var ready = Seeds.Select((hex, n) => (Hex: get(ThemeEngine.FromColor(ThemeColor.Parse(hex), spec.Light, spec.Name)), Name: T("TsSeed" + n))).DistinctBy(o => o.Hex);
            foreach (var (hex, name) in ready)
            {
                var dot = Swatch(hex, get(spec) == hex, name); Small(dot);
                dot.Click += (_, _) => { Use(hex); flyout.Hide(); UiSound.Play(UiSound.Cue.Toggle); };
                dots.Children.Add(dot);
                if (get(spec) == hex) current = dot;
            }
            panel.Children.Add(dots);
            var other = new Button { Content = T("TsSeedOther"), Style = (Style)Application.Current.Resources["SoftButtonStyle"], HorizontalAlignment = HorizontalAlignment.Stretch };
            other.Click += (_, _) => { flyout.Hide(); PickerFlyout(get(spec), Use).ShowAt(b); };
            panel.Children.Add(other);
            // Focus starts on the color in use (or on "Outra cor"), never on the first dot: its ring looked like the choice.
            flyout.Opened += (_, _) => (current ?? other).Focus(FocusState.Programmatic);
            flyout.ShowAt(b);
            static void Small(Button dot) { dot.Width = dot.Height = 42; dot.CornerRadius = new CornerRadius(21); }
        };
        return b;
    }

    private Flyout PickerFlyout(string hex, Action<string> changed)
    {
        var picker = new ColorPicker
        {
            Color = ToColor(hex), IsAlphaEnabled = false, IsMoreButtonVisible = false, IsColorSliderVisible = true, IsColorChannelTextInputVisible = false,
            IsHexInputVisible = true, ColorSpectrumShape = ColorSpectrumShape.Ring, Width = 300,
        };
        picker.ColorChanged += (_, args) => { if (!filling) changed($"#{args.NewColor.R:X2}{args.NewColor.G:X2}{args.NewColor.B:X2}"); };
        return new Flyout { Content = picker, Placement = FlyoutPlacementMode.Left };
    }
    private static void SetSwatch(Button b, string hex) => b.Background = new SolidColorBrush(ToColor(hex));
    private static Color ToColor(string hex) => ThemeColor.TryParse(hex, out var c) ? Color.FromArgb(255, c.R, c.G, c.B) : Color.FromArgb(255, 128, 128, 128);

    private void OnName(object sender, TextChangedEventArgs e) { if (!filling) spec = spec with { Name = NameBox.Text }; }
    private void OnGlass(object sender, RangeBaseValueChangedEventArgs e)
    {
        GlassValue.Text = Amount(GlassSlider);
        if (!filling) Change(spec with { CardOpacity = 1 - e.NewValue / 100 });
    }

    // ---- Background ----
    private void BuildKinds()
    {
        KindChips.Children.Clear();
        foreach (var (id, glyph) in KindList)
        {
            var on = spec.Backdrop.Kind == id;
            var art = new Border { Height = 30, CornerRadius = new CornerRadius(6), Background = KindPreview(id) };
            art.Child = new FontIcon { Glyph = glyph, FontSize = 14, Foreground = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)) };
            var stack = new StackPanel { Spacing = 5 };
            stack.Children.Add(art);
            var label = new TextBlock { Text = T("TsKind" + id) + (on ? "  ✓" : ""), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, FontWeight = on ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal };
            stack.Children.Add(label);
            var b = new Button
            {
                Content = stack, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(7), CornerRadius = new CornerRadius(10), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = (Brush)Application.Current.Resources[on ? "AccentSoftBrush" : "SubtleBrush"], BorderBrush = (Brush)Application.Current.Resources[on ? "RoseBrush" : "CardBorderBrush"], BorderThickness = new Thickness(on ? 1.5 : 1),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, T("TsKind" + id) + (on ? " ✓" : ""));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b, "theme-kind-" + id);
            var kind = id;
            b.Click += (_, _) => { Change(spec with { Backdrop = spec.Backdrop with { Kind = kind } }, now: true); BuildKinds(); PaintBackdropOptions(); UiSound.Play(UiSound.Cue.Toggle); };
            KindChips.Children.Add(b);
        }
        PaintBackdropOptions();
    }
    private Brush KindPreview(string id)
    {
        if (id == "none") return new SolidColorBrush(ToColor(spec.Canvas));
        if (id == "lotus") return (Brush)Application.Current.Resources["BrandPetalBrush"];
        var stops = new GradientStopCollection();
        var cs = spec.Backdrop.Colors;
        for (var i = 0; i < cs.Count; i++) stops.Add(new GradientStop { Color = ToColor(cs[i]), Offset = cs.Count == 1 ? 0 : (double)i / (cs.Count - 1) });
        return new LinearGradientBrush(stops, id == "aurora" ? 90 : id == "waves" ? 0 : 35);
    }
    private void PaintBackdropOptions()
    {
        var animated = spec.Backdrop.Kind is not ("none" or "lotus");
        BackdropTuning.Visibility = animated ? Visibility.Visible : Visibility.Collapsed; TuningEmpty.Visibility = animated ? Visibility.Collapsed : Visibility.Visible;
        // Windows "Animation effects" off: say why the background stands still and offer to animate it anyway (Lotus only).
        var windowsOff = !new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
        WindowsMotionRow.Visibility = animated && windowsOff ? Visibility.Visible : Visibility.Collapsed;
        windowsMotionSync = true; WindowsMotionSwitch.IsOn = prefs?.AnimateDespiteWindows == true; windowsMotionSync = false;
    }
    private void BuildBackdropColors()
    {
        BackdropColors.Children.Clear();
        var colors = spec.Backdrop.Colors.ToList();
        for (var i = 0; i < colors.Count; i++)
        {
            var index = i;
            var b = new Button { Width = 40, Height = 40, Padding = new Thickness(0), CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(2), BorderBrush = (Brush)Application.Current.Resources["CardBorderBrush"] };
            SetSwatch(b, colors[i]);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, T("TsBackdropColors") + " " + (i + 1));
            b.Flyout = PickerFlyout(colors[i], h =>
            {
                SetSwatch(b, h);
                var list = spec.Backdrop.Colors.ToList(); if (index < list.Count) list[index] = h;
                Change(spec with { Backdrop = spec.Backdrop with { Colors = list } });
            });
            BackdropColors.Children.Add(b);
        }
        if (colors.Count < BackdropSpec.MaxColors) BackdropColors.Children.Add(SmallButton("", T("TsAddColor"), () =>
        {
            var last = ThemeColor.Parse(colors[^1]); var (h, s, l) = last.Hsl;
            Change(spec with { Backdrop = spec.Backdrop with { Colors = [.. colors, ThemeColor.FromHsl(h + 40, s, l).Hex] } }, now: true);
            BuildBackdropColors(); BuildKinds();
        }));
        if (colors.Count > BackdropSpec.MinColors) BackdropColors.Children.Add(SmallButton("", T("TsRemoveColor"), () =>
        {
            Change(spec with { Backdrop = spec.Backdrop with { Colors = [.. colors.Take(colors.Count - 1)] } }, now: true);
            BuildBackdropColors(); BuildKinds();
        }));
    }
    private static Button SmallButton(string glyph, string name, Action click)
    {
        var b = new Button { Width = 40, Height = 40, Padding = new Thickness(0), CornerRadius = new CornerRadius(20), Content = new FontIcon { Glyph = glyph, FontSize = 13 } };
        ToolTipService.SetToolTip(b, name); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }
    private void OnSpeed(object sender, RangeBaseValueChangedEventArgs e)
    {
        SpeedValue.Text = Pace(e.NewValue);
        if (!filling) Change(spec with { Backdrop = spec.Backdrop with { Speed = e.NewValue / 100 } });
    }
    private void OnIntensity(object sender, RangeBaseValueChangedEventArgs e)
    {
        IntensityValue.Text = Amount(IntensitySlider);
        if (!filling) Change(spec with { Backdrop = spec.Backdrop with { Intensity = e.NewValue / 100 } });
    }
    private void OnGrain(object sender, RoutedEventArgs e) { if (!filling) Change(spec with { Backdrop = spec.Backdrop with { Grain = GrainSwitch.IsOn } }, now: true); }

    // ---- Readability ----
    // Said only when Lotus had to help; a theme that already reads well needs no message.
    private void PaintReadability()
    {
        var t = ThemeEngine.Derive(spec);
        Readability.Visibility = t.WasAdjusted ? Visibility.Visible : Visibility.Collapsed;
        ReadIcon.Glyph = "\uE73E"; ReadIcon.Foreground = (Brush)Application.Current.Resources["SuccessBrush"];
        ReadTitle.Text = T("TsReadAdjusted"); ReadText.Text = T("TsReadAdjustedHint");
    }

    // ---- Footer ----
    private bool Dirty => ThemeEngine.ToCode(spec) != ThemeEngine.ToCode(start);
    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (prefs is null) return;
        spec = ThemeEngine.Normalize(spec with { Name = NameBox.Text });
        if (prefs.SaveMyTheme(spec, editing) is { } saved && prefs.UseTheme(saved)) { start = spec; UiSound.Play(UiSound.Cue.Done); Saved?.Invoke(this, EventArgs.Empty); Close(); }
    }
    private void OnCancel(object sender, RoutedEventArgs e) => _ = CancelAsync();
    // Leaving with changes asks first; the theme in use comes back as it was.
    private async Task CancelAsync()
    {
        if (!IsOpen) return;
        if (Dirty)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot, RequestedTheme = ThemePalette.Element, Title = T("TsDiscardTitle"), Content = T("TsDiscardBody"),
                PrimaryButtonText = T("TsDiscard"), CloseButtonText = T("TsKeepEditing"), DefaultButton = ContentDialogButton.Close,
            };
            if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary) return;
        }
        revert?.Invoke();
        Close();
    }
}
